import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { browseFolder, chooseFolder, disconnectFolder, getBackends, runBackend, type BackendList, type Status } from '../api.ts'
import { Hero } from '../components/Hero.tsx'
import { Part } from '../components/Part.tsx'
import { useLanguage } from '../roman/language.ts'

const LAST_FOLDER = 'codevisual.folder'
const NO_ANSWER = 'No answer from the Connector. Is it running?'

interface Props {
  status: Status | null
  connected: boolean
  onChanged: () => Promise<void>
  onOpenLive: () => void
}

export function Connect({ status, connected, onChanged, onOpenLive }: Props) {
  const { t, pick } = useLanguage()
  const [path, setPath] = useState(() => localStorage.getItem(LAST_FOLDER) ?? '')
  const [problem, setProblem] = useState<string | null>(null)
  const [browsing, setBrowsing] = useState(false)

  const choose = async (folder: string) => {
    setPath(folder)
    try {
      const wrong = await chooseFolder(folder)
      setProblem(wrong)
      if (!wrong) localStorage.setItem(LAST_FOLDER, folder)
      await onChanged()
    } catch {
      setProblem(NO_ANSWER)
    }
  }

  const disconnect = async () => {
    try {
      if (status?.folder) await disconnectFolder(status.folder)
      setProblem(null)
      setPath('')
      localStorage.removeItem(LAST_FOLDER)
      await onChanged()
    } catch {
      setProblem(NO_ANSWER)
    }
  }

  const browse = async () => {
    setBrowsing(true)
    try {
      const folder = await browseFolder()
      if (folder) await choose(folder)
    } catch {
      setProblem(NO_ANSWER)
    } finally {
      setBrowsing(false)
    }
  }

  const submit = (event: FormEvent) => {
    event.preventDefault()
    // An empty path means: no folder.
    void (path.trim() ? choose(path) : disconnect())
  }

  return (
    <div className="first">
      <Hero onOpenLive={connected ? onOpenLive : null} />
      <div className="connect">
        <Part level={2} title={pick('Choose your project', 'Apna project chuno')}>
          <p>{pick("Pick the folder that holds your project's code. Code Visual only reads it and never changes anything.", 'Wo folder chuno jisme aapke project ka code hai. Code Visual use sirf padhta hai, kabhi kuch badalta nahi.')}</p>
          <div>
            <button type="button" onClick={() => void browse()} disabled={browsing}>
              {browsing ? pick('Choose in the window that opened', 'Jo window khuli hai usme chuno') : pick('Choose folder', 'Folder chuno')}
            </button>
          </div>
          <form onSubmit={submit}>
            <label htmlFor="folder">{pick('Or paste the full folder path', 'Ya folder ka poora path paste karo')}</label>
            <div className="row">
              <input id="folder" value={path} onChange={(e) => setPath(e.target.value)} placeholder="C:\Users\name\my-project" spellCheck={false} aria-describedby={problem ? 'folder-problem' : undefined} />
              <button disabled={!path.trim() && !status?.folder}>{pick('Use this path', 'Ye path use karo')}</button>
            </div>
          </form>
          {problem && <p id="folder-problem" role="alert" className="reason">{t(problem)}</p>}
          <div className="chosen">
            <p role="status">
              {status?.folder
                ? `${pick('Chosen folder', 'Chuna hua folder')}: ${status.folder}`
                : pick('No folder is connected. Live and History stay empty until you choose one.', 'Koi folder connect nahi hai. Jab tak folder nahi chunoge, Live aur History khaali rahenge.')}
            </p>
            {status?.folder && <button type="button" className="link" onClick={() => void disconnect()}>{pick('Disconnect folder', 'Folder disconnect karo')}</button>}
          </div>
        </Part>

        <Part level={2} title={pick('Run your backend', 'Apna backend chalao')}>
          {status?.folder ? <RunBackends key={status.folder} /> : <p>{pick('Choose a project first. Its backends will be listed here.', 'Pehle project chuno. Uske backends yahan dikhenge.')}</p>}
        </Part>

        <Part level={2} title="AI">
          {status?.ai.ready ? (
            <p className="good">{pick(`${status.ai.model} is running on this computer. Your code never leaves it.`, `${status.ai.model} isi computer par chal raha hai. Aapka code bahar nahi jaata.`)}</p>
          ) : (
            <p>
              {pick(
                'Ollama was not found, so AI will not explain functions. Everything else works. To turn it on, install Ollama and run this in a terminal:',
                'Ollama nahi mila, isliye AI functions nahi samjhayega. Baaki sab chalta hai. Chalu karne ke liye Ollama install karo aur terminal mein ye chalao:',
              )}{' '}
              <code>ollama pull {status?.ai.model ?? 'qwen2.5-coder:7b'}</code>
            </p>
          )}
        </Part>
      </div>
    </div>
  )
}

function RunBackends() {
  const { t, pick } = useLanguage()
  const [list, setList] = useState<BackendList | null>(null)
  const [started, setStarted] = useState<string | null>(null)
  const [problem, setProblem] = useState<string | null>(null)

  const refresh = useCallback(() => getBackends().then(setList, () => {}), [])

  useEffect(() => {
    void refresh()
    const timer = setInterval(refresh, 3000)
    return () => clearInterval(timer)
  }, [refresh])

  const run = async (path: string) => {
    setStarted(path)
    try {
      const wrong = await runBackend(path)
      setProblem(wrong)
      if (wrong) setStarted(null)
    } catch {
      setProblem(NO_ANSWER)
      setStarted(null)
    }
  }

  if (!list) return <p>{pick('Looking for backends', 'Backends dhoondh raha hai')}</p>
  const others = list.otherLanguages.join(pick(' and ', ' aur '))
  if (list.backends.length === 0) {
    return (
      <p>
        {pick(
          `No .NET or Python backend was found in this folder${others && `, only ${others}`}. For now Code Visual can only animate .NET and Python backends (FastAPI, Flask, Django). The Folder map works for every project.`,
          `Is folder mein .NET ya Python backend nahi mila${others && `, sirf ${others}`}. Abhi Code Visual sirf .NET aur Python (FastAPI, Flask, Django) backend dikha sakta hai. Folder map har project ke liye chalta hai.`,
        )}
      </p>
    )
  }

  return (
    <>
      <ul className="backends">
        {list.backends.map((b) => (
          <li key={b.path} className={`backend-${b.state}`}>
            <div>
              <strong>{b.name}</strong>
              <p className="quiet">{b.path}</p>
              <p role="status">
                {b.state === 'connected' && <span className="good">{pick('Connected. Now press any button in your app.', 'Jud gaya. Ab apni app mein koi bhi button dabao.')}</span>}
                {b.state === 'busy' &&
                  (started === b.path
                    ? pick('Almost ready', 'Bas taiyaar hone wala hai')
                    : pick(
                        `Port ${b.busyPort} is in use. Either this backend is already running without Code Visual, or another app uses the same port. Stop that one first: click its terminal and press Ctrl+C. The Run button then turns on.`,
                        `Port ${b.busyPort} pehle se use ho raha hai. Ya to ye backend bina Code Visual ke chal raha hai, ya koi doosri app isi port par hai. Pehle use band karo: uske terminal par click karo aur Ctrl+C dabao. Phir Run button chalu ho jayega.`,
                      ))}
                {b.state === 'ready' && started === b.path && pick('Starting in a new window. The first time can take a few minutes. Keep that window open.', 'Nayi window mein shuru ho raha hai. Pehli baar kuch minute lag sakte hain. Wo window khuli rakho.')}
              </p>
            </div>
            {b.state !== 'connected' && (
              <button type="button" className="primary" disabled={b.state === 'busy'} onClick={() => void run(b.path)}>
                {b.state === 'ready' && started === b.path ? pick('Run again', 'Phir se Run') : 'Run'}
              </button>
            )}
          </li>
        ))}
      </ul>
      {problem && <p className="reason">{t(problem)}</p>}
      <p className="quiet">{pick('Start your frontend the usual way.', 'Frontend waise hi chalao jaise roz chalate ho.')}</p>
    </>
  )
}
