import { useEffect, useRef, useState, useSyncExternalStore } from 'react'
import { useLanguage } from '../roman/language.ts'
import { onNotes, translate, translated, translatorState } from '../roman/notes.ts'
import { fixedSentence, sentence } from '../roman/sentences.ts'

interface Props {
  text: string
  /** These can be the words of a developer, such as a comment in the code. */
  developer?: boolean
  /** Says that the browser translated it, because that can be a bit wrong. */
  mark?: boolean
}

/** Any explanation in the chosen language. */
export function Say({ text, developer = false, mark = false }: Props) {
  const { hindi } = useLanguage()
  if (!hindi) return text
  return (developer ? fixedSentence(text) : sentence(text)) ?? <Note key={text} text={text} mark={mark} />
}

/** Text from a developer. It is translated as soon as it can be seen. Until then it is in English. */
function Note({ text, mark }: { text: string; mark: boolean }) {
  const hindi = useSyncExternalStore(onNotes, () => translated(text))
  const place = useRef<HTMLSpanElement>(null)

  useEffect(() => {
    const observer = new IntersectionObserver(([entry]) => {
      if (!entry.isIntersecting) return
      translate(text)
      observer.disconnect()
    })
    observer.observe(place.current!)
    return () => observer.disconnect()
  }, [text])

  const changed = hindi !== null && hindi !== text
  return (
    <>
      <span ref={place} lang={changed ? undefined : 'en'} title={changed ? `English: ${text}` : undefined}>
        {hindi ?? text}
      </span>
      {changed && mark && <span className="auto">Auto-translate, thodi galti ho sakti hai</span>}
    </>
  )
}

/** Tells why the notes of developers are still in English. */
export function TranslatorNews() {
  const { hindi } = useLanguage()
  const state = useSyncExternalStore(onNotes, translatorState)
  const [closed, setClosed] = useState(false)
  if (!hindi || closed || state.is === 'ready' || state.is === 'off') return null
  return (
    <div className="news" role="status">
      <p>
        {state.is === 'downloading' && `Browser apni Hindi file download kar raha hai: ${state.percent}%. Ye sirf pehli baar hota hai. Tab tak developer ke comments English mein dikhenge.`}
        {state.is === 'needs-click' && 'Developer ke comments bhi Hindi mein dekhne ke liye kahin bhi ek click karo.'}
        {state.is === 'missing' && 'Developer ke comments English mein hi dikhenge, kyunki is browser mein free translator nahi hai. Naye Chrome ya Edge mein kholo.'}
      </p>
      {state.is === 'missing' && (
        <button type="button" onClick={() => setClosed(true)}>
          Theek hai
        </button>
      )}
    </div>
  )
}
