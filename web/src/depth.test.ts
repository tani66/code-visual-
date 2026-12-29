import assert from 'node:assert/strict'
import { test } from 'node:test'
import { facesYou, farToNear, follow, lookFrom, upright } from './depth.ts'

const middle = { x: 500, y: 0 }
const row = [
  { id: 'browser', x: 0, y: 0, width: 200 },
  { id: 'controller', x: 400, y: 0, width: 200 },
  { id: 'database', x: 800, y: 0, width: 200 },
]
const front = (turn: number) => upright(lookFrom({ x: 400, y: 0 }, middle, turn), 60, [0, 200], [100, 0])

test('A whole round ends exactly where it started', () => {
  const [start, end] = [front(0), front(2 * Math.PI)]
  start.forEach((p, i) => assert.ok(Math.hypot(p.x - end[i].x, p.y - end[i].y) < 1e-6))
})

test('The front of a block is seen from the front and not from behind', () => {
  assert.equal(facesYou(front(0)), true)
  assert.equal(facesYou(front(Math.PI)), false)
})

test('The block that is nearest to you is drawn last, from both ends of the row', () => {
  const order = (turn: number) => farToNear(row, middle, turn).map((b) => b.id)
  assert.deepEqual(order(Math.PI / 2), ['database', 'controller', 'browser'])
  assert.deepEqual(order(-Math.PI / 2), ['browser', 'controller', 'database'])
})

test('Text on a block that did not turn stays where it is', () => {
  assert.equal(follow(front(0), front(0)).replaceAll('-0.00000', '0.00000'), 'matrix(1.00000,0.00000,0.00000,1.00000,0.00000,0.00000)')
})
