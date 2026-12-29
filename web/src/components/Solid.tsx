import { facesYou, ring, toSvg, type Look } from '../depth.ts'

interface CuboidProps {
  look: Look
  /** Left, back and bottom */
  at: [number, number, number]
  /** Width, depth and height */
  size: [number, number, number]
  className?: string
}

/** A box. Only the sides that you can see are drawn, so they never cover each other. */
export function Cuboid({ look, at: [x, y, up], size: [width, depth, height], className }: CuboidProps) {
  const top = up + height
  const [right, front] = [x + width, y + depth]
  const wall = (className: string, x1: number, y1: number, x2: number, y2: number) => {
    const corners = [look(x1, y1, top), look(x2, y2, top), look(x2, y2, up), look(x1, y1, up)]
    return facesYou(corners) && <polygon className={className} points={toSvg(corners)} />
  }
  return (
    <g className={className}>
      {wall('side', x, y, x, front)}
      {wall('side', right, front, right, y)}
      <polygon className="top" points={toSvg([look(x, y, top), look(right, y, top), look(right, front, top), look(x, front, top)])} />
      {wall('front', x, front, right, front)}
      {wall('front', right, y, x, y)}
    </g>
  )
}

/** A round pillar or a disc. */
export function Drum({ look, x, y, up, radius, height, className }: { look: Look; x: number; y: number; up: number; radius: number; height: number; className?: string }) {
  const top = ring(look, x, y, radius, up + height)
  const bottom = ring(look, x, y, radius, up)
  // The front half of the bottom, and then straight up at both sides.
  const front = bottom.slice(0, 15)
  return (
    <g className={className}>
      <polygon className="front" points={toSvg([top[0], ...front, top[14]])} />
      <polygon className="top" points={toSvg(top)} />
    </g>
  )
}
