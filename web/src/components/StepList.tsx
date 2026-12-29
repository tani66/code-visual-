import { useEffect, useRef } from 'react'
import { duration, places, type Journey } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'
import { Say } from './Say.tsx'

interface Props {
  journey: Journey
  now: number
  failures: Set<string>
  onPick: (moment: number) => void
}

/** Every step of the journey. Click one to go straight to it. */
export function StepList({ journey, now, failures, onPick }: Props) {
  const { t, pick } = useLanguage()
  const list = useRef<HTMLOListElement>(null)

  // Keep the current step in view, but only move this list and never the page.
  useEffect(() => {
    const box = list.current!
    const row = box.children[now] as HTMLElement
    const top = row.offsetTop - box.offsetTop
    if (top < box.scrollTop || top + row.offsetHeight > box.scrollTop + box.clientHeight) {
      box.scrollTo({ top: top - box.clientHeight / 3 })
    }
  }, [now])

  return (
    <ol className="steps" ref={list} aria-label={pick('All steps', 'Saare steps')}>
      {journey.moments.map((moment, i) => {
        const failed = moment.type !== 'send' && failures.has(moment.view.step.id)
        const time = moment.type === 'work' ? moment.view.step.durationMs : null
        return (
          <li key={moment.key}>
            <button
              type="button"
              aria-current={i === now ? 'step' : undefined}
              className={failed ? 'step-failed' : i < now ? 'step-done' : ''}
              style={{ paddingLeft: `calc(var(--pad) + ${Math.min(moment.depth, 3) * 1.125}rem)` }}
              onClick={() => onPick(i)}
            >
              <span className="step-number">{i + 1}</span>
              <span className="step-what"><Say text={moment.say} /></span>
              <span className="quiet">
                {places[moment.box].title}
                {time !== null && `, ${t(duration(time))}`}
              </span>
            </button>
          </li>
        )
      })}
    </ol>
  )
}
