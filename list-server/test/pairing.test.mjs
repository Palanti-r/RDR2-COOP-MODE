import test from 'node:test';
import assert from 'node:assert/strict';
import worker, { Pairing } from '../src/index.js';

const endpoint = 'https://example.org/v1/p2p/' + 'a'.repeat(64);

test('private rooms require a socket, a host and an available seat', async () => {
  assert.equal((await worker.fetch(new Request(endpoint), {})).status, 426);
  const sockets = {host: [], guest: []};
  const room = new Pairing({getWebSockets: role => sockets[role]});
  const join = async role => (await room.fetch(new Request(endpoint + '?role=' + role))).status;
  assert.equal(await join('other'), 400);
  assert.equal(await join('guest'), 404);
  sockets.host.push({});
  assert.equal(await join('host'), 409);
  sockets.guest.push({}, {}, {});
  assert.equal(await join('guest'), 409);
});

test('forward only to opposite role and enforce message limits', () => {
  const received = [];
  const room = new Pairing({getWebSockets: role => [{send: msg => received.push([role,msg])}]});
  let meta = {role:'guest', remaining:1};
  const socket = {deserializeAttachment:()=>meta, serializeAttachment:data=>meta=data,
    close: code=>received.push(code)};
  room.webSocketMessage(socket, 'abc-_');
  room.webSocketMessage(socket, 'extra');
  meta = {role:'host', remaining:2};
  room.webSocketMessage(socket, 'reply');
  room.webSocketMessage(socket, 'x'.repeat(32769));
  assert.deepEqual(received, [['host','abc-_'],1008,['guest','reply'],1008]);
});
