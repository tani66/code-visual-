// The shape of the data that comes from the Connector, and the functions that ask for it.

export type StepKind = 'api' | 'controller' | 'service' | 'external' | 'database' | 'other' | 'worker'

export interface LogLine {
  time: string
  level: 'info' | 'warning' | 'error'
  text: string
}

export interface StepView {
  step: {
    id: string
    kind: StepKind
    title: string
    durationMs: number
    class: string | null
    function: string | null
    method: string | null
    /** The address as the backend's code writes it, such as "/orders/{id}". */
    route: string | null
    status: number | null
    failed: boolean
    reason: string | null
    input: string | null
    output: string | null
  }
  /** The short name of its class, or of its file in Python. */
  name: string | null
  parentId: string | null
  failedHere: boolean
  /** The step in one short sentence. */
  say: string
  /** One exact thing from the recorded data, such as "The result: yes." */
  fact: string | null
  what: string
  why: string
  /** What the function is for, going by its name, such as "change line". */
  job: string | null
  /** The part of the app its class belongs to, such as "edit lock". */
  area: string | null
  logs: LogLine[]
  /** How often this ran. Work done for every page of a file is shown once. */
  times: number
  /** The well-known name of an outside service, such as "Azure file storage". */
  service: string | null
}

export interface RequestView {
  id: string
  app: string | null
  startedAt: string
  durationMs: number
  method: string | null
  path: string | null
  status: number | null
  failed: boolean
  answerSay: string
  answerFact: string | null
  answerWhat: string
  answerWhy: string
  answerData: string | null
  steps: StepView[]
  /** The background worker that did this by itself, or null if it is a message from the page. */
  worker: string | null
  workerArea: string | null
  /** The requests that gave the worker this work. Empty if that is not known. */
  startedBy: string[]
}

export interface CodeView {
  sure: boolean
  note: string | null
  file: string | null
  fullPath: string | null
  line: number | null
  summary: string | null
  lines: CodeLine[]
  /** The function in simple words, and then the helpers it uses. */
  functions: ExplainedFunction[]
}

export interface CodeLine {
  number: number
  text: string
}

export interface ExplainedLine {
  line: number
  endLine: number
  depth: number
  text: string
  note: string | null
  calls: string[]
}

export interface ExplainedFunction {
  name: string
  line: number
  summary: string | null
  explained: ExplainedLine[]
  lines: CodeLine[]
}

export interface Meaning {
  text: string | null
  note: string | null
}

/** One thing the backend does. Inside are the things that only happen if it is so. */
export interface Rule {
  text: string
  /** What the recorded run shows about it, such as "Fine this time." */
  thisTime: string | null
  inside: Rule[]
}

export interface Overview {
  purpose: string | null
  worker: string | null
  rules: Rule[]
  thisTime: string[]
  tools: Tool[]
}

/** A ready-made library or an outside service, and the steps that use it. */
export interface Tool {
  name: string
  for: string | null
  steps: string[]
}

export interface MapItem {
  name: string
  path: string
  isFolder: boolean
  secret: boolean
  sure: boolean
  meaning: string
  children: MapItem[]
}

export interface AppInfo {
  name: string
  folder: string | null
  appFolder: string | null
}

export interface Status {
  /** Connected right now. */
  apps: AppInfo[]
  /** Every app since Code Visual started. */
  known: AppInfo[]
  folder: string | null
  ai: { ready: boolean; model: string }
}

export interface BackendList {
  backends: {
    path: string
    name: string
    url: string | null
    state: 'ready' | 'busy' | 'connected'
    busyPort: number | null
  }[]
  otherLanguages: string[]
}

async function get<T>(url: string, signal?: AbortSignal): Promise<T> {
  const response = await fetch(url, { signal })
  if (!response.ok) throw new Error(`${url}: ${response.status}`)
  return response.json()
}

/** The folder that was disconnected while the running Connector could not let go of it yet. */
const LET_GO = 'codevisual.disconnected'

export async function getStatus(): Promise<Status> {
  const status = await get<Status>('/api/status')
  return status.folder !== null && status.folder === localStorage.getItem(LET_GO) ? { ...status, folder: null } : status
}
export const getBackends = () => get<BackendList>('/api/backends')
export const getRequests = () => get<RequestView[]>('/api/requests')
export const getMap = (signal: AbortSignal) => get<MapItem>('/api/project/map', signal)
export const getFile = (path: string) => get<CodeView>(`/api/project/file?path=${encodeURIComponent(path)}`)
/** The code of steps that were already asked for, so a card is complete at once and does not jump. */
const codes = new Map<string, CodeView>()
const codeKey = (requestId: string, stepId: string, folder: string | null) => `${requestId} ${stepId} ${folder}`

const noFolder: CodeView = { sure: false, note: 'First choose your project folder on the Connect screen.', file: null, fullPath: null, line: null, summary: null, lines: [], functions: [] }

export const readyCode = (requestId: string, stepId: string, folder: string | null) => codes.get(codeKey(requestId, stepId, folder)) ?? null

export async function getCode(requestId: string, stepId: string, folder: string | null): Promise<CodeView> {
  const code = folder === null ? noFolder : await get<CodeView>(`/api/requests/${requestId}/steps/${stepId}/code`)
  if (codes.size > 300) codes.clear()
  codes.set(codeKey(requestId, stepId, folder), code)
  return code
}

/** Asks for the code of the next step early. */
export function prepareCode(requestId: string, stepId: string, folder: string | null) {
  if (!readyCode(requestId, stepId, folder)) getCode(requestId, stepId, folder).catch(() => {})
}
export const getOverview = (requestId: string, signal: AbortSignal) => get<Overview>(`/api/requests/${requestId}/overview`, signal)
export const getMeaning = (requestId: string, stepId: string, signal: AbortSignal) =>
  get<Meaning>(`/api/requests/${requestId}/steps/${stepId}/meaning`, signal)

/** Returns the reason if the folder is not usable, or null if it is fine. */
export async function chooseFolder(path: string): Promise<string | null> {
  const problem = await send('/api/project', path)
  if (!problem) localStorage.removeItem(LET_GO)
  return problem
}

/** From then on no folder is chosen. The files in it stay as they are. */
export async function disconnectFolder(folder: string) {
  const response = await fetch('/api/project', { method: 'DELETE' })
  if (response.ok) localStorage.removeItem(LET_GO)
  // A Connector that was started before this was built does not know it. Then the website leaves the folder out by itself.
  else localStorage.setItem(LET_GO, folder)
}

/** Opens a window that runs the backend. Returns the reason if that is not possible, or null if it is fine. */
export const runBackend = (path: string) => send('/api/backends/run', path)

/** Opens the Windows folder window. Returns null if the user closed it. */
export async function browseFolder(): Promise<string | null> {
  const response = await fetch('/api/project/browse', { method: 'POST' })
  if (!response.ok) throw new Error(`browse: ${response.status}`)
  return (await response.json()).path
}

async function send(url: string, path: string): Promise<string | null> {
  const response = await fetch(url, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ path }),
  })
  return response.ok ? null : (await response.json()).problem
}
