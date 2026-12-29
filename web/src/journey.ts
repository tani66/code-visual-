// Turns a request into the slip's journey: which boxes, in what order, by which path.
import type { RequestView, StepView } from './api.ts'

export type BoxId = 'browser' | 'worker' | 'controller' | 'service' | 'external' | 'database'

/** Every box, what it does in a few words, and what it is like. */
export const places: Record<BoxId, { title: string; does: string; role: string }> = {
  browser: { title: 'Browser', does: 'The page you see', role: 'The browser shows the page you see.' },
  worker: {
    title: 'Background worker',
    does: 'Works after the click',
    role: 'A background worker is like someone in the back office. It does the slow work, so the page does not have to wait.',
  },
  controller: {
    title: 'Controller',
    does: 'Takes the message',
    role: 'A controller is like a front desk. Every message comes here first.',
  },
  service: { title: 'Service', does: 'Does the work', role: 'A service is like a worker in the back room. It does the real job.' },
  external: { title: 'External service', does: 'Another program', role: 'An external service is another program. Your app asks it for help.' },
  database: { title: 'Database', does: 'Keeps the data', role: 'The database is like a big notebook. Everything that is saved is in it.' },
}

export interface Moment {
  key: string
  box: BoxId
  /** The step at this moment. For the final "answer" moment it is the outermost API step. */
  view: StepView
  type: 'send' | 'arrive' | 'work' | 'answer'
  /** One short sentence, and one exact fact below it. */
  say: string
  fact: string | null
  what: string
  why: string
  /** How many functions deep it is. */
  depth: number
}

export interface Journey {
  moments: Moment[]
  boxes: BoxId[]
  hasController: boolean
}

export function buildJourney(request: RequestView): Journey {
  if (request.worker) return buildWork(request)
  const root = request.steps[0]
  const hasController = request.steps.some((s) => s.step.kind === 'controller')
  const moments: Moment[] = [
    { key: 'send', box: 'browser', view: root, type: 'send', say: root.say, fact: root.fact, what: root.what, why: root.why, depth: 0 },
  ]

  // Even when no controller was found (like a 404), the message did reach the backend.
  if (!hasController) {
    moments.push({
      key: 'arrive',
      box: 'controller',
      view: root,
      type: 'arrive',
      say: 'The backend gets the message.',
      fact: root.failedHere && root.step.reason ? `It went wrong here: ${root.step.reason}` : 'We are not sure which controller got it.',
      what: 'The backend received the message',
      why: root.failedHere && root.step.reason ? root.step.reason : 'We are not sure which controller got it',
      depth: 0,
    })
  }

  moments.push(...workMoments(request))

  moments.push({
    key: 'answer',
    box: 'browser',
    view: root,
    type: 'answer',
    say: request.answerSay,
    fact: request.answerFact,
    what: request.answerWhat,
    why: request.answerWhy,
    depth: 0,
  })

  const order: BoxId[] = ['browser', 'controller', 'service', 'external', 'database']
  const used = new Set(moments.map((m) => m.box))
  return { moments, boxes: order.filter((box) => used.has(box)), hasController }
}

/** Background work has no page: it starts and ends with the worker. */
function buildWork(request: RequestView): Journey {
  const root = request.steps[0]
  const moments: Moment[] = [
    { key: 'send', box: 'worker', view: root, type: 'send', say: root.say, fact: root.fact, what: root.what, why: root.why, depth: 0 },
    ...workMoments(request),
    { key: 'answer', box: 'worker', view: root, type: 'answer', say: request.answerSay, fact: request.answerFact, what: request.answerWhat, why: request.answerWhy, depth: 0 },
  ]
  const order: BoxId[] = ['worker', 'service', 'external', 'database']
  const used = new Set(moments.map((m) => m.box))
  return { moments, boxes: order.filter((box) => used.has(box)), hasController: true }
}

function workMoments(request: RequestView): Moment[] {
  const depths = new Map([[request.steps[0].step.id, -1]])
  return request.steps.slice(1).map((view) => {
    const depth = (depths.get(view.parentId ?? '') ?? -1) + 1
    depths.set(view.step.id, depth)
    return { key: view.step.id, box: boxOf(view), view, type: 'work', say: view.say, fact: view.fact, what: view.what, why: view.why, depth }
  })
}

/** Who takes part in a moment, by its real name: the class, the tables or the other program. */
export function whoIn(moment: Moment): string[] {
  const { step, say } = moment.view
  if (moment.box === 'browser') return ['Your page']
  if (moment.box === 'database') {
    const tables = [...say.matchAll(/"([^"]+)"/g)].map((m) => m[1])
    return tables.length > 0 ? [...new Set(tables)] : ['Database']
  }
  if (moment.box === 'external') return [moment.view.service ?? step.title.replace(/^[A-Z]+ /, '').split('/')[0]]
  return [moment.view.name ?? (step.class ? step.class.split(/[.+]/).pop()!.split('`')[0] : 'Backend')]
}

/** The API, function or database command that ran in a moment, by its real name, and where it belongs. A name of null means that the answer had no number. */
export function calledIn(moment: Moment, request: RequestView): { name: string | null; where: string } {
  const { step } = moment.view
  if (moment.type === 'send') return { name: `${request.method ?? ''} ${request.path ?? ''}`.trim(), where: 'API' }
  if (moment.type === 'answer') return { name: request.status === null ? null : String(request.status), where: 'Answer' }
  if (moment.type === 'arrive') return { name: 'Backend', where: places.controller.title }
  if (step.kind === 'external') return { name: step.title, where: 'API' }
  if (step.kind === 'database') {
    const command = /^\s*([a-z]+)/i.exec(step.output ?? '')?.[1].toUpperCase()
    const tables = whoIn(moment).filter((name) => name !== 'Database')
    return { name: [command, tables.join(', ')].filter(Boolean).join(' ') || step.title, where: 'Database' }
  }
  return { name: step.function ? `${step.function}()` : step.title, where: whoIn(moment)[0] }
}

/** Long ids make a text hard to read, so only their start is shown. */
export const shortIds = (text: string) => text.replace(/([0-9a-f]{4})[0-9a-f]{4}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}/gi, '$1...')

export const capital = (text: string) => text.charAt(0).toUpperCase() + text.slice(1)

export function duration(ms: number) {
  if (ms < 1) return 'less than 1 ms'
  return ms < 1000 ? `${Math.round(ms)} ms` : `${(ms / 1000).toFixed(1)} seconds`
}

/** Which boxes the slip passes through between two moments. */
export function pathBetween(request: RequestView, journey: Journey, from: number, to: number): BoxId[] {
  const byId = new Map(request.steps.map((s) => [s.step.id, s]))
  const start = chain(journey.moments[from], byId, journey)
  const end = chain(journey.moments[to], byId, journey)

  // Go back to where the two paths meet, then move forward.
  let shared = 0
  while (shared < start.length && shared < end.length && start[shared].id === end[shared].id) shared++
  const back = start.slice(Math.max(0, shared - 1)).reverse()
  const boxes = [...back, ...end.slice(shared)].map((stop) => stop.box)
  return boxes.filter((box, i) => box !== boxes[i - 1])
}

/** Which pairs of boxes need a line between them. */
export function findLinks(request: RequestView, journey: Journey): [BoxId, BoxId][] {
  const links = new Map<string, [BoxId, BoxId]>()
  for (let i = 1; i < journey.moments.length; i++) {
    const path = pathBetween(request, journey, i - 1, i)
    for (let j = 1; j < path.length; j++) {
      const pair = [path[j - 1], path[j]].sort((a, b) => journey.boxes.indexOf(a) - journey.boxes.indexOf(b)) as [BoxId, BoxId]
      links.set(pair.join('-'), pair)
    }
  }
  return [...links.values()]
}

/** Which failed steps are known by this moment. The inner failure comes first, the outer ones follow. */
export function failuresSoFar(journey: Journey, now: number): Set<string> {
  const failed = new Set<string>()
  const parents = new Map(journey.moments.map((m) => [m.view.step.id, m.view.parentId]))
  const views = new Map(journey.moments.map((m) => [m.view.step.id, m.view]))

  journey.moments.forEach((moment, i) => {
    if (i > now || !moment.view.failedHere || moment.type === 'send') return
    for (let id: string | null = moment.view.step.id; id; id = parents.get(id) ?? null) {
      if (views.get(id)?.step.failed) failed.add(id)
    }
  })
  return failed
}

function boxOf(view: StepView): BoxId {
  switch (view.step.kind) {
    case 'controller':
    case 'external':
    case 'database':
    case 'worker':
      return view.step.kind
    case 'api':
      return 'controller'
    default:
      return 'service'
  }
}

function chain(moment: Moment, byId: Map<string, StepView>, journey: Journey) {
  const stops: { id: string; box: BoxId }[] = []
  if (moment.type === 'work') {
    for (let view: StepView | undefined = moment.view; view?.parentId; view = byId.get(view.parentId)) {
      stops.unshift({ id: view.step.id, box: boxOf(view) })
    }
  }
  if (journey.boxes[0] === 'worker') return [{ id: 'worker', box: 'worker' as BoxId }, ...stops]
  if (!journey.hasController && moment.box !== 'browser') stops.unshift({ id: 'backend', box: 'controller' })
  stops.unshift({ id: 'browser', box: 'browser' })
  return stops
}
