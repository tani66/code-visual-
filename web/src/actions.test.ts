import assert from 'node:assert/strict'
import { test } from 'node:test'
import { findActions, titleOf } from './actions.ts'
import type { RequestView } from './api.ts'

let count = 0
const message = (seconds: number, method: string, path: string, steps = 1, job: string | null = null) =>
  ({ id: `${count++}`, method, path, startedAt: new Date(1e12 + seconds * 1000).toISOString(), durationMs: 5, steps: Array.from({ length: steps }, () => ({ step: { kind: 'controller' }, job })) }) as unknown as RequestView

const mains = (requests: RequestView[]) => findActions(requests).map((a) => `${a.main.method} ${a.main.path}`)

test('messages of one click are one action, and the change is the main one', () => {
  const actions = findActions([message(10, 'GET', '/list', 9), message(9.2, 'PUT', '/order', 3), message(9, 'DELETE', '/edit-locks/1', 20), message(1, 'GET', '/home')])
  assert.deepEqual(actions.map((a) => [a.main.path, a.requests.length]), [['/order', 3], ['/home', 1]])
})

test('when the oldest message is gone, the next automatic one does not look like a click', () => {
  const polls = Array.from({ length: 10 }, (_, i) => message(i * 5, 'GET', '/orders'))
  const automatic = new Set<string>()
  assert.equal(findActions(polls, automatic).length, 1)
  assert.equal(findActions(polls.slice(1), automatic).length, 0)
})

test('a page that asks by itself every few seconds is one action, and real clicks stay', () => {
  const polls = Array.from({ length: 40 }, (_, i) => message(i * 5.5 + (i % 3) * 0.3, 'GET', '/orders'))
  assert.deepEqual(mains([...polls, message(100, 'POST', '/orders')]), ['POST /orders', 'GET /orders'])
})

test('a slow timer is found by its equal pauses', () => {
  const polls = Array.from({ length: 6 }, (_, i) => message(i * 30, 'POST', '/check'))
  assert.equal(findActions(polls).length, 2)
})

test('pressing Save again and again is never hidden', () => {
  assert.equal(findActions([message(0, 'POST', '/orders'), message(3, 'POST', '/orders'), message(11, 'POST', '/orders'), message(14, 'POST', '/orders')]).length, 4)
})

test('saving many lines one by one is one long action', () => {
  const lines = Array.from({ length: 100 }, (_, i) => message(Math.floor(i / 4) * 3 + (i % 4) * 0.1, 'PATCH', `/bom/22c7082a-371b-487c-9d31-55a499718180/lines/${i}`))
  const [action, ...others] = findActions([...lines, message(-20, 'GET', '/home')])
  assert.deepEqual([action.ids.size, action.requests.length, action.times[0], others.length], [100, 1, 100, 1])
  assert.equal(action.main, lines[0])
})

test('opening a screen again later shows it again', () => {
  assert.equal(findActions([message(0, 'GET', '/orders'), message(40, 'GET', '/orders'), message(300, 'GET', '/orders')]).length, 3)
})

test('the title is the job, or the address if there is none', () => {
  assert.equal(titleOf(message(0, 'POST', '/orders', 1, 'save the orders')), 'Save the orders')
  assert.equal(titleOf(message(0, 'GET', '/wrong')), 'GET /wrong')
})
