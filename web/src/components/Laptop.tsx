import { useEffect, useRef, useState } from 'react'
import { useLanguage } from '../roman/language.ts'

/** One click of the small Python demo shop. */
const boxes = [
  { title: 'Browser', name: 'Your page' },
  { title: 'Controller', name: 'orders_api.py' },
  { title: 'Service', name: 'order_service.py' },
  { title: 'Database', name: 'orders' },
]
const story: { box: number; english: string; hindi: string }[] = [
  { box: 0, english: 'The page asks the backend: pay the order.', hindi: 'Page backend se kehta hai: order ka payment karo.' },
  { box: 1, english: 'orders_api.py takes the message.', hindi: 'orders_api.py message leta hai.' },
  { box: 2, english: 'order_service.py pays the order.', hindi: 'order_service.py payment karta hai.' },
  { box: 3, english: 'A change is saved in "orders".', hindi: '"orders" mein badlav save hota hai.' },
  { box: 0, english: 'The page gets the answer: it worked.', hindi: 'Page ko jawab milta hai: ho gaya.' },
]

/** The laptop waits a little to the side. This is also where it goes back to when the mouse leaves. */
const REST = { turn: -14, lean: 0.5 }
/** Degrees for one pixel of the mouse: 600 pixels turn it all the way around. */
const DEGREES = 0.6
/** How closely it follows. A higher number stays nearer to the mouse, a lower one is softer. */
const CLOSE = 6
/** On the way back it is slower, because nobody is moving it. */
const SOFT = 2.5

const calm = () => matchMedia('(prefers-reduced-motion: reduce)').matches

/** A laptop in 3D. It turns with the mouse, in every direction, but only while the mouse is over it. */
export function Laptop() {
  const reach = useRef<HTMLDivElement>(null)
  const laptop = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (calm()) return
    const over = reach.current!
    const seen = { ...REST }
    const goal = { ...REST }
    let speed = CLOSE
    let mouse: number | null = null
    let frame = 0
    let last = 0

    const draw = (time: number) => {
      const near = 1 - Math.exp((-speed * Math.min(50, time - last)) / 1000)
      last = time
      seen.turn += (goal.turn - seen.turn) * near
      seen.lean += (goal.lean - seen.lean) * near
      const arrived = Math.abs(goal.turn - seen.turn) < 0.05 && Math.abs(goal.lean - seen.lean) < 0.005
      laptop.current!.style.transform = `translateZ(-150px) rotateX(${(-17 - seen.lean * 8).toFixed(2)}deg) rotateY(${seen.turn.toFixed(2)}deg)`
      frame = arrived ? 0 : requestAnimationFrame(draw)
    }
    const start = () => {
      if (frame !== 0) return
      last = performance.now()
      frame = requestAnimationFrame(draw)
    }
    const follow = (event: PointerEvent) => {
      // Only the movement counts, not the place. So it never spins by itself when the mouse comes in.
      if (mouse === null) goal.turn = seen.turn
      else goal.turn += (event.clientX - mouse) * DEGREES
      mouse = event.clientX
      const all = over.getBoundingClientRect()
      goal.lean = Math.min(1, Math.max(0, (event.clientY - all.top) / all.height))
      speed = CLOSE
      start()
    }
    const rest = () => {
      mouse = null
      // The nearest front, so it does not turn all the rounds back.
      goal.turn = REST.turn + 360 * Math.round((seen.turn - REST.turn) / 360)
      goal.lean = REST.lean
      speed = SOFT
      start()
    }

    over.addEventListener('pointermove', follow)
    over.addEventListener('pointerleave', rest)
    return () => {
      cancelAnimationFrame(frame)
      over.removeEventListener('pointermove', follow)
      over.removeEventListener('pointerleave', rest)
    }
  }, [])

  return (
    <div className="scene" aria-hidden="true">
      <div ref={laptop} className="laptop">
        <i className="floor" />
        <div className="deck">
          <i className="keys" />
          <i className="touchpad" />
        </div>
        <i className="deck-front" />
        <i className="deck-side deck-left" />
        <i className="deck-side deck-right" />
        <i className="deck-back" />
        <div className="lid">
          <i className="lid-side lid-left" />
          <i className="lid-side lid-right" />
          <i className="lid-top" />
          <i className="lid-bottom" />
          <i className="lid-back" />
          <Story />
        </div>
      </div>
      {/* The place of the laptop. It stays the same while the laptop turns, so the mouse does not fall off when only its thin side is seen. */}
      <div ref={reach} className="reach" />
    </div>
  )
}

/** What is on the screen: one action that plays by itself, again and again. */
function Story() {
  const { pick } = useLanguage()
  const [step, setStep] = useState(() => (calm() ? 2 : 0))

  useEffect(() => {
    if (calm()) return
    const isLast = step === story.length - 1
    const timer = setTimeout(() => setStep(isLast ? 0 : step + 1), isLast ? 3200 : 2000)
    return () => clearTimeout(timer)
  }, [step])

  const now = story[step]
  return (
    <div className="screen">
      <p className="screen-title">{pick('Pay the order', 'Order ka payment')}</p>
      <div className="screen-boxes">
        {boxes.map((box, i) => (
          <div key={box.title} className={i === now.box ? 'mini mini-now' : story.slice(0, step).some((s) => s.box === i) ? 'mini mini-done' : 'mini'}>
            <b>{box.title}</b>
            <span>{box.name}</span>
          </div>
        ))}
        <span className="screen-slip" style={{ left: `${now.box * 25 + 12.5}%` }}>{step === story.length - 1 ? '200' : 'POST'}</span>
      </div>
      <div className="screen-text">
        <span className="screen-step">Step {step + 1} / {story.length}: {boxes[now.box].title}</span>
        <p key={step}>
          {pick(now.english, now.hindi).split(' ').map((word, i) => (
            <span key={i} style={{ animationDelay: `${i * 45}ms` }}>{word} </span>
          ))}
        </p>
      </div>
    </div>
  )
}
