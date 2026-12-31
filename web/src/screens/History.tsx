import { titleOf } from '../actions.ts'
import type { RequestView } from '../api.ts'
import { shortIds } from '../journey.ts'
import { useLanguage } from '../roman/language.ts'

export function History({ requests, project, onShow }: { requests: RequestView[]; project: string | null; onShow: (id: string) => void }) {
  const { title, pick } = useLanguage()
  const from = project ?? ''
  if (requests.length === 0 && !project) {
    return (
      <div className="empty">
        <h2>{pick('No project is connected', 'Koi project connect nahi hai')}</h2>
        <p>{pick('Choose your project folder on the Connect screen. What you do in its app will be listed here.', 'Connect screen par apna project folder chuno. Uski app mein jo karoge wo yahan dikhega.')}</p>
      </div>
    )
  }
  if (requests.length === 0) {
    return (
      <div className="empty">
        <h2>{pick(`No requests${from && ` from ${from}`} yet`, `Abhi ${from && `${from} se `}koi request nahi aayi`)}</h2>
        <p>{pick('Press a button in your app and it will be added here.', 'Apni app mein koi button dabao, wo yahan jud jayega.')}</p>
      </div>
    )
  }

  return (
    <div className="history">
      <h2>History</h2>
      <p className="quiet">{pick(`The last requests${from && ` of ${from}`}. They are cleared when you close Code Visual.`, `${from && `${from} ki `}pichhli requests. Code Visual band karne par ye hat jaati hain.`)}</p>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th scope="col">{pick('Time', 'Samay')}</th>
              <th scope="col">{pick('What happened', 'Kya hua')}</th>
              <th scope="col">{pick('Answer', 'Jawab')}</th>
              <th scope="col" className="number">{pick('Took', 'Kitna time')}</th>
              <th scope="col"><span className="hidden-label">{pick('Open', 'Kholo')}</span></th>
            </tr>
          </thead>
          <tbody>
            {requests.map((r) => (
              <tr key={r.id}>
                <td className="quiet">{new Date(r.startedAt).toLocaleTimeString()}</td>
                <td className="history-path">
                  {title(titleOf(r))}
                  <p className="quiet">
                    {r.worker ? `${r.worker}, ${r.startedBy.length > 0 ? pick('started by a click', 'click se shuru hua') : pick('not sure what started it', 'pakka nahi kisne shuru kiya')}` : `${r.method} ${shortIds(r.path ?? '')}`}
                  </p>
                </td>
                <td className={r.failed ? 'answer bad' : 'answer good'}>{r.worker ? '' : `${r.status ?? '?'} `}{r.failed ? pick('failed', 'fail hua') : pick('worked', 'ho gaya')}</td>
                <td className="number">{Math.round(r.durationMs)} ms</td>
                <td className="number">
                  <button type="button" onClick={() => onShow(r.id)} aria-label={`${pick('Open', 'Kholo')}: ${title(titleOf(r))}`}>
                    {pick('Open', 'Kholo')}
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  )
}
