import { Fragment, type ReactNode } from 'react'
import { facesYou, FIGURE, toSvg, upright, type Look } from '../depth.ts'
import type { BoxId } from '../journey.ts'
import { Cuboid, Drum } from './Solid.tsx'

/** What the laptop shows: the page, or how it ended. */
export type Screen = 'page' | 'good' | 'bad'

interface Props {
  box: BoxId
  /** Looks from the top of the block, so 0 is where the figure stands. */
  look: Look
  screen: Screen
}

/** Shows without words what a block is: a laptop, a front desk, a worker, a pile of data, or a cloud. */
export function Figure({ box, look, screen }: Props) {
  switch (box) {
    case 'browser':
      return <Laptop look={look} screen={screen} />
    case 'controller':
      return (
        <Parts
          look={look}
          parts={[
            { x: 52, y: 16, part: <Person look={look} x={52} y={16} /> },
            { x: 54, y: 40, part: <Desk look={look} /> },
          ]}
        />
      )
    case 'service':
      return (
        <Parts
          look={look}
          parts={[
            { x: 84, y: 17, part: <Gear look={look} x={84} y={14} up={30} /> },
            { x: 42, y: 34, part: <Person look={look} x={42} y={34} /> },
          ]}
        />
      )
    case 'worker':
      return (
        <Parts
          look={look}
          parts={[
            { x: 86, y: 26, part: <Crates look={look} /> },
            { x: 42, y: 34, part: <Person look={look} x={42} y={34} /> },
          ]}
        />
      )
    case 'database':
      return [0, 1, 2].map((i) => <Drum key={i} look={look} x={54} y={31} up={i * 18} radius={31} height={14} className={i === 2 ? 'light' : undefined} />)
    case 'external':
      return <Cloud look={look} />
  }
}

/** Draws the part that is farther away first, from every side. Each part comes with the place where it stands. */
function Parts({ look, parts }: { look: Look; parts: { x: number; y: number; part: ReactNode }[] }) {
  return parts.toSorted((a, b) => look.near(a.x, a.y) - look.near(b.x, b.y)).map(({ x, y, part }) => <Fragment key={`${x} ${y}`}>{part}</Fragment>)
}

function Desk({ look }: { look: Look }) {
  return (
    <>
      <Cuboid look={look} at={[16, 30, 0]} size={[76, 20, 25]} />
      <Cuboid look={look} at={[12, 27, 25]} size={[84, 26, 4]} className="light" />
      {/* The bell on the desk */}
      <Drum look={look} x={80} y={40} up={29} radius={5} height={4} className="accent" />
    </>
  )
}

function Crates({ look }: { look: Look }) {
  return (
    <>
      <Cuboid look={look} at={[70, 12, 0]} size={[32, 28, 22]} />
      <Cuboid look={look} at={[74, 14, 22]} size={[24, 22, 17]} className="light" />
    </>
  )
}

function Laptop({ look, screen }: { look: Look; screen: Screen }) {
  return (
    <Parts
      look={look}
      parts={[
        { x: 56, y: 12, part: <Lid look={look} screen={screen} /> },
        { x: 56, y: 34, part: <Keyboard look={look} /> },
      ]}
    />
  )
}

function Keyboard({ look }: { look: Look }) {
  return (
    <>
      <Cuboid look={look} at={[12, 14, 0]} size={[88, 40, 4]} className="light" />
      <polygon className="ink faint" points={toSvg([look(20, 19, 4), look(92, 19, 4), look(94, 35, 4), look(18, 35, 4)])} />
    </>
  )
}

function Lid({ look, screen }: { look: Look; screen: Screen }) {
  const panel = (x: [number, number], up: [number, number]) => toSvg(upright(look, 14, x, up))
  const isOpen = facesYou(upright(look, 14, [16, 96], [FIGURE - 8, 8]))
  if (!isOpen) return <Cuboid look={look} at={[12, 11, 4]} size={[88, 3, FIGURE - 8]} />
  return (
    <>
      <Cuboid look={look} at={[12, 11, 4]} size={[88, 3, FIGURE - 8]} />
      <polygon className="glass" points={panel([16, 96], [FIGURE - 8, 8])} />
      {screen === 'page' ? (
        <>
          <polygon className="ink" points={panel([22, 60], [50, 45])} />
          <polygon className="ink faint" points={panel([22, 88], [39, 36])} />
          <polygon className="ink faint" points={panel([22, 78], [32, 29])} />
          <polygon className="button" points={panel([22, 52], [23, 13])} />
        </>
      ) : (
        <Mark look={look} good={screen === 'good'} />
      )}
    </>
  )
}

/** A tick or a cross on the screen */
function Mark({ look, good }: { look: Look; good: boolean }) {
  const line = (...points: [number, number][]) => toSvg(points.map(([x, up]) => look(x, 14, up)))
  return good ? (
    <polyline className="mark good-mark" points={line([42, 33], [52, 22], [71, 46])} />
  ) : (
    <>
      <polyline className="mark bad-mark" points={line([44, 45], [68, 21])} />
      <polyline className="mark bad-mark" points={line([68, 45], [44, 21])} />
    </>
  )
}

function Person({ look, x, y }: { look: Look; x: number; y: number }) {
  const [foot, neck, head] = [look(x, y, 0), look(x, y, 34), look(x, y, 46)]
  return (
    <g className="person-figure">
      <path className="body" d={`M${foot.x - 15},${foot.y} V${neck.y + 13} Q${foot.x - 15},${neck.y} ${foot.x},${neck.y} T${foot.x + 15},${neck.y + 13} V${foot.y} Q${foot.x},${foot.y + 5} ${foot.x - 15},${foot.y} Z`} />
      <circle className="head" cx={head.x} cy={head.y} r={10} />
    </g>
  )
}

const TEETH = 8

function Gear({ look, x, y, up }: { look: Look; x: number; y: number; up: number }) {
  const outline = (depth: number) =>
    Array.from({ length: TEETH * 4 }, (_, i) => {
      const angle = ((i - 0.5) / (TEETH * 4)) * 2 * Math.PI
      const radius = i % 4 < 2 ? 24 : 18
      return look(x + radius * Math.cos(angle), y + depth, up + radius * Math.sin(angle))
    })
  const [back, front] = [outline(0), outline(7)]
  // Around the edge there is a small wall for every line of the outline.
  const edge = back.map((p, i) => {
    const next = (i + 1) % back.length
    const wall = [p, back[next], front[next], front[i]]
    return `M${toSvg(facesYou(wall) ? wall : wall.toReversed())}Z`
  })
  // The outline goes around the other way, because up is a smaller number on the screen.
  const seen = facesYou(front) ? back : front
  const hole = Array.from({ length: 20 }, (_, i) => {
    const angle = (i / 20) * 2 * Math.PI
    return look(x + 7 * Math.cos(angle), y + (seen === front ? 7 : 0), up + 7 * Math.sin(angle))
  })
  return (
    <>
      <path className="side" d={edge.join('')} />
      <polygon className="front" points={toSvg(seen)} />
      <polygon className="hole" points={toSvg(hole)} />
    </>
  )
}

function Cloud({ look }: { look: Look }) {
  // It has no front, so its layers always lie behind each other as you see it.
  const shape = (nearer: number) => {
    const p = look(54 - nearer * Math.sin(look.turn), 31 + nearer * Math.cos(look.turn), 20)
    return `M${p.x - 28},${p.y} a14,14 0 0 1 -2,-27 a19,19 0 0 1 35,-9 a15,15 0 0 1 24,14 a11,11 0 0 1 -3,22 Z`
  }
  return (
    <>
      <Drum look={look} x={54} y={31} up={0} radius={22} height={1} className="shade" />
      <path className="side" d={shape(-9)} />
      <path className="side" d={shape(-5)} />
      <path className="top" d={shape(1)} />
    </>
  )
}
