// Turns single messages into what the user did. One click often sends several messages at once.
import type { RequestView } from './api.ts'
import { capital, shortIds } from './journey.ts'

/** Messages that start this close together come from the same click. */
const SAME_CLICK_MS = 1500
const LONGEST_CLICK_MS = 8000
/** The same kind of message again after a short pause still belongs to the same job, such as saving 100 lines one by one. */
const SAME_JOB_MS = 10_000
/** Background work that ended longer ago is only in the History. */
const RECENT_WORK_MS = 5 * 60_000

export interface Action {
  /** Oldest first. Messages of the same kind are here once. */
  requests: RequestView[]
  /** How often each of these kinds of message was sent. */
  times: number[]
  /** Every message, also the repeated ones. */
  ids: Set<string>
  /** The most telling message, the one to show first. */
  main: RequestView
  startedAt: number
}

export const isChange = (request: RequestView) => request.method !== 'GET'

/**
 * Newest first. "automatic" remembers which messages the page sent by itself. Without it, one of them would look
 * like a click as soon as the older ones are gone from the memory.
 */
export function findActions(requests: RequestView[], automatic = new Set<string>()): Action[] {
  const actions: RequestView[][] = []
  // Work in the background is not a click. It is shown next to the click that started it.
  for (const request of withoutAutomatic(requests.filter((r) => !r.worker), automatic)) {
    const last = actions[actions.length - 1]
    if (last && (isSameClick(last, request) || isSameJob(last, request))) last.push(request)
    else actions.push([request])
  }
  return actions.reverse().map((all) => ({
    ...kindsOf(all),
    ids: new Set(all.map((r) => r.id)),
    main: all.reduce((best, r) => (importance(r) > importance(best) ? r : best)),
    startedAt: start(all[0]),
  }))
}

/** Such as "Save the orders", or the address if no function took the message. */
export function titleOf(request: RequestView): string {
  if (request.worker) return `Background work: ${request.workerArea ?? request.worker}`
  const job = request.steps.find((s) => s.step.kind === 'controller')?.job
  return job ? capital(job) : `${request.method} ${shortIds(request.path ?? '')}`
}

/** The newest background work, if this click started it or if both happened around the same time. */
export function findWork(requests: RequestView[], shown: RequestView, clickIds: Set<string>): RequestView | undefined {
  if (shown.worker) return undefined
  const work = requests.filter((r) => r.worker).toSorted((a, b) => start(b) - start(a))
  return work.find((w) => w.startedBy.some((id) => id === shown.id || clickIds.has(id))) ?? work.find((w) => w.startedBy.length > 0 && Math.abs(start(shown) - (start(w) + w.durationMs)) < RECENT_WORK_MS)
}

const start = (request: RequestView) => Date.parse(request.startedAt)

/** The message without its numbers and ids: saving line 7 and saving line 8 are the same kind. */
const kindOf = (r: RequestView) => `${r.method} ${(r.path ?? '').replace(/\/(\d+|[0-9a-f]{8}-[0-9a-f-]{27})(?=\/|$)/gi, '/#')}`

const isSameClick = (action: RequestView[], next: RequestView) =>
  start(next) - start(action[action.length - 1]) <= SAME_CLICK_MS && start(next) - start(action[0]) <= LONGEST_CLICK_MS

function isSameJob(action: RequestView[], next: RequestView) {
  const before = action.findLast((r) => kindOf(r) === kindOf(next))
  // The very same address again is a new press of the button, not the next line of a long job.
  return before !== undefined && start(next) - start(before) <= SAME_JOB_MS && !action.some((r) => r.path === next.path && r.method === next.method)
}

function kindsOf(all: RequestView[]) {
  const kinds = new Map<string, RequestView[]>()
  for (const r of all) kinds.set(kindOf(r), [...(kinds.get(kindOf(r)) ?? []), r])
  const groups = [...kinds.values()]
  return { requests: groups.map((g) => g[0]), times: groups.map((g) => g.length) }
}

/** Oldest first, without the messages that a page sends by itself again and again. */
function withoutAutomatic(requests: RequestView[], automatic: Set<string>): RequestView[] {
  const before = new Map<string, { at: number; gap: number }>()
  return requests.toSorted((a, b) => start(a) - start(b)).filter((request) => {
    if (/\/(heartbeat|ping|keep-?alive|health)$/i.test(request.path ?? '')) return false

    const key = `${request.method} ${request.path}`
    const old = before.get(key)
    const gap = old ? start(request) - old.at : Infinity
    before.set(key, { at: start(request), gap })
    if (automatic.has(request.id)) return false
    if (!old) return true

    // A person does not click like a clock. Nearly equal pauses mean that a timer sent it.
    const likeAClock = gap < 120_000 && gap > SAME_CLICK_MS && Math.abs(gap - old.gap) < Math.max(gap, old.gap) * 0.25
    const askedAgain = !isChange(request) && gap > SAME_CLICK_MS && gap < 15_000
    if (likeAClock || askedAgain) automatic.add(request.id)
    return !automatic.has(request.id)
  })
}

/** A change says more than reading, and reading says more than small jobs such as locks. */
function importance(request: RequestView) {
  const small = /lock|token|session|refresh|telemetry|notification/i.test(request.path ?? '')
  return (small ? 0 : isChange(request) ? 2 : 1) * 10_000 + request.steps.length
}
