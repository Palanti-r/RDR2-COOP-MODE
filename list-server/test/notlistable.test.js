import test from 'node:test'
import assert from 'node:assert/strict'
import { notListable, isPublicIpv4, RoomList } from '../src/index.js'

test('a shared (CGNAT) address is named as such, with the way out', () => {
  assert.match(notListable('2804:14c::1', '100.72.3.4'), /CGNAT.*#find-a-partner/)
})

test('IPv6 with no IPv4 from the router says so', () => {
  assert.match(notListable('2804:14c::1', undefined), /IPv6 only.*no UPnP/)
})

test('a private IPv4 is named without the full address', () => {
  const m = notListable('10.1.2.3', undefined)
  assert.match(m, /\(10\.x\)/)
  assert.doesNotMatch(m, /10\.1\.2\.3/)
})

test('room password flag survives announcement and listing, with legacy default', async () => {
  const values = new Map()
  let ready
  const list = new RoomList({
    storage: { list: async () => values, put: async (k, v) => values.set(k, v) },
    blockConcurrencyWhile: fn => { ready = fn() }
  })
  await ready
  for (const [flag, expected] of [[undefined, true], [true, true], [false, false]]) {
    const response = await list.fetch(new Request('https://example.com/v1/announce', {
      method: 'POST', headers: { 'CF-Connecting-IP': '8.8.8.8' },
      body: JSON.stringify({ name: 'Room', port: 27460, players: 0, max: 4, version: 13, hasPassword: flag })
    }))
    assert.equal(response.status, 200)
    const result = await list.fetch(new Request('https://example.com/v1/rooms'))
    assert.equal((await result.json()).rooms[0].hasPassword, expected)
  }
})

test('public and non-public IPv4', () => {
  assert.equal(isPublicIpv4('81.2.69.160'), true)
  for (const a of ['100.64.0.1', '10.0.0.1', '192.168.1.1', '172.16.0.1', '127.0.0.1', '169.254.1.1', 'x']) assert.equal(isPublicIpv4(a), false, a)
})
