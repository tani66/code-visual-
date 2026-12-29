import { useEffect, useState } from 'react'
import { getCode, getMeaning, readyCode, type CodeView, type Meaning, type RequestView, type StepView } from '../api.ts'
import { duration, type Journey } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'
import { NotSure, OpenInEditor } from './CodeBlock.tsx'
import { job } from '../roman/words.ts'
import { Easy } from './Easy.tsx'
import { HowItWorks } from './HowItWorks.tsx'
import { Part } from './Part.tsx'
import { Say } from './Say.tsx'

interface Props {
  request: RequestView
  journey: Journey
  now: number
  failed: boolean
  folder: string | null
  onPick: (moment: number) => void
}

/** All the details of one step: what happened, why, in which file, what the function does, and with what data. */
export function StepCard({ request, journey, now, failed, folder, onPick }: Props) {
  const { t, pick } = useLanguage()
  const moment = journey.moments[now]
  const { view, type } = moment
  const { step } = view
  const [code, setCode] = useState<CodeView | null>(() => readyCode(request.id, step.id, folder))
  const [meaning, setMeaning] = useState<Meaning | null>(null)

  useEffect(() => {
    const stop = new AbortController()
    if (!readyCode(request.id, step.id, folder)) getCode(request.id, step.id, folder).then((c) => !stop.signal.aborted && setCode(c), () => {})
    if (step.class) getMeaning(request.id, step.id, stop.signal).then(setMeaning, () => {})
    return () => stop.abort()
  }, [request.id, step.id, step.class, folder])

  return (
    <article className="card">
      <h2>
        <Easy text={t(moment.what)} />
      </h2>

      {failed && type !== 'arrive' && <Reason request={request} view={view} />}

      <Part title={pick('Why it happened', 'Ye kyu hua')}>
        <p>
          <Easy text={t(moment.why)} />
        </p>
      </Part>

      <Part title={pick('In which file', 'Kis file mein hai')}>{code ? <Where code={code} /> : <p>{pick('Searching', 'Dhoondh raha hai')}</p>}</Part>

      {step.class && (
        <Part title={pick('What this function does', 'Ye function kya karta hai')}>
          {view.job && (
            <p>
              {pick(
                <>The job of <strong>{step.function}</strong>, going by its name: {view.job}.</>,
                <><strong>{step.function}</strong> ka kaam, uske naam ke hisaab se: {job(view.job, 'to') ?? view.job}.</>,
              )}
            </p>
          )}
          {code?.summary && <p>{pick('The developer wrote about it', 'Developer ne iske baare mein likha hai')}: "<Say text={code.summary} developer mark />"</p>}
          {meaning?.text && (
            <p>
              <Say text={meaning.text} /> <span className="quiet">{pick('Written by AI and may be wrong.', 'AI ne likha hai, galat ho sakta hai.')}</span>
            </p>
          )}
          {code && code.functions.length > 0 && <HowItWorks functions={code.functions} journey={journey} now={now} onPick={onPick} />}
        </Part>
      )}

      <Part title={pick('What the data was', 'Data kya tha')}>
        <StepData request={request} view={view} isAnswer={type === 'answer'} />
      </Part>

      {view.logs.length > 0 && type !== 'send' && (
        <Part title={<Easy text="Logs" />}>
          <ul className="logs">
            {view.logs.map((log, i) => (
              <li key={i} className={`log-${log.level}`}>
                {log.text}
              </li>
            ))}
          </ul>
        </Part>
      )}

      {type === 'work' && <p className="quiet">{pick(`This step took ${duration(step.durationMs)}.`, `Is step mein ${t(duration(step.durationMs))} laga.`)}</p>}
    </article>
  )
}

function Reason({ request, view }: { request: RequestView; view: StepView }) {
  const { t, pick } = useLanguage()
  // The API step only knows "500". The real reason is on the step where the problem started.
  const origin = view.step.kind === 'api' ? request.steps.find((s) => s.failedHere) : view
  if (!origin?.step.reason) return null
  return (
    <p className="reason">
      <strong>{view.failedHere
        ? pick('The problem started here. ', 'Gadbad yahin se shuru hui. ')
        : origin === view
          ? pick('The problem came from inside. ', 'Gadbad andar se aayi. ')
          : pick(`The problem started in ${origin.step.title}. `, `Gadbad ${origin.step.title} se shuru hui. `)}</strong>
      <Easy text={t(origin.step.reason)} />
    </p>
  )
}

function Where({ code }: { code: CodeView }) {
  const { t } = useLanguage()
  return (
    <>
      {code.file && (
        <p>
          <span className="file">
            {code.file}, line {code.line}
          </span>{' '}
          {!code.sure && <NotSure />}
        </p>
      )}
      {code.note && <p>{t(code.note)}</p>}
      <OpenInEditor code={code} />
    </>
  )
}

function StepData({ request, view, isAnswer }: { request: RequestView; view: StepView; isAnswer: boolean }) {
  const { step } = view
  const { pick } = useLanguage()
  const nothing = pick('nothing', 'kuch nahi')

  if (step.kind === 'worker') return <p>{pick('A worker gets no message and sends no answer. It takes its work from a waiting line.', 'Worker ko koi message nahi aata aur wo jawab bhi nahi bhejta. Wo line mein laga kaam uthata hai.')}</p>
  if (isAnswer) return <Data label={pick('Came back', 'Wapas aaya')} json={request.answerData} empty={pick('no data was recorded', 'koi data record nahi hua')} />
  if (step.kind === 'api') {
    const sent = request.steps.find((s) => s.step.kind === 'controller')?.step.input ?? null
    return <Data label={pick('The browser sent', 'Browser ne bheja')} json={sent} empty={pick('no data, or it was not recorded', 'koi data nahi, ya record nahi hua')} />
  }
  if (step.class === null) {
    return (
      <>
        <p>
          {step.status ? pick(`It answered ${step.status}. `, `Usne ${step.status} jawab diya. `) : ''}
          {pick('The data that came back is not recorded.', 'Jo data wapas aaya wo record nahi hota.')}
        </p>
        <Sql text={step.output} />
      </>
    )
  }
  return (
    <>
      <Data label={pick('Went in', 'Andar gaya')} json={step.input} empty={nothing} />
      {step.failed ? null : <Data label={pick('Came out', 'Bahar aaya')} json={step.output} empty={nothing} />}
    </>
  )
}

function Sql({ text }: { text: string | null }) {
  const { pick } = useLanguage()
  if (!text) return null
  return (
    <details>
      <summary>{pick('See the database command (SQL)', 'Database ka command (SQL) dekho')}</summary>
      <div className="data">
        <pre>{text}</pre>
      </div>
    </details>
  )
}

export function Data({ label, json, empty }: { label: string; json: string | null; empty: string }) {
  if (json === null) {
    return (
      <p>
        {label}: {empty}
      </p>
    )
  }
  return (
    <div className="data">
      {label}
      <pre tabIndex={0}>{pretty(json)}</pre>
    </div>
  )
}

function pretty(json: string) {
  try {
    return JSON.stringify(JSON.parse(json), null, 2)
  } catch {
    return json
  }
}
