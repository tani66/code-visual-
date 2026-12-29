import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { findActions, isChange, type Action } from './actions.ts'
import type { RequestView } from './api.ts'

const openedAt = Date.now()
/** Wait this long after the last message, so that everything from one click has arrived. */
const SETTLE_MS = 1200
const JUST_NOW_MS = 10_000

export interface Live {
  actions: Action[]
  request: RequestView | undefined
  /** Whether the user did this after opening the page, so it is not an old one. */
  isNew: boolean
  show: (id: string) => void
  goLive: () => void
  /** The user wants to read, so nothing may change by itself. */
  hold: () => void
}

/** Decides what the Live screen shows: each new action as it happens, unless the user is reading. */
export function useLive(requests: RequestView[], folder: string | null, ready: boolean): Live {
  const [automatic] = useState(() => new Set<string>())
  const actions = useMemo(() => findActions(requests, automatic), [requests, automatic])
  const [shown, setShown] = useState<{ id: string; isNew: boolean } | null>(null)
  const [following, setFollowing] = useState(true)
  const opened = useRef<string | null>(null)

  // Another project starts fresh, so nothing of the old one stays on the screen.
  const [project, setProject] = useState(folder)
  if (ready && project !== folder) {
    setProject(folder)
    setShown(null)
    setFollowing(true)
  }

  // Only the last 200 messages are kept. What is on the screen stays there, also when it is not one of them any more.
  const found = requests.find((r) => r.id === shown?.id)
  const [last, setLast] = useState(found)
  if (found && found !== last) setLast(found)
  const request = found ?? (requests.length > 0 && last?.id === shown?.id ? last : undefined)
  const newest = actions[0]

  const open = useCallback((action: Action, isNew: boolean) => {
    opened.current = action.main.id
    setShown({ id: action.main.id, isNew })
    setFollowing(true)
  }, [])

  useEffect(() => {
    if (!ready || !newest || (request && newest.main.id === opened.current)) return
    if (request && !newest.ids.has(request.id) && newest.startedAt < Date.parse(request.startedAt) && opened.current === request.id) return

    // Stay with the message that was opened, unless the real change of this click came in later.
    const before = opened.current !== null && newest.ids.has(opened.current) ? requests.find((r) => r.id === opened.current) : undefined
    if (request && before && (isChange(before) || !isChange(newest.main))) return

    const now = Date.now()
    // Without focus the user is in their own app, pressing buttons there.
    const inOwnApp = !document.hasFocus() && now - newest.startedAt < JUST_NOW_MS
    if (request && !following && !inOwnApp) return

    const end = Math.max(...newest.requests.map((r) => Date.parse(r.startedAt) + r.durationMs))
    const timer = setTimeout(() => open(newest, newest.startedAt > openedAt), Math.min(Math.max(0, end + SETTLE_MS - now), SETTLE_MS))
    return () => clearTimeout(timer)
  }, [ready, newest, requests, request, following, open])

  const show = useCallback((id: string) => {
    setShown({ id, isNew: true })
    setFollowing(false)
  }, [])
  const goLive = useCallback(() => newest && open(newest, true), [newest, open])
  const hold = useCallback(() => setFollowing(false), [])

  return { actions, request, isNew: shown?.isNew ?? false, show, goLive, hold }
}
