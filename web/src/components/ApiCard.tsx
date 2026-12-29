import { useEffect, useRef, useState } from 'react'
import { getCode, readyCode, type CodeView, type RequestView } from '../api.ts'
import { calledIn, duration, type Journey, type Moment } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'
import { CodeBlock, NotSure, OpenInEditor } from './CodeBlock.tsx'
import { Easy } from './Easy.tsx'
import { Data } from './StepCard.tsx'

/** What the first word of a message means. */
const methods: Record<string, [string, string]> = {
  GET: ['"Show me some data." It changes nothing.', '"Mujhe data dikhao." Isse kuch badalta nahi.'],
  POST: ['"Here is something new" or "do this work".', '"Ye lo kuch naya" ya "ye kaam karo".'],
  PUT: ['"Change this saved data."', '"Save kiya hua ye data badlo."'],
  PATCH: ['"Change one part of this saved data."', '"Save kiye hue data ka ek hissa badlo."'],
  DELETE: ['"Remove this."', '"Ise hatao."'],
}

interface Props {
  request: RequestView
  journey: Journey
  now: number
  failures: Set<string>
  folder: string | null
  onPick: (moment: number) => void
}

/** Which API, function or database command ran in which step. The numbers are the ones in the picture, and the step you are at is open. */
export function ApiCard({ request, journey, now, failures, folder, onPick }: Props) {
  const { pick } = useLanguage()
  const card = useRef<HTMLDivElement>(null)

  // Keep the open step in view. In a wide window only this box moves. In a narrow one the page moves only if a step in this list was clicked.
  useEffect(() => {
    const box = card.current!
    const rows = box.querySelectorAll<HTMLElement>('.api-way > li')
    const first = rows[Math.max(0, now - 1)]
    const down = (first.getBoundingClientRect().top - box.getBoundingClientRect().top) / (box.currentCSSZoom ?? 1)
    box.scrollTop = now <= 1 ? 0 : box.scrollTop + down - 16
    if (rows[now].contains(document.activeElement)) document.activeElement!.scrollIntoView({ block: 'nearest' })
  }, [now])

  return (
    <div className="card" ref={card}>
      <p className="how-purpose">
        {pick('An API call is a message from your page to the backend, and the answer that comes back.', 'API call matlab: aapka page backend ko ek message bhejta hai, aur jawab wapas aata hai.')}
      </p>
      <ol className="api-way">
        {journey.moments.map((moment, i) => {
          const { name, where } = calledIn(moment, request)
          const failed = moment.type !== 'send' && failures.has(moment.view.step.id)
          return (
            <li key={moment.key} className={failed ? 'api-failed' : i < now ? 'api-done' : undefined}>
              <button type="button" className="api-step" aria-current={i === now ? 'step' : undefined} onClick={() => onPick(i)}>
                <span className="api-number">{i + 1}</span>
                <span className="api-name">{name ?? pick('no number', 'number nahi')}</span>
                <span className="quiet">{moment.type === 'answer' ? pick('Answer', 'Jawab') : where}</span>
              </button>
              {i === now && (
                <div className="api-open">
                  <Open request={request} journey={journey} now={now} folder={folder} onPick={onPick} />
                </div>
              )}
            </li>
          )
        })}
      </ol>
    </div>
  )
}

type OpenProps = Omit<Props, 'failures'>

/** What was called in one step, by whom, and where that is in the code. */
function Open(props: OpenProps) {
  const { type, view } = props.journey.moments[props.now]
  if (type === 'send') return <Message {...props} />
  if (type === 'answer') return <Answer {...props} />
  if (type === 'arrive') return <NotFound />
  return view.step.kind === 'controller' ? <Start {...props} /> : <Call {...props} />
}

/** The page calls the API. */
function Message(props: OpenProps) {
  const { pick } = useLanguage()
  const { request, journey, now, folder } = props
  const method = request.method ?? 'GET'
  const sent = request.steps.find((s) => s.step.kind === 'controller')?.step.input ?? null
  return (
    <>
      <p>{pick('You press a button, or a page opens. Then the frontend code calls this API.', 'Aap button dabate ho, ya koi page khulta hai. Tab frontend ka code ye API call karta hai.')}</p>
      {methods[method] && (
        <p>
          <strong>{method}</strong> {pick('means', 'ka matlab')}: {pick(...methods[method])}
        </p>
      )}
      <p>{pick(<><strong>{request.path}</strong> is the address: it says where the message goes.</>, <><strong>{request.path}</strong> address hai: message ko kahan jaana hai.</>)}</p>
      <Data label={pick('It takes this along', 'Saath mein ye le jaata hai')} json={sent} empty={pick('no data, or it was not recorded', 'koi data nahi, ya record nahi hua')} />
      <Code key={journey.moments[now].key} requestId={request.id} moment={journey.moments[now]} folder={folder} />
    </>
  )
}

/** The first function of the backend: the one that the address belongs to. */
function Start(props: OpenProps) {
  const { pick } = useLanguage()
  const { request, journey, now, folder } = props
  const { step, name } = journey.moments[now].view
  const written = request.steps[0].step.route
  const route = written && `/${written.replace(/^\//, '')}`
  return (
    <>
      <p>
        {pick(
          <>The address <strong>{request.path}</strong> belongs to <strong>{step.function}()</strong> in <strong>{name}</strong>, so this function runs.</>,
          <>Address <strong>{request.path}</strong>, <strong>{name}</strong> ke <strong>{step.function}()</strong> ka hai, isliye ye function chalta hai.</>,
        )}
      </p>
      {route?.includes('{') && (
        <p>
          {pick(
            <>In the code it is written as <strong>{route}</strong>. The part in {'{ }'} is different every time.</>,
            <>Code mein ye <strong>{route}</strong> likha hai. {'{ }'} wala hissa har baar alag hota hai.</>,
          )}
        </p>
      )}
      <Code key={step.id} requestId={request.id} moment={journey.moments[now]} folder={folder} />
      <CallsNext {...props} />
    </>
  )
}

/** A function, a database command or the API of another program. */
function Call(props: OpenProps) {
  const { pick } = useLanguage()
  const { request, journey, now, folder, onPick } = props
  const { step, parentId } = journey.moments[now].view
  const caller = journey.moments.findIndex((m) => m.type === 'work' && m.view.step.id === parentId)
  const what =
    step.kind === 'external'
      ? pick('the API of another program', 'ek doosre program ki API')
      : step.kind === 'database'
        ? pick('the database', 'database')
        : pick('this function', 'ye function')
  return (
    <>
      {caller >= 0 && (
        <p>
          <StepLink moment={journey.moments[caller]} index={caller} request={request} onPick={onPick} /> {pick(`called ${what}.`, `ne ${what} call kiya.`)}
        </p>
      )}
      {step.kind === 'database' && step.output && (
        <pre className="code" tabIndex={0} aria-label={pick('Database command', 'Database ka command')}>
          {step.output}
        </pre>
      )}
      {step.kind === 'external' && step.status !== null && <p>{pick(`It answered ${step.status}.`, `Usne ${step.status} jawab diya.`)}</p>}
      <Code key={step.id} requestId={request.id} moment={journey.moments[now]} folder={folder} />
      <CallsNext {...props} />
    </>
  )
}

function Answer({ request }: OpenProps) {
  const { t, pick } = useLanguage()
  const reason = request.steps.find((s) => s.failedHere)?.step.reason
  return (
    <>
      <p>{t(request.answerSay)}</p>
      {request.failed && <p>{pick('This time something went wrong, so the work was not finished.', 'Is baar kuch gadbad hui, isliye kaam poora nahi hua.')}</p>}
      {request.failed && reason && <p className="reason"><Easy text={t(reason)} /></p>}
      <p>
        {pick(
          <>This is the answer to <strong>{request.method} {request.path}</strong> from step 1. It took {duration(request.durationMs)}.</>,
          <>Ye step 1 ke <strong>{request.method} {request.path}</strong> ka jawab hai. {t(duration(request.durationMs))} lage.</>,
        )}
      </p>
      {request.answerData ? (
        <details>
          <summary>{pick('See the data that came back', 'Wapas aaya hua data dekho')}</summary>
          <Data label="" json={request.answerData} empty="" />
        </details>
      ) : (
        <p>{pick('No data was recorded in the answer.', 'Jawab mein koi data record nahi hua.')}</p>
      )}
    </>
  )
}

function NotFound() {
  const { pick } = useLanguage()
  return <p>{pick('We are not sure which function got it.', 'Pakka nahi ki ye kis function ko mila.')}</p>
}

/** The steps that this function started itself. */
function CallsNext({ request, journey, now, onPick }: OpenProps) {
  const { pick } = useLanguage()
  const id = journey.moments[now].view.step.id
  const next = journey.moments.flatMap((m, i) => (m.type === 'work' && m.view.parentId === id ? [i] : []))
  if (next.length === 0) return null
  return (
    <div>
      <p>{pick('It then calls:', 'Phir ye inhe call karta hai:')}</p>
      <ul className="api-next">
        {next.map((i) => (
          <li key={i}>
            <StepLink moment={journey.moments[i]} index={i} request={request} onPick={onPick} />
          </li>
        ))}
      </ul>
    </div>
  )
}

function StepLink({ moment, index, request, onPick }: { moment: Moment; index: number; request: RequestView; onPick: (moment: number) => void }) {
  const { name, where } = calledIn(moment, request)
  return (
    <button type="button" className="link" onClick={() => onPick(index)}>
      Step {index + 1}: {name}{moment.view.step.function && `, ${where}`}
    </button>
  )
}

/** The file, the line and the code itself. The frontend file is only a guess, and then it says so. */
function Code({ requestId, moment, folder }: { requestId: string; moment: Moment; folder: string | null }) {
  const { t, pick } = useLanguage()
  const stepId = moment.view.step.id
  const [code, setCode] = useState<CodeView | null>(() => readyCode(requestId, stepId, folder))
  useEffect(() => {
    let stopped = false
    getCode(requestId, stepId, folder).then((c) => !stopped && setCode(c), () => {})
    return () => {
      stopped = true
    }
  }, [requestId, stepId, folder])

  if (!code) return <p>{pick('Searching', 'Dhoondh raha hai')}</p>
  return (
    <>
      {code.file && (
        <p>
          <span className="file">
            {code.file}, line {code.line}
          </span>{' '}
          {!code.sure && <NotSure />} <OpenInEditor code={code} />
        </p>
      )}
      {code.note && <p className="quiet">{t(code.note)}</p>}
      <CodeBlock lines={code.lines} label={code.file ?? ''} />
    </>
  )
}
