import type { ReactNode } from 'react'

/** One part of a screen: its heading on the left and everything about it on the right. */
export function Part({ title, level = 3, children }: { title: ReactNode; level?: 2 | 3; children: ReactNode }) {
  const Heading = level === 2 ? 'h2' : 'h3'
  return (
    <section className="part">
      <Heading>{title}</Heading>
      <div className="part-body">{children}</div>
    </section>
  )
}
