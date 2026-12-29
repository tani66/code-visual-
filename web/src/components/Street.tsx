import { Position, ReactFlow, useReactFlow, ViewportPortal } from '@xyflow/react'
import { useEffect, useLayoutEffect, useMemo, useRef, useState, type RefObject } from 'react'
import type { RequestView } from '../api.ts'
import { calledIn, failuresSoFar, findLinks, pathBetween, places, whoIn, type BoxId, type Journey } from '../journey.ts'
import { DEPTH, farToNear, FIGURE, GATE, HEAD, LIFT, lookFrom, PLATE, ROW, Turn, WIDTH, type Point } from '../depth.ts'
import { useLanguage } from '../roman/language.ts'
import { useTurn } from '../useTurn.ts'
import { GateBox, type GateNode } from './GateBox.tsx'
import { Link, type LinkEdge } from './Link.tsx'
import { ShopBox, type Person, type ShopNode } from './ShopBox.tsx'
import { ZoneBox, type ZoneNode } from './ZoneBox.tsx'

const nodeTypes = { shop: ShopBox, zone: ZoneBox, gate: GateBox }
const edgeTypes = { link: Link }

const GAP = 52
/** Between the page and the backend there is room for the gate. */
const GATE_WIDTH = 116
const GATE_GAP = GATE_WIDTH + 52
const MAX_ROWS = 6
/** The plate around the blocks. Its front has room for its name. */
const FRAME = { side: 18, back: 20, front: 74 }
const SPACE = { side: 28, top: 20, bottom: 30 }
/** In a wide window the picture grows, but not more than this, and not higher than this. */
const LARGEST = 1.25
const HIGHEST = 440
/** Where the slip ends on the right. The figure stands on the left. */
const SLIP_RIGHT = WIDTH - 8

/** Only the middle frame is the backend. The page is what you see, and the database is where data stays. */
const zones: { name: string; boxes: BoxId[] }[] = [
  { name: 'Your screen', boxes: ['browser'] },
  { name: 'Backend: works behind the screen', boxes: ['worker', 'controller', 'service'] },
  { name: 'Outside your app', boxes: ['external'] },
  { name: 'Saved data', boxes: ['database'] },
]

interface Spot {
  x: number
  y: number
  /** How high the block is */
  height: number
}

/** How the picture fits into the page: how big it is, and where it starts. */
interface View {
  x: number
  y: number
  zoom: number
  /** Of the whole picture. It stays the same while the model turns, so the page below does not move. */
  height: number
}

interface Props {
  request: RequestView
  journey: Journey
  now: number
  hopMs: number
  onPick: (moment: number) => void
}

/** The picture of one action: who takes part, in which part of the app, and the moving slip. The numbers are the steps. */
export function Street({ request, journey, now, hopMs, onPick }: Props) {
  const { pick } = useLanguage()
  const space = useRef<HTMLDivElement>(null)
  // Until the picture has its right size it stays hidden, so it does not jump.
  const [width, setWidth] = useState(0)
  const turn = useTurn(space, `${request.id} ${now}`)
  const packet = usePacket(request, journey, now, hopMs)
  const people = useMemo(() => findPeople(journey), [journey])
  const spots = useMemo(() => layout(journey.boxes, people), [journey.boxes, people])
  const frames = useMemo(() => findFrames(journey.boxes, spots), [journey.boxes, spots])

  const middle = useMemo(() => findMiddle(frames), [frames])
  const front = useMemo(() => findBounds(journey.boxes, spots, frames, middle, 0), [journey.boxes, spots, frames, middle])
  const view = useMemo(
    () => (width === 0 ? null : findView(width, front, turn === 0 ? front : findBounds(journey.boxes, spots, frames, middle, turn))),
    [width, front, turn, journey.boxes, spots, frames, middle],
  )
  const gateSpot = { x: WIDTH + (GATE_GAP - GATE_WIDTH) / 2, y: spots.browser.y + 6 }
  // This only changes when one block moves in front of another one.
  const order = farToNear(
    [...journey.boxes.map((id) => ({ id: id as string, ...spots[id], width: WIDTH })), { id: 'gate', ...gateSpot, width: GATE_WIDTH }],
    middle,
    turn,
  )
    .map((thing) => thing.id)
    .join()

  const nodes = useMemo<(ShopNode | ZoneNode | GateNode)[]>(() => {
    const failures = failuresSoFar(journey, now)
    const layer = (id: string) => order.split(',').indexOf(id) + 1
    const boxes = journey.boxes.map((box): ShopNode => {
      const inside = journey.moments.map((moment, index) => ({ moment, index })).filter((m) => m.moment.box === box)
      const reached = inside.some((m) => m.index <= now)
      // The browser sent its message correctly. It only turns red once the failed answer comes back.
      const bad = (index: number) => index <= now && failures.has(journey.moments[index].view.step.id) && journey.moments[index].type !== 'send'
      return {
        id: box,
        type: 'shop',
        position: spots[box],
        zIndex: layer(box),
        // Without a known size React Flow hides a box for a moment every time it changes.
        initialWidth: WIDTH,
        initialHeight: DEPTH,
        handles: [
          { type: 'target', position: Position.Left, x: 0, y: DEPTH / 2, width: 1, height: 1 },
          { type: 'source', position: Position.Right, x: WIDTH, y: DEPTH / 2, width: 1, height: 1 },
        ],
        data: {
          title: box === 'controller' && !journey.hasController ? 'Backend' : places[box].title,
          does: places[box].does,
          state: inside.some((m) => bad(m.index)) ? 'failed' : packet === box ? 'active' : reached ? 'done' : 'waiting',
          people: shorten(people[box]!, now).map((p) => ({ ...p, failed: p.steps.some(bad) })),
          screen: now < journey.moments.length - 1 || packet !== 'browser' ? 'page' : request.failed ? 'bad' : 'good',
          now,
          middle,
          onPick,
        },
      }
    })
    const back = frames.map((frame): ZoneNode => ({
      id: frame.name,
      type: 'zone',
      position: { x: frame.x, y: frame.y },
      initialWidth: frame.width,
      initialHeight: frame.height,
      zIndex: -1,
      data: { name: frame.name, width: frame.width, height: frame.height, middle },
    }))
    if (request.worker || !boxes.some((b) => b.id === 'controller')) return [...back, ...boxes]
    const gate: GateNode = {
      id: 'gate',
      type: 'gate',
      position: { x: gateSpot.x, y: gateSpot.y },
      zIndex: layer('gate'),
      initialWidth: GATE_WIDTH,
      initialHeight: 8,
      data: { width: GATE_WIDTH, address: addressOf(request), busy: ['send', 'answer'].includes(journey.moments[now].type) || now === 1, middle },
    }
    return [...back, gate, ...boxes]
  }, [request, journey, now, packet, spots, people, frames, middle, order, gateSpot.x, gateSpot.y, onPick])

  const edges = useMemo<LinkEdge[]>(() => {
    const path = wayTo(request, journey, now)
    const uses = (a: BoxId, b: BoxId) => path.some((box, i) => box === a && path[i + 1] === b)
    return findLinks(request, journey).map(([source, target]) => ({
      id: `${source}-${target}`,
      type: 'link',
      source,
      target,
      data: {
        from: { x: spots[source].x + WIDTH, y: spots[source].y + DEPTH / 2 },
        to: { x: spots[target].x, y: spots[target].y + DEPTH / 2 },
        middle,
        way: uses(source, target) ? 'there' : uses(target, source) ? 'back' : null,
      },
    }))
  }, [request, journey, now, spots, middle])

  const moment = journey.moments[now]
  const spot = spots[packet]
  const look = lookFrom({ x: 0, y: 0 }, middle, turn)
  // While you turn the model the slip stays on its block. Between two steps it glides.
  const glide = `${turn === 0 ? hopMs : 0}ms`
  const slip = look(spot.x + SLIP_RIGHT, spot.y + DEPTH * 0.6, spot.height + LIFT)
  const isAnswer = moment.type === 'answer'
  const isThere = useArrived(`${request.id} ${now}`, packet === moment.box, hopMs)

  const slipText = () => {
    if (isAnswer) return request.worker ? (request.failed ? 'Failed' : 'Done') : (request.status ?? pick('Answer', 'Jawab'))
    if (moment.type !== 'work') return request.worker ? pick('Work', 'Kaam') : (request.method ?? 'Message')
    // On its way to the controller it is still the message of the page. There it becomes a function.
    if (moment.box === 'controller' && !isThere) return request.method ?? 'Message'
    const { name } = calledIn(moment, request)
    // The block already says which table or which program, so "UPDATE" or "POST" is enough.
    return moment.box === 'database' || moment.box === 'external' ? name?.split(' ')[0] : name
  }

  return (
    <div ref={space} className="street" style={{ height: view?.height ?? 340, visibility: view === null ? 'hidden' : undefined }}>
      <Turn value={turn}>
        <ReactFlow
          key={journey.boxes.join()}
          nodes={nodes}
          edges={edges}
          nodeTypes={nodeTypes}
          edgeTypes={edgeTypes}
          minZoom={0.2}
          nodesDraggable={false}
          nodesFocusable={false}
          edgesFocusable={false}
          elementsSelectable={false}
          panOnDrag={false}
          zoomOnScroll={false}
          zoomOnPinch={false}
          zoomOnDoubleClick={false}
          preventScrolling={false}
        >
          <KeepInView space={space} view={view} onWidth={setWidth} />
          <ViewportPortal>
            <div
              className={isAnswer && request.failed ? 'packet packet-failed' : 'packet'}
              style={{
                transform: `translate(${slip.x}px, ${slip.y}px) translate(${-50 - 50 * Math.cos(turn)}%, -100%)`,
                transitionDuration: glide,
              }}
            >
              <span>{slipText()}</span>
            </div>
          </ViewportPortal>
        </ReactFlow>
      </Turn>
      {view && <Pointer x={view.x + look(spot.x + WIDTH / 2, spot.y + DEPTH, spot.height / 2).x * view.zoom} glide={glide} />}
    </div>
  )
}

/** Connects the box that is busy now with the text below the picture. */
function Pointer({ x, glide }: { x: number; glide: string }) {
  return <div className="pointer" style={{ transform: `translateX(${x}px)`, transitionDuration: glide }} />
}

/** Tells how wide the picture is, and shows it the way it fits. */
function KeepInView({ space, view, onWidth }: { space: RefObject<HTMLDivElement | null>; view: View | null; onWidth: (width: number) => void }) {
  const { setViewport, viewportInitialized: isReady } = useReactFlow()

  useEffect(() => {
    const observer = new ResizeObserver(([{ contentRect }]) => {
      // While the picture comes or goes its width can be 0 for a moment. Fitting to that would cut it off.
      if (contentRect.width > 0) requestAnimationFrame(() => onWidth(contentRect.width))
    })
    observer.observe(space.current!)
    return () => observer.disconnect()
  }, [space, onWidth])

  useLayoutEffect(() => {
    if (isReady && view) void setViewport({ x: view.x, y: view.y, zoom: view.zoom })
  }, [isReady, view, setViewport])
  return null
}

interface Bounds {
  left: number
  top: number
  width: number
  height: number
}

/** How much room the model needs when it is turned like this. */
function findBounds(boxes: BoxId[], spots: Record<BoxId, Spot>, frames: Frame[], middle: Point, turn: number): Bounds {
  const look = lookFrom({ x: 0, y: 0 }, middle, turn)
  const corners = (x: number, y: number, width: number, depth: number, up: number) => [look(x, y, up), look(x + width, y, up), look(x, y + depth, up), look(x + width, y + depth, up)]
  const ends = [
    ...frames.flatMap((f) => [...corners(f.x, f.y, f.width, f.height, 0), ...corners(f.x, f.y, f.width, f.height, -PLATE)]),
    // The figure stands on the left half of its block. From the side the slip on the right half needs room too.
    ...boxes.flatMap((box) => corners(spots[box].x + 12, spots[box].y, (WIDTH * (1 + Math.abs(Math.sin(turn)))) / 2 - 12, DEPTH, spots[box].height + LIFT + FIGURE)),
    ...(boxes.includes('browser') ? corners(WIDTH, spots.browser.y, GATE_GAP, 8, GATE.top) : []),
  ]
  const left = Math.min(...ends.map((p) => p.x))
  const top = Math.min(...ends.map((p) => p.y))
  return { left, top, width: Math.max(...ends.map((p) => p.x)) - left, height: Math.max(...ends.map((p) => p.y)) - top }
}

/** Fits the picture to its width and gives it just the height it needs at the front. A turned model has to fit into that place too. */
function findView(space: number, front: Bounds, now: Bounds): View {
  const side = Math.min(SPACE.side, space * 0.035)
  const free = space - 2 * side
  const largest = Math.min(LARGEST, free / front.width, HIGHEST / front.height)
  const height = front.height * largest
  const zoom = Math.min(largest, free / now.width, height / now.height)
  const x = side + (free - now.width * zoom) / 2 - now.left * zoom
  const y = SPACE.top + (height - now.height * zoom) / 2 - now.top * zoom
  // Whole pixels keep the text sharp. While it turns they would make it tremble.
  const still = now === front
  return { x: still ? Math.round(x) : x, y: still ? Math.round(y) : y, zoom, height: Math.round(height) + SPACE.top + SPACE.bottom }
}

/** The address on the gate, as the backend's code writes it. Without the long numbers it is easier to read. */
function addressOf(request: RequestView) {
  const route = request.steps[0].step.route
  return route ? `/${route.replace(/^\//, '')}` : (request.path ?? '')
}

/** The boxes that the work of this step passes: from whoever called it to where it runs. */
function wayTo(request: RequestView, journey: Journey, now: number): BoxId[] {
  const { type, view } = journey.moments[now]
  // The page sends the message, so its road to the backend is shown right away.
  if (type === 'send') return journey.boxes[0] === 'browser' ? ['browser', 'controller'] : []
  const caller = type === 'work' ? journey.moments.findIndex((m) => m.type === 'work' && m.view.step.id === view.parentId) : now - 1
  return pathBetween(request, journey, Math.max(0, caller), now)
}

/** True once the slip has reached the place where it stays in this step. */
function useArrived(step: string, isLast: boolean, hopMs: number) {
  const [arrived, setArrived] = useState(step)
  useEffect(() => {
    if (!isLast) return
    const timer = setTimeout(() => setArrived(step), hopMs)
    return () => clearTimeout(timer)
  }, [step, isLast, hopMs])
  return arrived === step
}

/** Which box the slip is on now. If the next moment is far away, it passes through every box on the way. */
function usePacket(request: RequestView, journey: Journey, now: number, hopMs: number): BoxId {
  // A way can pass the same box twice, so it is not enough to know the box: hop says how far along the way the slip is.
  const [state, setState] = useState({ requestId: request.id, moment: now, box: journey.moments[now].box, hop: 0 })

  useEffect(() => {
    if (state.requestId === request.id && state.moment === now) return

    const oneStepAhead = state.requestId === request.id && now === state.moment + 1
    const path = oneStepAhead ? pathBetween(request, journey, state.moment, now) : []
    const next = state.hop + 1

    if (next >= path.length) {
      setState({ requestId: request.id, moment: now, box: journey.moments[now].box, hop: 0 })
      return
    }
    // Take the first hop right away, and each later one when the previous hop is done.
    const timer = setTimeout(() => setState((old) => ({ ...old, box: path[next], hop: next })), next === 1 ? 0 : hopMs)
    return () => clearTimeout(timer)
  }, [state, request, journey, now, hopMs])

  return journey.boxes.includes(state.box) ? state.box : journey.moments[now].box
}

type People = Partial<Record<BoxId, Omit<Person, 'failed'>[]>>

/** Everyone in each box, with the steps they take part in. */
function findPeople(journey: Journey): People {
  const people: People = {}
  journey.moments.forEach((moment, i) => {
    const list = (people[moment.box] ??= [])
    for (const name of whoIn(moment)) {
      const known = list.find((p) => p.name === name)
      if (known) known.steps.push(i)
      else list.push({ name, steps: [i] })
    }
  })
  return people
}

/** A long list is cut, but whoever is busy now always stays in it. */
function shorten(list: Omit<Person, 'failed'>[], now: number) {
  if (list.length <= MAX_ROWS) return list
  const shown = list.slice(0, MAX_ROWS - 1)
  const busy = list.findIndex((p) => p.steps.includes(now))
  if (busy >= shown.length) shown[shown.length - 1] = list[busy]
  return [...shown, { name: `and ${list.length - shown.length} more`, steps: [] }]
}

function layout(boxes: BoxId[], people: People): Record<BoxId, Spot> {
  // Background work has no page and no controller, so everything moves one place to the left.
  const isWork = boxes.includes('worker')
  const second = WIDTH + (isWork ? GAP : GATE_GAP)
  const service = isWork ? second : second + WIDTH + GAP
  const last = (boxes.includes('service') ? service : isWork ? 0 : second) + WIDTH + GAP + 2 * FRAME.side
  const height = (box: BoxId) => HEAD + Math.min(people[box]?.length ?? 0, MAX_ROWS) * ROW
  // Another program and the database share the last place: one stands behind the other, so far that nothing is hidden. The rest is in between.
  const isStacked = boxes.includes('external') && boxes.includes('database')
  const below = isStacked ? (height('database') + LIFT + FIGURE) * 1.8 + FRAME.front + 24 : 0
  const spot = (box: BoxId, x: number, y = below / 2) => ({ x, y, height: height(box) })
  return {
    browser: spot('browser', 0),
    worker: spot('worker', 0),
    controller: spot('controller', second),
    service: spot('service', service),
    external: spot('external', last, 0),
    database: spot('database', last, below),
  }
}

interface Frame {
  name: string
  x: number
  y: number
  width: number
  height: number
}

function findMiddle(frames: Frame[]): Point {
  const middle = (from: number[], to: number[]) => (Math.min(...from) + Math.max(...to)) / 2
  return {
    x: middle(frames.map((f) => f.x), frames.map((f) => f.x + f.width)),
    y: middle(frames.map((f) => f.y), frames.map((f) => f.y + f.height)),
  }
}

function findFrames(boxes: BoxId[], spots: Record<BoxId, Spot>): Frame[] {
  const isStacked = boxes.includes('external') && boxes.includes('database')
  const nearest = Math.max(...boxes.map((b) => spots[b].y))
  const farthest = Math.min(...boxes.map((b) => spots[b].y))
  return zones.flatMap((zone) => {
    const inside = zone.boxes.filter((b) => boxes.includes(b)).map((b) => spots[b])
    if (inside.length === 0) return []
    const x = Math.min(...inside.map((s) => s.x)) - FRAME.side
    // All plates are equally deep, except the two that share one place.
    const isShared = isStacked && ['external', 'database'].includes(zone.boxes[0])
    const y = (isShared ? inside[0].y : farthest) - FRAME.back
    const end = (isShared ? inside[0].y : nearest) + DEPTH + FRAME.front
    return [{ name: zone.name, x, y, width: Math.max(...inside.map((s) => s.x)) + WIDTH + FRAME.side - x, height: end - y }]
  })
}
