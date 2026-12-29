import assert from 'node:assert/strict'
import { test } from 'node:test'
import { findActions, findWork, titleOf } from './actions.ts'
import type { RequestView } from './api.ts'
import { buildJourney, findLinks, pathBetween, whoIn } from './journey.ts'

const step = (id: string, parentId: string | null, kind: string, more = {}) => ({ parentId, say: '', fact: null, what: '', why: '', failedHere: false, service: null, step: { id, kind, title: id, class: null, ...more } })
const work = { id: 'w', worker: 'PdfWorker', workerArea: 'pdf check', startedBy: ['c'], startedAt: new Date(1e12).toISOString(), durationMs: 2000, answerSay: 'done', steps: [
  step('0', null, 'worker', { class: 'Shop.PdfWorker' }),
  step('1', '0', 'service', { class: 'Shop.Files' }),
  { ...step('2', '1', 'external', { title: 'PUT x.blob.core.windows.net/a' }), service: 'Azure file storage' },
  step('3', '0', 'database'),
] } as unknown as RequestView
const click = (id: string, seconds: number) => ({ id, worker: null, startedBy: [], method: 'POST', path: `/${id}`, startedAt: new Date(1e12 + seconds * 1000).toISOString(), durationMs: 5, steps: [] }) as unknown as RequestView

test('background work starts and ends with its worker and never goes through a page', () => {
  const journey = buildJourney(work)
  assert.deepEqual(journey.boxes, ['worker', 'service', 'external', 'database'])
  assert.deepEqual(journey.moments.map((m) => whoIn(m)[0]), ['PdfWorker', 'Files', 'Azure file storage', 'Database', 'PdfWorker'])
  assert.deepEqual(pathBetween(work, journey, 2, 3), ['external', 'service', 'worker', 'database'])
  assert.equal(findLinks(work, journey).length, 3)
})

test('background work is not a click, but it is offered next to one', () => {
  const [c, later, muchLater] = [click('c', -1), click('later', 60), click('much-later', 900)]
  assert.deepEqual(findActions([later, work, c]).map((a) => a.main.id), ['later', 'c'])
  assert.equal(titleOf(work), 'Background work: pdf check')
  assert.equal(findWork([work, c], c, new Set(['c']))?.id, 'w')
  assert.equal(findWork([work, later], later, new Set())?.id, 'w')
  assert.equal(findWork([work, muchLater], muchLater, new Set()), undefined)
  assert.equal(findWork([work], work, new Set()), undefined)
})
