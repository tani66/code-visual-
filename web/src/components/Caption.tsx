import type { ReactNode } from 'react'
import type { Tool } from '../api.ts'
import type { Moment } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'
import { WithMeaning } from './Easy.tsx'
import { Say } from './Say.tsx'

interface Props {
  /** Such as "Step 3 / 10: Service". */
  label: string
  moment: Moment
  /** What this box is for, or null if it was said before. */
  role: string | null
  failed: boolean
  /** The libraries and outside services that this step uses. */
  tools: Tool[]
  /** Back and Next. They stay above the text, so they never move when the text gets longer. */
  controls: ReactNode
}

/** The only text to read: what happens in this step, in one short sentence. */
export function Caption({ label, moment, role, failed, tools, controls }: Props) {
  const { t, pick } = useLanguage()
  return (
    <section className={failed ? 'caption caption-failed' : 'caption'}>
      <div className="caption-bar">
        <p className="caption-step">{label}</p>
        {controls}
      </div>
      <p className="caption-say"><Say text={moment.say} /></p>
      {moment.fact && <p className={moment.view.failedHere && moment.type !== 'send' ? 'caption-fact bad' : 'caption-fact'}>{t(moment.fact)}</p>}
      {tools.length > 0 && (
        <div className="uses">
          <span>{pick('Uses', 'Ye use karta hai')}</span>
          {tools.map((tool) => (
            <WithMeaning key={tool.name} text={tool.name} name={tool.name} className="tool">
              <span>{tool.for ? t(tool.for) : pick('A ready-made library', 'Ek bani-banayi library')}</span>
            </WithMeaning>
          ))}
        </div>
      )}
      {role && moment.type !== 'answer' && <p className="quiet">{t(role)}</p>}
    </section>
  )
}
