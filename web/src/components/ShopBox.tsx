import { Handle, Position, type Node, type NodeProps } from '@xyflow/react'
import { use, useEffect, useRef, useState } from 'react'
import { DEPTH, facesYou, follow, HEAD, LIFT, lookFrom, raise, ROW, round, toClip, toSvg, Turn, upright, WIDTH, type Look, type Point } from '../depth.ts'
import type { BoxId } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'
import { Figure, type Screen } from './Figure.tsx'
import { Cuboid } from './Solid.tsx'

export interface Person {
  /** The real name from the code, such as "AuthService", or a table. */
  name: string
  /** The steps (from 0) this one takes part in. */
  steps: number[]
  failed: boolean
}

export type ShopNode = Node<
  {
    title: string
    /** What this kind of box is for, in a few words. */
    does: string
    state: 'waiting' | 'active' | 'done' | 'failed'
    people: Person[]
    /** What the laptop on the browser shows */
    screen: Screen
    now: number
    /** The point of the table you look at */
    middle: Point
    onPick: (moment: number) => void
  },
  'shop'
>

const RISE_MS = 260

const MAX_NUMBERS = 3
// Lines always join near the top of the box, so they stay straight.
const handle = { top: 34 }

/** One block with everyone in it, and a figure on top that shows what it is. The numbers are the steps. Click a name to go to its step. */
export function ShopBox({ id, data, positionAbsoluteX: x, positionAbsoluteY: y }: NodeProps<ShopNode>) {
  const { t } = useLanguage()
  const lift = useLift(data.state === 'active' || data.state === 'failed' ? LIFT : 0)
  const height = HEAD + data.people.length * ROW
  const look = lookFrom({ x, y }, data.middle, use(Turn))
  const top = height + lift
  // The names are on the front and on the back, so you can read them from both sides.
  const isFront = facesYou(upright(look, DEPTH, [0, WIDTH], [top, lift]))
  const side = (view: Look, from: number, to: number) => upright(view, isFront ? DEPTH : 0, isFront ? [0, WIDTH] : [WIDTH, 0], [top - from, top - to])
  // The text is placed as if you look straight at this side. When the model turns it goes along with it.
  const straight = lookFrom({ x, y }, data.middle, isFront ? 0 : Math.PI)
  /** A part of this side, measured from its upper edge */
  const front = (from: number, to: number) => side(straight, from, to)
  const outline = round(front(0, height), 6)
  const seen = side(look, 0, height)
  /** The straight place for one line of text on the front */
  const place = (from: number, to: number) => {
    const [leftTop, rightTop, rightBottom, leftBottom] = front(from, to)
    const left = Math.min(leftTop.x, leftBottom.x)
    const right = Math.max(rightTop.x, rightBottom.x)
    return {
      left,
      top: leftTop.y,
      width: right - left,
      height: leftBottom.y - leftTop.y,
      paddingLeft: 12 + (leftTop.x + leftBottom.x) / 2 - left,
      paddingRight: 12 + right - (rightTop.x + rightBottom.x) / 2,
    }
  }
  return (
    <div className={`shop shop-${data.state}`} style={{ width: WIDTH, height: DEPTH }}>
      <svg className="shapes" aria-hidden="true">
        <polygon className="shadow" points={toSvg([look(-5, -2, 0), look(WIDTH + 5, -2, 0), look(WIDTH + 7, DEPTH + 9, 0), look(-7, DEPTH + 9, 0)])} />
        <Cuboid look={look} at={[0, 0, lift]} size={[WIDTH, DEPTH, height]} />
        <g className="figure">
          <Figure box={id as BoxId} look={raise(look, top)} screen={data.screen} />
        </g>
      </svg>
      <Handle type="target" position={Position.Left} style={handle} isConnectable={false} />
      <div className="on-front" style={look.turn === 0 ? undefined : { transform: follow(front(0, height), seen), visibility: facesYou(seen) ? undefined : 'hidden' }}>
        <div className="shop-head" style={place(0, HEAD)}>
          <span className="shop-title">{data.title}</span>
          <span className="quiet">{t(data.does)}</span>
        </div>
        <ul className="shop-people nodrag nopan" style={{ clipPath: toClip(outline) }}>
          {data.people.map((p, i) => (
            <li key={p.name}>
              {p.steps.length === 0 ? (
                <span className="person quiet" style={place(HEAD + i * ROW, HEAD + (i + 1) * ROW)}>{t(p.name)}</span>
              ) : (
                <button
                  type="button"
                  title={p.name}
                  style={place(HEAD + i * ROW, HEAD + (i + 1) * ROW)}
                  className={p.failed ? 'person person-failed' : 'person'}
                  aria-current={p.steps.includes(data.now) ? 'step' : undefined}
                  onClick={() => data.onPick(p.steps[0])}
                >
                  <span className="person-name">{id === 'browser' ? t(p.name) : p.name}</span>
                  <Numbers steps={p.steps} now={data.now} />
                </button>
              )}
            </li>
          ))}
        </ul>
      </div>
      <svg className="shapes" aria-hidden="true">
        {facesYou(seen) && <polygon className="shop-outline" points={toSvg(round(seen, 6))} />}
      </svg>
      <Handle type="source" position={Position.Right} style={handle} isConnectable={false} />
    </div>
  )
}

/** Goes to the new height in a short, soft move. */
function useLift(target: number) {
  const [lift, setLift] = useState(target)
  const current = useRef(target)
  useEffect(() => {
    const from = current.current
    if (from === target) return
    const start = performance.now()
    const time = matchMedia('(prefers-reduced-motion: reduce)').matches ? 1 : RISE_MS
    let frame = requestAnimationFrame(function step(now) {
      const part = Math.min(1, Math.max(0, now - start) / time)
      current.current = from + (target - from) * (1 - (1 - part) ** 3)
      setLift(current.current)
      if (part < 1) frame = requestAnimationFrame(step)
    })
    return () => cancelAnimationFrame(frame)
  }, [target])
  return lift
}

/** While someone is busy only that step is shown. Otherwise the first few, and the dark ones are done. */
function Numbers({ steps, now }: { steps: number[]; now: number }) {
  if (steps.includes(now)) return <span className="number-now">Step {now + 1}</span>
  return (
    <span className="numbers">
      {steps.slice(0, MAX_NUMBERS).map((step) => (
        <span key={step} className={step < now ? 'number-done' : ''}>
          {step + 1}
        </span>
      ))}
      {steps.length > MAX_NUMBERS && '...'}
    </span>
  )
}
