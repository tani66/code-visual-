import { useId, useRef, type ReactNode } from 'react'
import { useLanguage } from '../roman/language.ts'
import { splitWords, words } from '../words.ts'

/** Shows text. Click a difficult word in it to see what it means. */
export function Easy({ text }: { text: string }) {
  return splitWords(text).map((part, i) =>
    part.word ? <WordButton key={i} text={part.text} word={part.word} /> : part.text,
  )
}

function WordButton({ text, word }: { text: string; word: string }) {
  const { meaning, shop } = words[word]
  const { t, pick } = useLanguage()
  return (
    <WithMeaning text={text} name={word} className="word">
      <span>{t(meaning)}</span>
      <span className="quiet">{pick('In a shop', 'Dukaan mein')}: {t(shop)}</span>
    </WithMeaning>
  )
}

/** A button that says what it means when it is clicked. */
export function WithMeaning({ text, name, className, children }: { text: string; name: string; className: string; children: ReactNode }) {
  const id = useId()
  const button = useRef<HTMLButtonElement>(null)

  const place = (popover: HTMLElement) => {
    const spot = button.current!.getBoundingClientRect()
    // The page is drawn smaller than its own numbers (--size), but the place of the button is in real pixels.
    const size = button.current!.currentCSSZoom ?? 1
    const [left, top, bottom] = [spot.left / size, spot.top / size, spot.bottom / size]
    const [screenWidth, screenHeight] = [window.innerWidth / size, window.innerHeight / size]
    const width = 260
    popover.style.left = `${Math.max(8, Math.min(left, screenWidth - width - 8))}px`
    const below = bottom + 130 < screenHeight
    popover.style.top = below ? `${bottom + 6}px` : 'auto'
    popover.style.bottom = below ? 'auto' : `${screenHeight - top + 6}px`
  }

  return (
    <>
      <button ref={button} type="button" className={className} popoverTarget={id}>
        {text}
      </button>
      <span
        id={id}
        popover="auto"
        className="word-meaning"
        onBeforeToggle={(event) => event.newState === 'open' && place(event.currentTarget)}
      >
        <strong>{name}</strong>
        {children}
      </span>
    </>
  )
}
