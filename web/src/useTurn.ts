import { useEffect, useRef, useState, type RefObject } from 'react'

/** Degrees for one pixel of the mouse. 900 pixels turn it all the way around. */
const DEGREES = 0.4
/** How closely it follows the mouse. A lower number is slower and softer. */
const CLOSE = 5
/** On the way back it is slower, because nobody is moving it. */
const SOFT = 2.2
/** A click is not always perfectly still. Only a longer way than this turns the picture. */
const STILL = 4

/**
 * How far the picture is turned, in radians. Hold it and pull to the side to turn it all the way around.
 * It turns back to the front when the mouse leaves it, and when another step is shown.
 */
export function useTurn(space: RefObject<HTMLElement | null>, step: string): number {
  const [turn, setTurn] = useState(0)
  const goHome = useRef(() => {})

  useEffect(() => {
    const over = space.current!
    const calm = matchMedia('(prefers-reduced-motion: reduce)')
    let seen = 0
    let goal = 0
    let speed = CLOSE
    let held: { x: number; goal: number; moved: boolean } | null = null
    let wasPulled = false
    let frame = 0
    let last = 0

    const draw = (time: number) => {
      const passed = Math.min(50, Math.max(0, time - last))
      last = time
      seen += (goal - seen) * (calm.matches ? 1 : 1 - Math.exp((-speed * passed) / 1000))
      const arrived = Math.abs(goal - seen) < 0.05
      // Whole rounds do not count. At the front it is exactly 0, so the text is perfectly straight there.
      if (arrived) seen = goal
      if (arrived && !held) seen = goal = goal % 360
      setTurn((seen * Math.PI) / 180)
      frame = arrived ? 0 : requestAnimationFrame(draw)
    }
    const start = () => {
      if (frame !== 0) return
      last = performance.now()
      frame = requestAnimationFrame(draw)
    }
    goHome.current = () => {
      if (goal === 0 && seen === 0) return
      held = null
      over.removeAttribute('data-held')
      // The nearest front, so it does not turn all the rounds back.
      goal = 360 * Math.round(seen / 360)
      speed = SOFT
      start()
    }

    const hold = (event: PointerEvent) => {
      wasPulled = false
      if (event.isPrimary && event.button === 0) held = { x: event.clientX, goal: seen, moved: false }
    }
    const pull = (event: PointerEvent) => {
      if (!held || !event.isPrimary) return
      const way = event.clientX - held.x
      if (!held.moved) {
        if (Math.abs(way) < STILL) return
        held = { x: event.clientX, goal: seen, moved: true }
        wasPulled = true
        over.setPointerCapture(event.pointerId)
        over.setAttribute('data-held', '')
        return
      }
      goal = held.goal + way * DEGREES
      speed = CLOSE
      start()
    }
    const release = (event: PointerEvent) => {
      const { type, pointerType } = event
      if (!event.isPrimary) return
      held = null
      over.removeAttribute('data-held')
      // A finger always leaves when it lets go. So there a short touch turns the picture back.
      if (type === 'pointerup' && pointerType === 'touch' && !wasPulled) goHome.current()
    }
    const leave = (event: PointerEvent) => {
      if (event.pointerType !== 'touch' && !held?.moved) goHome.current()
    }
    // Whoever pulls at a name wants to turn the picture, not to go to that step.
    const click = (event: MouseEvent) => {
      if (wasPulled) event.stopPropagation()
      wasPulled = false
    }

    over.addEventListener('pointerdown', hold)
    over.addEventListener('pointermove', pull)
    over.addEventListener('pointerup', release)
    over.addEventListener('pointercancel', release)
    over.addEventListener('pointerleave', leave)
    over.addEventListener('click', click, true)
    return () => {
      cancelAnimationFrame(frame)
      over.removeEventListener('pointerdown', hold)
      over.removeEventListener('pointermove', pull)
      over.removeEventListener('pointerup', release)
      over.removeEventListener('pointercancel', release)
      over.removeEventListener('pointerleave', leave)
      over.removeEventListener('click', click, true)
    }
  }, [space])

  useEffect(() => goHome.current(), [step])
  return turn
}
