import assert from 'node:assert/strict'
import { test } from 'node:test'
import type { AppInfo, RequestView, Status } from './api.ts'
import { projectApps, projectRequests } from './project.ts'

const shop: AppInfo = { name: 'Shop', folder: 'C:\\work\\shop', appFolder: 'C:\\work\\shop\\api' }
const bank: AppInfo = { name: 'Bank', folder: 'C:\\work\\bank', appFolder: 'C:\\work\\bank' }
const status = (folder: string | null): Status => ({ apps: [shop, bank], known: [shop, bank], folder, ai: { ready: false, model: '' } })
const requests = [{ id: '1', app: 'Shop' }, { id: '2', app: 'Bank' }] as RequestView[]
const seen = (folder: string | null) => [projectApps(status(folder)).map((a) => a.name), projectRequests(requests, status(folder)).map((r) => r.id)]

test('Only the app of the chosen folder is shown', () => {
  assert.deepEqual(seen('c:/work/shop/'), [['Shop'], ['1']])
  assert.deepEqual(seen('C:\\work'), [['Shop', 'Bank'], ['1', '2']])
})

test('Without a folder nothing is shown, even if apps are running', () => {
  assert.deepEqual(seen(null), [[], []])
})

test('What is on the screen stays while the Connector gives no answer', () => {
  assert.deepEqual(projectRequests(requests, null), requests)
})
