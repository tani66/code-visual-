import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr'
import { useCallback, useEffect, useState } from 'react'
import { getRequests, getStatus, type RequestView, type Status } from './api.ts'

const MAX_REQUESTS = 200

/** The Connector does the same: a message that comes every few seconds must not push out what the user did. */
function limit(requests: RequestView[]) {
  if (requests.length <= MAX_REQUESTS) return requests
  const message = (r: RequestView) => r.worker ?? `${r.method} ${r.path}`
  const counts = new Map<string, number>()
  for (const r of requests) counts.set(message(r), (counts.get(message(r)) ?? 0) + 1)
  const most = Math.max(...counts.values())
  const oldest = requests.findLastIndex((r) => counts.get(message(r)) === most)
  return requests.toSpliced(oldest, 1)
}

/** Stays connected to the Connector: new requests right away, and every 3 seconds whether an app is connected. */
export function useConnector() {
  const [requests, setRequests] = useState<RequestView[]>([])
  const [status, setStatus] = useState<Status | null>(null)

  const refreshStatus = useCallback(
    () => getStatus().then(setStatus, () => setStatus(null)),
    [],
  )

  useEffect(() => {
    void refreshStatus()
    const timer = setInterval(refreshStatus, 3000)
    return () => clearInterval(timer)
  }, [refreshStatus])

  useEffect(() => {
    let closed = false
    const hub = new HubConnectionBuilder()
      .withUrl('/live')
      .withAutomaticReconnect({ nextRetryDelayInMilliseconds: () => 2000 })
      .configureLogging(LogLevel.None)
      .build()

    const loadAll = () => getRequests().then((all) => !closed && setRequests(all), () => {})

    hub.on('request', (fresh: RequestView) =>
      setRequests((old) =>
        old.some((r) => r.id === fresh.id)
          ? old.map((r) => (r.id === fresh.id ? fresh : r))
          : limit([fresh, ...old]),
      ),
    )
    hub.onreconnected(loadAll)

    const start = async (): Promise<void> => {
      if (closed) return
      try {
        await hub.start()
        await loadAll()
      } catch {
        if (!closed) setTimeout(start, 2000)
      }
    }
    void start()

    return () => {
      closed = true
      void hub.stop()
    }
  }, [])

  return { requests, status, refreshStatus }
}
