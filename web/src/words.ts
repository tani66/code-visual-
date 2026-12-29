export interface Word {
  meaning: string
  shop: string
}

/** Simple meanings of difficult words. Wherever these words appear in the text, they can be clicked. */
export const words: Record<string, Word> = {
  Frontend: { meaning: 'What you see on the screen', shop: 'The shop counter' },
  Browser: { meaning: 'Chrome or Edge, where the app page opens', shop: 'The customer at the counter' },
  Backend: { meaning: 'The part of the app you cannot see', shop: 'The room behind the counter' },
  API: { meaning: 'A message from the frontend to the backend', shop: 'A slip passed from the counter to the back' },
  Request: { meaning: 'One message from the browser and its whole journey', shop: 'One slip' },
  URL: { meaning: 'The address the message goes to', shop: 'The name written on the slip' },
  Controller: { meaning: 'Code that takes and checks messages', shop: 'Reception' },
  Service: { meaning: 'Code that does the real work', shop: 'The worker in the back' },
  Function: { meaning: 'A piece of code that does one job', shop: 'One task of a worker' },
  Database: { meaning: 'Where data is kept for good', shop: 'The ledger' },
  Log: { meaning: 'The app diary: what happened and when', shop: 'The shop diary' },
  GET: { meaning: 'Read or fetch something', shop: '"Please show me the list"' },
  POST: { meaning: 'Send new data or ask for work', shop: '"Please write down this order"' },
  PUT: { meaning: 'Change saved data', shop: '"Make it 3 instead of 2"' },
  PATCH: { meaning: 'Change one part of saved data', shop: '"Just correct the name"' },
  DELETE: { meaning: 'Remove something', shop: '"Cancel my order"' },
  '200': { meaning: 'It worked', shop: 'Done' },
  '400': { meaning: 'The data sent was not valid', shop: 'The slip is filled in wrong' },
  '401': { meaning: 'Not logged in', shop: 'Tell us your name first' },
  '403': { meaning: 'No permission', shop: 'Staff only' },
  '404': { meaning: 'What was asked for was not found', shop: 'We do not sell that here' },
  '500': { meaning: 'Something went wrong inside the server', shop: 'Something broke in the back' },
}

const spellings: Record<string, string> = {
  request: 'Request',
  requests: 'Request',
  service: 'Service',
  function: 'Function',
  database: 'Database',
  controller: 'Controller',
  frontend: 'Frontend',
  backend: 'Backend',
  Logs: 'Log',
}

const pattern = new RegExp(`(?<![\\w/.:-])(${[...Object.keys(words), ...Object.keys(spellings)].join('|')})(?![\\w/.:-]\\w|\\w)`, 'g')

export function splitWords(text: string): { text: string; word?: string }[] {
  const parts: { text: string; word?: string }[] = []
  let end = 0
  for (const match of text.matchAll(pattern)) {
    if (match.index > end) parts.push({ text: text.slice(end, match.index) })
    parts.push({ text: match[0], word: spellings[match[0]] ?? match[0] })
    end = match.index + match[0].length
  }
  if (end < text.length) parts.push({ text: text.slice(end) })
  return parts
}
