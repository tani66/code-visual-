import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { RequestView } from './api.ts'
import { buildJourney, calledIn, whoIn } from './journey.ts'

const step = (id: string, parentId: string | null, kind: string, say: string, more = {}) => ({ parentId, say, fact: null, what: '', why: '', failedHere: false, step: { id, kind, title: id, class: null, function: null, ...more } })

test('every box names who really takes part', () => {
  const journey = buildJourney({ id: 'r', answerSay: 'done', steps: [
    step('1', null, 'api', 'asks'),
    step('2', '1', 'controller', 'takes', { class: 'Shop.Api.OrdersController' }),
    step('3', '2', 'service', 'saves', { class: 'Shop.Outer+Repo`1' }),
    step('4', '3', 'database', 'Repo saves a change in "orders" and adds a new row to "audit trail" and "orders".'),
    step('5', '3', 'database', 'Repo uses the database.'),
    step('6', '3', 'external', 'Repo asks', { title: 'POST localhost:5200/fake/stock' }),
    { ...step('7', '2', 'service', 'saves', { class: 'shop/order_service.py' }), name: 'order_service.py' },
  ] } as unknown as RequestView)
  assert.deepEqual(journey.moments.map((m) => whoIn(m)), [['Your page'], ['OrdersController'], ['Repo'], ['orders', 'audit trail'], ['Database'], ['localhost:5200'], ['order_service.py'], ['Your page']])
})

test('every step says which API, function or database command ran', () => {
  const request = { id: 'r', method: 'POST', path: '/api/orders', status: 201, answerSay: 'done', steps: [
    step('1', null, 'api', 'asks'),
    step('2', '1', 'controller', 'takes', { class: 'Shop.Api.OrdersController', function: 'Save' }),
    step('3', '2', 'database', 'Repo saves a change in "orders".', { output: 'UPDATE orders SET status=?' }),
    step('4', '2', 'database', 'Repo uses the database.', { title: 'sqlite', output: null }),
    step('5', '2', 'external', 'Repo asks', { title: 'POST localhost:5200/fake/stock' }),
  ] } as unknown as RequestView
  const called = buildJourney(request).moments.map((m) => calledIn(m, request))
  assert.deepEqual(called.map((c) => c.name), ['POST /api/orders', 'Save()', 'UPDATE orders', 'sqlite', 'POST localhost:5200/fake/stock', '201'])
  assert.deepEqual(called.map((c) => c.where), ['API', 'OrdersController', 'Database', 'Database', 'API', 'Answer'])
})
