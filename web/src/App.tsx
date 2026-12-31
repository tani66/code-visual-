import { useCallback, useMemo, useState } from 'react'
import { folderName, projectApps, projectRequests } from './project.ts'
import { TranslatorNews } from './components/Say.tsx'
import { ThemeButton } from './components/ThemeButton.tsx'
import { useLanguage } from './roman/language.ts'
import { Connect } from './screens/Connect.tsx'
import { FolderMap } from './screens/FolderMap.tsx'
import { History } from './screens/History.tsx'
import { Live } from './screens/Live.tsx'
import { useConnector } from './useConnector.ts'
import { useLive } from './useLive.ts'

const screens = ['Connect', 'Live', 'Folder map', 'History'] as const
type Screen = (typeof screens)[number]

export function App() {
  const { requests: all, status, refreshStatus } = useConnector()
  const { pick } = useLanguage()
  const [screen, setScreen] = useState<Screen>('Connect')
  const folder = status?.folder ?? null
  const requests = useMemo(() => projectRequests(all, status), [all, status])

  const live = useLive(requests, folder, status !== null)
  const { show } = live

  // The first thing the user does in their app opens the Live screen.
  const startsByItself = live.request !== undefined && live.isNew
  const [hasStarted, setHasStarted] = useState(false)
  if (startsByItself && !hasStarted) {
    setHasStarted(true)
    if (screen === 'Connect') setScreen('Live')
  }

  const watchAgain = useCallback(
    (id: string) => {
      show(id)
      setScreen('Live')
    },
    [show],
  )

  const apps = projectApps(status)
  const connected = apps.length > 0

  return (
    <>
      <header>
        <h1>Code Visual</h1>
        <nav aria-label="Screens">
          {screens.map((name) => (
            <button key={name} type="button" aria-current={screen === name ? 'page' : undefined} onClick={() => setScreen(name)}>
              {name}
            </button>
          ))}
        </nav>
        <div className="header-side">
          <p className={connected ? 'link-status linked' : 'link-status'} role="status">
            {status === null ? pick('Connector is not running', 'Connector chal nahi raha') : connected ? `Connected: ${apps.map((a) => a.name).join(', ')}` : folder ? pick(`${folderName(folder)} is not running`, `${folderName(folder)} chal nahi raha`) : pick('No project connected', 'Koi project nahi juda')}
          </p>
          <ThemeButton />
        </div>
      </header>
      <TranslatorNews />
      <main>
        {screen === 'Connect' && <Connect status={status} connected={connected} onChanged={refreshStatus} onOpenLive={() => setScreen('Live')} />}
        {screen === 'Live' && (
          <Live live={live} requests={requests} folder={folder} connected={connected} onConnect={() => setScreen('Connect')} />
        )}
        {screen === 'Folder map' && <FolderMap key={status?.folder} folder={status?.folder ?? null} onConnect={() => setScreen('Connect')} />}
        {screen === 'History' && <History requests={requests} project={folder && folderName(folder)} onShow={watchAgain} />}
      </main>
    </>
  )
}
