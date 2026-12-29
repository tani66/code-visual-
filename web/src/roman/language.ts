import { useSyncExternalStore } from 'react'
import { startTranslator } from './notes.ts'
import { sentence, title } from './sentences.ts'

export type Language = 'en' | 'hi'

interface Voice {
  hindi: boolean
  /** A sentence that Code Visual or its Connector wrote. */
  t: (text: string) => string
  /** The name of an action, such as "Save the orders". */
  title: (text: string) => string
  /** The text of the website itself, written in both languages. */
  pick: <T>(english: T, hindi: T) => T
}

const voices: Record<Language, Voice> = {
  en: { hindi: false, t: (text) => text, title: (text) => text, pick: (english) => english },
  hi: { hindi: true, t: (text) => sentence(text) ?? text, title, pick: (_, hindi) => hindi },
}

const SAVED = 'codevisual.language'
let language: Language = localStorage.getItem(SAVED) === 'hi' ? 'hi' : 'en'
const listeners = new Set<() => void>()

function speak(next: Language) {
  language = next
  document.documentElement.lang = next === 'hi' ? 'hi-Latn' : 'en'
  if (next === 'hi') void startTranslator()
}
speak(language)

export function setLanguage(next: Language) {
  speak(next)
  localStorage.setItem(SAVED, next)
  for (const tell of listeners) tell()
}

export const useLanguage = (): Voice =>
  voices[
    useSyncExternalStore(
      (tell) => {
        listeners.add(tell)
        return () => listeners.delete(tell)
      },
      () => language,
    )
  ]
