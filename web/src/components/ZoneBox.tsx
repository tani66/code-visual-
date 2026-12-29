import type { Node, NodeProps } from '@xyflow/react'
import { use } from 'react'
import { follow, lookFrom, PLATE, Turn, type Corners, type Look, type Point } from '../depth.ts'
import { useLanguage } from '../roman/language.ts'
import { Cuboid } from './Solid.tsx'

export type ZoneNode = Node<{ name: string; width: number; height: number; middle: Point }, 'zone'>

/** A plate under the blocks of one part of the app, such as the backend. Its name is written on the ground in front of them. */
export function ZoneBox({ data, positionAbsoluteX: x, positionAbsoluteY: y }: NodeProps<ZoneNode>) {
  const { t } = useLanguage()
  const { name, width, height, middle } = data
  const look = lookFrom({ x, y }, middle, use(Turn))
  const straight = lookFrom({ x, y }, middle)
  const corner = straight(0, height, 0)
  /** The ground in front of the blocks */
  const ground = (view: Look): Corners => [view(0, height - 60, 0), view(width, height - 60, 0), view(width, height, 0), view(0, height, 0)]
  return (
    <div className={name.startsWith('Backend') ? 'zone zone-backend' : 'zone'} style={{ width, height }}>
      <svg className="shapes" aria-hidden="true">
        <Cuboid look={look} at={[0, 0, -PLATE]} size={[width, height, PLATE]} />
      </svg>
      {/* Seen from the side or from behind the name would be upside down, so it fades away there. */}
      <div className="on-front" style={look.turn === 0 ? undefined : { transform: follow(ground(straight), ground(look)), opacity: Math.min(1, Math.max(0, Math.cos(look.turn) * 3 - 0.6)) }}>
        <span className="zone-name" style={{ left: corner.x + 16, top: corner.y - 27 }}>
          {t(name)}
        </span>
      </div>
    </div>
  )
}
