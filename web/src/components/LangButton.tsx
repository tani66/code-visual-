import { setLanguage, useLanguage } from '../roman/language.ts'

/** Changes every explanation between English and Roman Hindi. */
export function LangButton() {
  const { hindi } = useLanguage()
  const next = hindi ? 'Change to English' : 'Change to Roman Hindi'
  return (
    <button type="button" title={next} aria-label={`Lang: ${next}`} onClick={() => setLanguage(hindi ? 'en' : 'hi')}>
      Lang
    </button>
  )
}
