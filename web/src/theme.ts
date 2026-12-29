import { useSyncExternalStore } from 'react'

export type Theme = 'dark' | 'light'

// public/theme.js reads the same key before the first paint, so the page never flashes in the wrong colors.
const SAVED = 'codevisual.theme'
let theme: Theme = localStorage.getItem(SAVED) === 'light' ? 'light' : 'dark'
const listeners = new Set<() => void>()

function paint(next: Theme) {
  theme = next
  document.documentElement.dataset.theme = next
  document.querySelector('meta[name="theme-color"]')?.setAttribute('content', next === 'light' ? '#ffffff' : '#1d1e21')
  for (const tell of listeners) tell()
}

/** Changes the colors. The new ones open as a circle around the button that was pressed. */
export function setTheme(next: Theme, button: Element) {
  if (next === theme) return
  localStorage.setItem(SAVED, next)
  if (!document.startViewTransition || matchMedia('(prefers-reduced-motion: reduce)').matches) return paint(next)

  const spot = button.getBoundingClientRect()
  const root = document.documentElement
  root.style.setProperty('--iris-x', `${((spot.left + spot.width / 2) / window.innerWidth) * 100}%`)
  root.style.setProperty('--iris-y', `${((spot.top + spot.height / 2) / window.innerHeight) * 100}%`)
  document.startViewTransition(() => paint(next))
}

export const useTheme = (): Theme =>
  useSyncExternalStore(
    (tell) => {
      listeners.add(tell)
      return () => listeners.delete(tell)
    },
    () => theme,
  )
