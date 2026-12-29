import { useLanguage } from '../roman/language.ts'
import { Laptop } from './Laptop.tsx'

/** The top of the Connect screen: what Code Visual does. Everything about your project is only in the steps below it. */
export function Hero({ onOpenLive }: { /** Only when an app is connected. */ onOpenLive: (() => void) | null }) {
  const { pick } = useLanguage()
  return (
    <div className="hero">
      <p className="wordmark" aria-hidden="true">Code Visual</p>
      <div className="hero-text">
        <h2>{pick('Press a button. Watch your code work.', 'Button dabao. Apna code chalte dekho.')}</h2>
        <p>{pick('See what happens in the backend, step by step, with the real file and line.', 'Backend mein kya hota hai, ek ek step dekho, asli file aur line ke saath.')}</p>
        {onOpenLive && <button type="button" className="primary" onClick={onOpenLive}>{pick('Open Live', 'Live kholo')}</button>}
      </div>
      <Laptop />
    </div>
  )
}
