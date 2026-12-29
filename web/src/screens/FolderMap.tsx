import { useEffect, useState, useSyncExternalStore } from 'react'
import { getFile, getMap, type CodeView, type MapItem } from '../api.ts'
import { CodeBlock, NotSure, OpenInEditor } from '../components/CodeBlock.tsx'
import { Say } from '../components/Say.tsx'
import { useLanguage } from '../roman/language.ts'
import { onNotes, translatorState } from '../roman/notes.ts'

export function FolderMap({ folder, onConnect }: { folder: string | null; onConnect: () => void }) {
  const { hindi, t, pick } = useLanguage()
  const translates = useSyncExternalStore(onNotes, translatorState).is === 'ready'
  const [map, setMap] = useState<MapItem | null>(null)
  const [file, setFile] = useState<CodeView | null>(null)
  const [problem, setProblem] = useState<string | null>(null)

  useEffect(() => {
    if (!folder) return
    const stop = new AbortController()
    getMap(stop.signal).then(setMap, () => !stop.signal.aborted && setProblem('The folder could not be loaded. Reload the page.'))
    return () => stop.abort()
  }, [folder])

  if (!folder) {
    return (
      <div className="empty">
        <h2>{pick('Choose a project folder first', 'Pehle project folder chuno')}</h2>
        <p>{pick('Then you will see here what every folder and file is for, in one line.', 'Phir yahan ek line mein dikhega ki har folder aur file kis kaam ki hai.')}</p>
        <button type="button" className="primary" onClick={onConnect}>
          {pick('Choose folder', 'Folder chuno')}
        </button>
      </div>
    )
  }

  const open = (path: string) => {
    setProblem(null)
    getFile(path).then(setFile, () => {
      setFile(null)
      setProblem('This file could not be opened. It may be too big.')
    })
  }

  return (
    <div className="folder-map">
      <div className="tree">
        <h2>Folder map</h2>
        <p className="quiet">{pick('What every folder and file is for, in one line.', 'Har folder aur file kis kaam ki hai, ek line mein.')}</p>
        {hindi && translates && map && <p className="quiet">Kuch lines developer ke comments hain, jo browser ne khud translate kiye hain. Unme thodi galti ho sakti hai. Mouse upar rakho to asli English dikhegi.</p>}
        {map ? <Item item={map} startOpen onOpen={open} current={file?.file ?? null} /> : <p>{problem ? t(problem) : pick('Reading the folder', 'Folder padh raha hai')}</p>}
      </div>
      <div className="file-view" aria-live="polite">
        {file ? (
          <>
            <h2>{file.file}</h2>
            <p>
              <OpenInEditor code={file} /> {file.note && t(file.note)}
            </p>
            <CodeBlock lines={file.lines} label={file.file ?? ""} />
          </>
        ) : (
          <p className="quiet">{map && problem ? t(problem) : pick('Click a file to see its code here.', 'Kisi file par click karo, uska code yahan dikhega.')}</p>
        )}
      </div>
    </div>
  )
}

interface ItemProps {
  item: MapItem
  startOpen?: boolean
  current: string | null
  onOpen: (path: string) => void
}

function Item({ item, startOpen = false, current, onOpen }: ItemProps) {
  const text = (
    <>
      <span className="item-name">{item.name}</span>
      <span className="item-meaning">
        {item.sure || item.meaning.includes('not sure') ? <Say text={item.meaning} developer /> : <><Say text={item.meaning} developer /> <NotSure /></>}
      </span>
    </>
  )

  if (item.isFolder) {
    return (
      <details open={startOpen}>
        <summary>{text}</summary>
        <div className="inside">
          {item.children.map((child) => (
            <Item key={child.path} item={child} current={current} onOpen={onOpen} />
          ))}
        </div>
      </details>
    )
  }
  if (item.secret) return <div className="item">{text}</div>
  return (
    <button type="button" className="item" aria-current={current === item.path} onClick={() => onOpen(item.path)}>
      {text}
    </button>
  )
}
