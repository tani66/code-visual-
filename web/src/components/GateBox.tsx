import type { Node, NodeProps } from '@xyflow/react'
import { Fragment, use } from 'react'
import { facesYou, follow, GATE, lookFrom, toSvg, Turn, upright, type Look, type Point } from '../depth.ts'
import { Cuboid } from './Solid.tsx'

export type GateNode = Node<{ width: number; address: string; busy: boolean; middle: Point }, 'gate'>

const POST = 7

/** The API as a gate between the page and the backend. Its sign is the address that the page calls. */
export function GateBox({ data, positionAbsoluteX: x, positionAbsoluteY: y }: NodeProps<GateNode>) {
  const { width, address, busy, middle } = data
  const look = lookFrom({ x, y }, middle, use(Turn))
  // The address is on both sides of the sign.
  const isFront = facesYou(upright(look, POST, [0, width], [GATE.top, GATE.bottom]))
  const side = (view: Look) => upright(view, isFront ? POST : 0, isFront ? [0, width] : [width, 0], [GATE.top, GATE.bottom])
  const sign = side(lookFrom({ x, y }, middle, isFront ? 0 : Math.PI))
  const seen = side(look)
  return (
    <div className={busy ? 'gate gate-busy' : 'gate'} style={{ width, height: POST }}>
      <svg className="shapes" aria-hidden="true">
        <polygon className="shadow" points={toSvg([look(-4, 0, 0), look(width + 4, 0, 0), look(width + 4, 16, 0), look(-4, 16, 0)])} />
        <Cuboid look={look} at={[4, 0, 0]} size={[POST, POST, GATE.bottom]} />
        <Cuboid look={look} at={[width - 4 - POST, 0, 0]} size={[POST, POST, GATE.bottom]} />
        <Cuboid look={look} at={[0, 0, GATE.bottom]} size={[width, POST, GATE.top - GATE.bottom]} className="board" />
      </svg>
      <p className="gate-sign" title={address} style={{ left: sign[0].x, top: sign[0].y, width: sign[1].x - sign[0].x, height: sign[3].y - sign[0].y, ...(look.turn !== 0 && { transform: follow(sign, seen), transformOrigin: `${-sign[0].x}px ${-sign[0].y}px`, visibility: facesYou(seen) ? undefined : 'hidden' }) }}>
        <strong>API</strong>
        {/* A long address may only break at a slash. */}
        <span>
          {address.split(/(?=\/)/).map((part, i) => (
            <Fragment key={i}>
              <wbr />
              {part}
            </Fragment>
          ))}
        </span>
      </p>
    </div>
  )
}
