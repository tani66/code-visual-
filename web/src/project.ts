// Which apps and requests belong to the project folder the user chose.
import type { AppInfo, RequestView, Status } from './api.ts'

const clean = (path: string) => path.replaceAll('\\', '/').replace(/\/+$/, '').toLowerCase()

const isInside = (path: string, folder: string) => clean(path) === clean(folder) || clean(path).startsWith(`${clean(folder)}/`)

/** An app belongs to the project if it is inside the chosen folder, or if the chosen folder is a part of the app's project. */
function belongs(app: AppInfo, chosen: string) {
  return (app.appFolder !== null && isInside(app.appFolder, chosen)) || (app.folder !== null && isInside(chosen, app.folder))
}

/** The connected apps of the chosen project. All of them if no folder is chosen. */
export function projectApps(status: Status | null): AppInfo[] {
  if (!status) return []
  const { folder } = status
  return folder ? status.apps.filter((app) => belongs(app, folder)) : status.apps
}

/** Only the requests of the chosen project. An app that never said where it is stays visible. */
export function projectRequests(requests: RequestView[], status: Status | null): RequestView[] {
  const folder = status?.folder
  if (!folder) return requests
  const others = new Set(status.known.filter((app) => app.appFolder !== null && !belongs(app, folder)).map((app) => app.name))
  return requests.filter((r) => r.app === null || !others.has(r.app))
}

export const folderName = (path: string) => path.split(/[\\/]/).filter(Boolean).pop() ?? path
