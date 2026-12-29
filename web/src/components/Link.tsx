import type { Edge, EdgeProps } from '@xyflow/react'
import { use } from 'react'
import { lookFrom, toSvg, Turn, type Point } from '../depth.ts'

export type LinkEdge = Edge<{ from: Point; to: Point; middle: Point; /** Which way the work goes on this road in this step */ way: 'there' | 'back' | null }, 'link'>

const HALF = 7
const PARTS = 24

/** A road on the ground between two blocks. In the step that uses it, it is blue and arrows show which way. */
export function Link({ data }: EdgeProps<LinkEdge>) {
  const turn = use(Turn)
  if (!data) return null
  const { from, to, middle, way } = data
  const look = lookFrom({ x: 0, y: 0 }, middle, turn)
  const bend = (to.x - from.x) / 2
  const at = (t: number): Point => ({
    x: from.x + 3 * bend * t * (1 - t) ** 2 + (to.x - bend - from.x) * 3 * t ** 2 * (1 - t) + (to.x - from.x) * t ** 3,
    y: from.y + (to.y - from.y) * (3 * t ** 2 - 2 * t ** 3),
  })
  /** A point next to the road: this far along it, and this far to its side */
  const beside = (t: number, aside: number, along = 0) => {
    const [a, b] = [at(Math.max(0, t - 0.01)), at(Math.min(1, t + 0.01))]
    const length = Math.hypot(b.x - a.x, b.y - a.y)
    const [dx, dy] = [(b.x - a.x) / length, (b.y - a.y) / length]
    const p = at(t)
    return look(p.x + dx * along - dy * aside, p.y + dy * along + dx * aside, 0)
  }
  const steps = Array.from({ length: PARTS + 1 }, (_, i) => i / PARTS)
  const length = Math.hypot(to.x - from.x, to.y - from.y)
  const count = Math.max(1, Math.round(length / 34))
  const arrows = Array.from({ length: count }, (_, i) => (i + 0.5) / count)
  const sign = way === 'back' ? -1 : 1
  return (
    <g className={way ? 'road road-busy' : 'road'}>
      <polygon points={toSvg([...steps.map((t) => beside(t, HALF)), ...steps.toReversed().map((t) => beside(t, -HALF))])} />
      {way && arrows.map((t) => <polyline key={t} points={toSvg([beside(t, 5, -4 * sign), beside(t, 0, 4 * sign), beside(t, -5, -4 * sign)])} />)}
    </g>
  )
}
