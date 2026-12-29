import { useLanguage } from '../roman/language.ts'
import { setTheme, useTheme } from '../theme.ts'

/** One button with a sun and a moon. The knob is on the colors you see now, and a press changes them. */
export function ThemeButton() {
  const theme = useTheme()
  const { pick } = useLanguage()
  const next = theme === 'dark' ? 'light' : 'dark'
  const says = next === 'light' ? pick('Change to light colors', 'Light rang karo') : pick('Change to dark colors', 'Dark rang karo')
  return (
    <button type="button" className={`theme theme-${theme}`} title={says} aria-label={says} onClick={(event) => setTheme(next, event.currentTarget)}>
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <circle cx="12" cy="12" r="4.2" fill="currentColor" />
        <path d="M12 2.5v2.6M12 18.9v2.6M2.5 12h2.6M18.9 12h2.6M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
      </svg>
      <svg viewBox="0 0 24 24" aria-hidden="true">
        <path d="M20.5 14.2A8.8 8.8 0 0 1 9.8 3.5a8.8 8.8 0 1 0 10.7 10.7Z" fill="currentColor" />
      </svg>
    </button>
  )
}
