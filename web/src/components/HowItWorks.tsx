import { useState } from 'react'
import type { ExplainedFunction, ExplainedLine } from '../api.ts'
import type { Journey } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'
import { CodeBlock } from './CodeBlock.tsx'
import { Say } from './Say.tsx'

const FIRST_LINES = 5

interface Props {
  functions: ExplainedFunction[]
  journey: Journey
  now: number
  onPick: (moment: number) => void
}

/** The function part by part in simple words. The text is made from the real code, not by AI. */
export function HowItWorks({ functions, journey, now, onPick }: Props) {
  const { pick } = useLanguage()
  const [main, ...helpers] = functions
  return (
    <div className="how">
      <Parts part={main} journey={journey} now={now} onPick={onPick} />
      {helpers.length > 0 && (
        <>
          <p>{pick('It gets help from these smaller functions in the same file:', 'Isi file ke ye chhote functions iski madad karte hain:')}</p>
          {helpers.map((helper, i) => (
            // When the function only passes the work on, open the helper that does it.
            <details key={`${helper.name} ${helper.line}`} open={i === 0 && main.explained.length < 2}>
              <summary>{helper.name}</summary>
              {helper.summary && <p className="quiet"><Say text={helper.summary} developer mark /></p>}
              <Parts part={helper} journey={journey} now={now} onPick={onPick} />
            </details>
          ))}
        </>
      )}
    </div>
  )
}

function Parts({ part, journey, now, onPick }: Omit<Props, 'functions'> & { part: ExplainedFunction }) {
  const { pick } = useLanguage()
  const [all, setAll] = useState(false)
  const shown = all ? part.explained : part.explained.slice(0, FIRST_LINES)
  const hidden = part.explained.length - shown.length

  return (
    <>
      {part.explained.length === 0 && <p className="quiet">{pick('There is nothing to explain in this function.', 'Is function mein samjhane ko kuch nahi hai.')}</p>}
      <ol className="parts">
        {shown.map((line) => (
          <Part key={`${line.line} ${line.depth} ${line.text}`} line={line} part={part} step={findStep(journey, now, line)} onPick={onPick} />
        ))}
      </ol>
      {hidden > 0 && (
        <button type="button" onClick={() => setAll(true)}>
          {pick(`Show ${hidden} more`, `Baaki ${hidden} dikhao`)}
        </button>
      )}
      <details>
        <summary>{pick(`See the whole code of ${part.name}`, `${part.name} ka poora code dekho`)}</summary>
        <CodeBlock lines={part.lines} label={part.name} />
      </details>
    </>
  )
}

function Part({ line, part, step, onPick }: { line: ExplainedLine; part: ExplainedFunction; step: number | null; onPick: (moment: number) => void }) {
  const { pick } = useLanguage()
  const [open, setOpen] = useState(false)
  const code = part.lines.filter((l) => l.number >= line.line && l.number <= line.endLine)

  return (
    <li style={{ marginLeft: `${line.depth * 0.875}rem` }}>
      <p><Say text={line.text} /></p>
      {line.note && <p className="quiet">{pick('Note from the developer', 'Developer ka note')}: <Say text={line.note} developer mark /></p>}
      <p className="part-links">
        {code.length > 0 && (
          <button type="button" className="link" aria-expanded={open} onClick={() => setOpen(!open)}>
            {open ? pick('Hide the code', 'Code chhupao') : pick(`See the code, line ${line.line}`, `Code dekho, line ${line.line}`)}
          </button>
        )}
        {step !== null && (
          <button type="button" className="link" onClick={() => onPick(step)}>
            {pick(`Go to step ${step + 1}`, `Step ${step + 1} par jao`)}
          </button>
        )}
      </p>
      {open && <CodeBlock lines={code} label={`${part.name}, line ${line.line}`} />}
    </li>
  )
}

/** The step that this line started, if one of the functions it calls was recorded inside this step. */
function findStep(journey: Journey, now: number, line: ExplainedLine): number | null {
  const id = journey.moments[now].view.step.id
  const found = journey.moments.findIndex((m) => m.type === 'work' && m.view.parentId === id && m.view.step.function !== null && line.calls.includes(m.view.step.function))
  return found < 0 ? null : found
}
