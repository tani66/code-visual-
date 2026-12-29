import type { CodeLine, CodeView } from '../api.ts'
import { useLanguage } from '../roman/language.ts'

export function NotSure() {
  const { pick } = useLanguage()
  return <span className="not-sure">{pick('not sure', 'pakka nahi')}</span>
}

/** The real code, with line numbers. */
export function CodeBlock({ lines, label }: { lines: CodeLine[]; label: string }) {
  if (lines.length === 0) return null
  return (
    <pre className="code" tabIndex={0} aria-label={`Code of ${label}`}>
      {lines.map((line) => (
        <div key={line.number}>
          <span className="line-number" aria-hidden="true">
            {line.number}
          </span>
          {line.text || ' '}
        </div>
      ))}
    </pre>
  )
}

export function OpenInEditor({ code }: { code: CodeView }) {
  const { pick } = useLanguage()
  if (!code.fullPath) return null
  const path = code.fullPath.replaceAll('\\', '/').split('/').map(encodeURIComponent).join('/').replace('%3A', ':')
  return <a href={`vscode://file/${path}:${code.line ?? 1}`}>{pick('Open in VS Code', 'VS Code mein kholo')}</a>
}
