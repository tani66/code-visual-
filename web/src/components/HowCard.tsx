import type { Overview, Rule } from '../api.ts'
import { useLanguage } from '../roman/language.ts'
import { Part } from './Part.tsx'
import { Say } from './Say.tsx'

/** The whole action in simple words: what it is for, what the backend does one by one, and what happened this time. */
export function HowCard({ overview }: { overview: Overview | null }) {
  const { t, pick } = useLanguage()
  if (!overview) return <div className="card" />
  return (
    <div className="card">
      {overview.purpose && (
        <Part title={pick('What is it for?', 'Ye kis liye hai?')}>
          <p className="how-purpose"><Say text={overview.purpose} developer mark /></p>
        </Part>
      )}
      {overview.rules.length > 0 && (
        <Part title={pick('What does the backend do?', 'Backend kya karta hai?')}>
          <Rules rules={overview.rules} />
        </Part>
      )}
      {overview.tools.length > 0 && (
        <Part title={pick('What does it use?', 'Isme kya kya use hota hai?')}>
          <dl className="tools">
            {overview.tools.map((tool) => (
              <div key={tool.name}>
                <dt>{tool.name}</dt>
                <dd>{t(tool.for ?? 'a ready-made library')}</dd>
              </div>
            ))}
          </dl>
        </Part>
      )}
      <Part title={pick('What happened this time?', 'Is baar kya hua?')}>
        <ul className="how-facts">
          {overview.thisTime.map((fact) => (
            <li key={fact}>{t(fact)}</li>
          ))}
        </ul>
      </Part>
    </div>
  )
}

function Rules({ rules }: { rules: Rule[] }) {
  const { t } = useLanguage()
  return (
    <ol className="rules">
      {rules.map((rule, i) => (
        <li key={i}>
          <Say text={rule.text} />
          {rule.thisTime && <span className={rule.thisTime.startsWith('Not') ? 'this-time not-now' : 'this-time'}>{t(rule.thisTime)}</span>}
          {rule.inside.length > 0 && <Rules rules={rule.inside} />}
        </li>
      ))}
    </ol>
  )
}
