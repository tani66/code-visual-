// Text that a developer wrote, such as a comment in the code. The free translator inside Chrome and Edge turns it
// into Hindi. It works on this computer, so no text is sent anywhere.
import { inEnglishLetters } from './letters.ts'

interface Translator {
  translate: (text: string) => Promise<string>
}
interface TranslatorMaker {
  availability: (pair: Pair) => Promise<'unavailable' | 'downloadable' | 'downloading' | 'available'>
  create: (options: Pair & { monitor: (m: EventTarget) => void }) => Promise<Translator>
}
interface Pair {
  sourceLanguage: string
  targetLanguage: string
}

const pair: Pair = { sourceLanguage: 'en', targetLanguage: 'hi' }

export type TranslatorState =
  | { is: 'off' | 'missing' | 'needs-click' | 'ready' }
  /** From 0 to 100. The browser gets its Hindi file once. */
  | { is: 'downloading'; percent: number }

let state: TranslatorState = { is: 'off' }
let translator: Translator | null = null
const known = new Map<string, string>()
const waiting = new Set<string>()
const listeners = new Set<() => void>()
let working = false

export function onNotes(tell: () => void) {
  listeners.add(tell)
  return () => void listeners.delete(tell)
}
export const translatorState = () => state
export const translated = (text: string) => known.get(text) ?? null

function tellAll() {
  for (const tell of listeners) tell()
}
function become(next: TranslatorState) {
  state = next
  tellAll()
}

/** Gets the translator ready. The first time the browser only allows that after a click. */
export async function startTranslator() {
  if (state.is === 'ready' || state.is === 'downloading') return
  const maker = (globalThis as { Translator?: TranslatorMaker }).Translator
  if (!maker) return become({ is: 'missing' })
  try {
    const now = await maker.availability(pair)
    if (now === 'unavailable') return become({ is: 'missing' })
    if (now !== 'available') {
      if (!navigator.userActivation?.isActive) {
        become({ is: 'needs-click' })
        document.addEventListener('click', () => void startTranslator(), { once: true })
        return
      }
      become({ is: 'downloading', percent: 0 })
    }
    translator = await maker.create({
      ...pair,
      monitor: (m) =>
        m.addEventListener('downloadprogress', (event) => {
          if (state.is === 'downloading') become({ is: 'downloading', percent: Math.round((event as ProgressEvent).loaded * 100) })
        }),
    })
    become({ is: 'ready' })
    void work()
  } catch {
    become({ is: 'missing' })
  }
}

/** Asks for one text. What is on the screen comes first, so this is called when a text can be seen. */
export function translate(text: string) {
  if (known.has(text) || waiting.has(text)) return
  waiting.add(text)
  void work()
}

async function work() {
  if (working || !translator) return
  working = true
  for (const text of waiting) {
    try {
      known.set(text, await inHindi(text, translator))
    } catch {
      // This text stays in English.
      known.set(text, text)
    }
    waiting.delete(text)
    tellAll()
  }
  working = false
}

/** Names from the code and text in quotes must not be translated, so the translator only sees X1, X2 and so on. */
export async function inHindi(text: string, translator: Translator): Promise<string> {
  const kept: string[] = []
  const safe = text.replace(/"[^"]+"|`[^`]+`|\b(?=\w*[a-z0-9][A-Z]|\w*_)\w+\b/g, (name) => `X${kept.push(name)}`)
  const hindi = inEnglishLetters(await translator.translate(safe))
  return hindi.replace(/\bX(\d+)\b/gi, (mark, n: string) => kept[Number(n) - 1] ?? mark)
}
