import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { getOverview, prepareCode, type Overview, type RequestView } from '../api.ts'
import { folderName } from '../project.ts'
import { findWork, titleOf } from '../actions.ts'
import { ApiCard } from '../components/ApiCard.tsx'
import { Caption } from '../components/Caption.tsx'
import { LangButton } from '../components/LangButton.tsx'
import { HowCard } from '../components/HowCard.tsx'
import { StepCard } from '../components/StepCard.tsx'
import { StepList } from '../components/StepList.tsx'
import { Street } from '../components/Street.tsx'
import { useLanguage } from '../roman/language.ts'
import type { Live as LiveState } from '../useLive.ts'
import { buildJourney, failuresSoFar, places } from '../journey.ts'

/** How long the slip needs to move to the next box. */
const HOP_MS = 700

/** What the user can open below the picture. Only one at a time, so there is one thing to read. */
type Extra = 'how' | 'api' | 'all' | 'step'

interface Props {
  live: LiveState
  requests: RequestView[]
  folder: string | null
  connected: boolean
  onConnect: () => void
}

export function Live({ live, requests, folder, connected, onConnect }: Props) {
  const { pick } = useLanguage()
  const { request } = live
  if (request) {
    return <Journey key={request.id} request={request} live={live} requests={requests} folder={folder} />
  }
  if (connected) {
    return (
      <div className="empty">
        <h2>{pick('Live is on. Press any button in your app', 'Live chalu hai. Apni app mein koi bhi button dabao')}</h2>
        <p>{pick('What happens behind that button shows up here. Press Next to go through it step by step.', 'Us button ke peeche jo hota hai wo yahan dikhega. Next dabao aur ek ek step dekho.')}</p>
        <LangButton />
      </div>
    )
  }
  return (
    <div className="empty">
      <h2>{folder ? pick(`The backend of ${folderName(folder)} is not running with Code Visual`, `${folderName(folder)} ka backend Code Visual ke saath nahi chal raha`) : pick('No project is connected', 'Koi project connect nahi hai')}</h2>
      <p>
        {folder
          ? pick('Open the Connect screen and press Run next to your backend. After that, everything you do in your app shows up here.', 'Connect screen kholo aur apne backend ke aage Run dabao. Uske baad app mein jo bhi karoge, yahan dikhega.')
          : pick('Open the Connect screen and choose your project folder. After that, everything you do in your app shows up here.', 'Connect screen kholo aur apna project folder chuno. Uske baad app mein jo bhi karoge, yahan dikhega.')}
      </p>
      <button type="button" className="primary" onClick={onConnect}>
        {pick('Open Connect', 'Connect kholo')}
      </button>
      <LangButton />
    </div>
  )
}

function Journey({ request, live, requests, folder }: { request: RequestView; live: LiveState; requests: RequestView[]; folder: string | null }) {
  const { t, title, pick } = useLanguage()
  const { hold } = live
  const action = live.actions.find((a) => a.ids.has(request.id))
  const times = action ? Math.max(...action.times) : 1
  const newest = live.actions[0]
  const isNewest = action === newest || (!action && Date.parse(request.startedAt) >= newest.startedAt)
  const journey = useMemo(() => buildJourney(request), [request])
  const [position, setPosition] = useState(0)
  const [open, setOpen] = useState<Extra | null>('how')
  const text = useRef<HTMLDivElement>(null)
  const details = useRef<HTMLDivElement>(null)
  const work = findWork(requests, request, action?.ids ?? new Set())
  const click = requests.find((r) => r.id === request.startedBy[0])

  // While background work goes on, more steps come in. Then what it uses is asked again.
  const [overview, setOverview] = useState<Overview | null>(null)
  useEffect(() => {
    const stop = new AbortController()
    getOverview(request.id, stop.signal).then(setOverview, () => {})
    return () => stop.abort()
  }, [request.id, request.steps.length, folder])

  const last = journey.moments.length - 1
  const now = Math.min(position, last)
  const moment = journey.moments[now]
  const atEnd = now === last

  const go = useCallback(
    (to: number) => {
      hold()
      setPosition(to)
    },
    [hold],
  )

  // Someone who opens the details wants to read, so a new action does not take over.
  const toggle = (extra: Extra) => {
    hold()
    setOpen(open === extra ? null : extra)
    // What was opened is below the screen, so move up until it can be seen together with the sentence. In a wide window it is next to the picture.
    const isBelow = details.current!.getBoundingClientRect().top > text.current!.getBoundingClientRect().top
    if (open !== extra && isBelow) text.current?.scrollIntoView({ block: 'start', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' })
  }

  const failures = failuresSoFar(journey, now)
  const next = journey.moments[Math.min(now + 1, last)].view.step.id
  useEffect(() => prepareCode(request.id, next, folder), [request.id, next, folder])

  const failed = moment.type !== 'send' && failures.has(moment.view.step.id)
  // What a box is for is only said the first time.
  const firstVisit = journey.moments.findIndex((m) => m.box === moment.box) === now

  const extras: [Extra, string][] = [
    ['how', pick('How it works', 'Kaise kaam karta hai')],
    // Background work gets no message from a page.
    ...(request.worker ? [] : [['api', pick('How the API call happens', 'API call kaise hoti hai')] as [Extra, string]]),
    ['all', pick(`All ${last + 1} steps`, `Saare ${last + 1} steps`)],
    ['step', pick('Code of this step', 'Is step ka code')],
  ]

  const controls = (
    <div className="controls">
      {/* First, so that Back and Next stay where they are when it appears. */}
      {atEnd && (
        <button type="button" onClick={() => go(0)}>
          {pick('Start again', 'Shuru se dekho')}
        </button>
      )}
      <button type="button" onClick={() => go(now - 1)} disabled={now === 0}>
        Back
      </button>
      <button type="button" className="primary" onClick={() => go(now + 1)} disabled={atEnd}>
        Next
      </button>
    </div>
  )

  return (
    <div className="live">
      <div className="now">
        <div>
          <h2>{title(titleOf(request))}</h2>
          <p className="quiet">
            {new Date(request.startedAt).toLocaleTimeString()}
            {times > 1 && pick(`, ${times} times in a row`, `, lagataar ${times} baar`)}
          </p>
          {request.worker ? (
            <p>
              {pick(
                <>No one clicked for this. Your app did it <strong>by itself</strong>, in {last + 1} small steps.{!click && ' We are not sure which click started it.'}</>,
                <>Iske liye kisi ne click nahi kiya. Aapki app ne ye <strong>khud</strong> kiya, {last + 1} chhote steps mein.{!click && ' Pakka nahi ki kis click se shuru hua.'}</>,
              )}
            </p>
          ) : (
            <p>
              {pick(
                <>This is <strong>one action</strong> in your app. Behind it, {last + 1} small steps ran by themselves, one after another. The numbers in the picture show the order.</>,
                <>Ye aapki app ka <strong>ek kaam</strong> hai. Iske peeche {last + 1} chhote steps apne aap chale, ek ke baad ek. Picture ke numbers batate hain ki kaun pehle chala.</>,
              )}
            </p>
          )}
        </div>
        <div className="now-side">
          {isNewest ? (
            <strong className="live-on">{pick('Live is on', 'Live chalu hai')}</strong>
          ) : (
            <button type="button" onClick={live.goLive}>
              {pick('Show the newest', 'Sabse naya dikhao')}
            </button>
          )}
          <LangButton />
        </div>
      </div>

      {work && (
        <div className="more-work">
          <p>
            {work.startedBy.some((id) => id === request.id || action?.ids.has(id)) 
              ? pick('This is not all. After this click your app kept working in the background: ', 'Itna hi nahi. Is click ke baad aapki app background mein kaam karti rahi: ')
              : pick('Your app also worked in the background: ', 'Aapki app ne background mein bhi kaam kiya: ')}
            <strong>{work.workerArea ?? work.worker}</strong>.
          </p>
          <button type="button" onClick={() => live.show(work.id)}>
            {pick('See this work', 'Ye kaam dekho')}
          </button>
        </div>
      )}
      {click && (
        <div className="more-work">
          <p>
            {pick(<>It was started by <strong>{titleOf(click)}</strong>.</>, <>Ye is click se shuru hua: <strong>{title(titleOf(click))}</strong>.</>)}
          </p>
          <button type="button" onClick={() => live.show(click.id)}>
            {pick('See that click', 'Wo click dekho')}
          </button>
        </div>
      )}

      <div className="desk">
        <div className="stage">
          <Street request={request} journey={journey} now={now} hopMs={HOP_MS} onPick={go} />
          <div ref={text}>
            <Caption label={`Step ${now + 1} / ${last + 1}: ${places[moment.box].title}`} moment={moment} role={firstVisit ? places[moment.box].role : null} failed={failed} tools={moment.type === 'work' ? (overview?.tools.filter((t) => t.steps.includes(moment.view.step.id)) ?? []) : []} controls={controls} />
          </div>
        </div>
        <p className="hidden-label" role="status">
          Step {now + 1} / {last + 1}: {t(moment.say)} {moment.fact && t(moment.fact)}
        </p>

        <div ref={details} className="details">
          <div className="extras">
            {extras.map(([extra, text]) => (
              <button key={extra} type="button" aria-expanded={open === extra} onClick={() => toggle(extra)}>
                {text}
              </button>
            ))}
          </div>
          {/* A new key makes a new card, so the previous step's code never shows, not even for a moment. */}
          {open === 'step' && <StepCard key={`${moment.key} ${folder}`} request={request} journey={journey} now={now} failed={failed} folder={folder} onPick={go} />}
          {open === 'how' && <HowCard overview={overview} />}
          {open === 'api' && <ApiCard key={folder} request={request} journey={journey} now={now} failures={failures} folder={folder} onPick={go} />}
          {open === 'all' && <StepList journey={journey} now={now} failures={failures} onPick={go} />}
        </div>
      </div>
    </div>
  )
}
