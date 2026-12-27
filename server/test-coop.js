'use strict';

const assert = require('assert');
const http = require('http');
const crypto = require('crypto');
const { createServer } = require('./node/index.js');

class TestWsClient {
  constructor(url) {
    this.url = new URL(url);
    this.socket = null;
    this.buffer = Buffer.alloc(0);
    this.queue = [];
    this.waiters = [];
  }

  connect() {
    return new Promise((resolve, reject) => {
      const key = crypto.randomBytes(16).toString('base64');
      const req = http.request({
        hostname: this.url.hostname.replace(/^\[|\]$/g, ''),
        port: this.url.port,
        path: this.url.pathname || '/ws',
        headers: {
          Connection: 'Upgrade',
          Upgrade: 'websocket',
          'Sec-WebSocket-Key': key,
          'Sec-WebSocket-Version': '13',
        },
      });
      req.on('upgrade', (res, socket) => {
        this.socket = socket;
        socket.on('data', (chunk) => this._onData(chunk));
        socket.on('error', () => {});
        resolve();
      });
      req.on('error', reject);
      req.end();
    });
  }

  _onData(chunk) {
    this.buffer = Buffer.concat([this.buffer, chunk]);
    while (this.buffer.length >= 2) {
      const opcode = this.buffer[0] & 0x0f;
      let len = this.buffer[1] & 0x7f;
      let offset = 2;
      if (len === 126) {
        if (this.buffer.length < 4) return;
        len = this.buffer.readUInt16BE(2);
        offset = 4;
      } else if (len === 127) {
        if (this.buffer.length < 10) return;
        len = Number(this.buffer.readBigUInt64BE(2));
        offset = 10;
      }
      if (this.buffer.length < offset + len) return;
      const payload = this.buffer.subarray(offset, offset + len);
      this.buffer = this.buffer.subarray(offset + len);
      if (opcode === 0x01) {
        const msg = JSON.parse(payload.toString('utf8'));
        const idx = this.waiters.findIndex((w) => w.pred(msg));
        if (idx >= 0) {
          const w = this.waiters.splice(idx, 1)[0];
          clearTimeout(w.timer);
          w.resolve(msg);
        } else {
          this.queue.push(msg);
        }
      }
    }
  }

  send(obj) {
    const payload = Buffer.from(JSON.stringify(obj), 'utf8');
    const mask = crypto.randomBytes(4);
    let header;
    if (payload.length < 126) {
      header = Buffer.allocUnsafe(2);
      header[0] = 0x81;
      header[1] = 0x80 | payload.length;
    } else if (payload.length < 65536) {
      header = Buffer.allocUnsafe(4);
      header[0] = 0x81;
      header[1] = 0x80 | 126;
      header.writeUInt16BE(payload.length, 2);
    } else {
      header = Buffer.allocUnsafe(10);
      header[0] = 0x81;
      header[1] = 0x80 | 127;
      header.writeBigUInt64BE(BigInt(payload.length), 2);
    }
    const masked = Buffer.allocUnsafe(payload.length);
    for (let i = 0; i < payload.length; i++) masked[i] = payload[i] ^ mask[i & 3];
    this.socket.write(Buffer.concat([header, mask, masked]));
  }

  waitFor(pred, label = 'msg', timeoutMs = 3000) {
    const qIdx = this.queue.findIndex(pred);
    if (qIdx >= 0) return Promise.resolve(this.queue.splice(qIdx, 1)[0]);
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        const i = this.waiters.findIndex((w) => w.resolve === resolve);
        if (i >= 0) this.waiters.splice(i, 1);
        reject(new Error(`Timeout waiting for ${label}`));
      }, timeoutMs);
      this.waiters.push({ pred, resolve, timer });
    });
  }

  close() {
    if (this.socket) {
      this.socket.end();
      this.socket.destroy();
    }
  }
}

function getJson(url) {
  return new Promise((resolve, reject) => {
    http.get(url, (res) => {
      let body = '';
      res.on('data', (c) => (body += c));
      res.on('end', () => resolve(JSON.parse(body)));
    }).on('error', reject);
  });
}

async function main() {
  const server = createServer();
  await new Promise((r) => server.listen(0, '127.0.0.1', r));
  const port = server.address().port;
  const wsUrl = `ws://127.0.0.1:${port}/ws`;
  const healthUrl = `http://127.0.0.1:${port}/health`;

  const host = new TestWsClient(wsUrl);
  const guest = new TestWsClient(wsUrl);
  const guestReconnect = new TestWsClient(wsUrl);

  try {
    // 1. Health endpoint
    const h0 = await getJson(healthUrl);
    assert.strictEqual(h0.ok, true);
    assert.strictEqual(h0.rooms, 0);
    console.log('✓ GET /health ok');

    await host.connect();
    await guest.connect();

    // 2. Ping/Pong RTT
    host.send({ type: 'ping', t: 12345 });
    const pong = await host.waitFor((m) => m.type === 'pong', 'pong');
    assert.strictEqual(pong.t, 12345);
    assert.ok(pong.serverNow > 0);
    console.log('✓ ping/pong ok');

    // 3. Create room
    host.send({ type: 'create_room', nickname: '老张铁匠', playerId: 'p_host' });
    const created = await host.waitFor((m) => m.type === 'room_joined', 'host room_joined');
    assert.strictEqual(created.isHost, true);
    assert.strictEqual(created.roomCode.length, 6);
    const roomCode = created.roomCode;
    console.log(`✓ create_room ok (${roomCode})`);

    // 4. Join room
    guest.send({ type: 'join_room', roomCode, nickname: '小李学徒', playerId: 'p_guest' });
    const joined = await guest.waitFor((m) => m.type === 'room_joined', 'guest room_joined');
    assert.strictEqual(joined.isHost, false);
    assert.strictEqual(joined.players.length, 2);
    const reqSnap = await host.waitFor((m) => m.type === 'request_snapshot', 'request_snapshot');
    assert.strictEqual(reqSnap.forPlayerId, 'p_guest');
    console.log('✓ join_room & request_snapshot ok');

    // 5. Pose relay
    guest.send({ type: 'pose', x: 1.25, y: 0, z: -0.5, yaw: 90, pitch: 5, holding: true, swordLevel: 7, swordForm: 'iron_blade', swinging: true });
    const pose = await host.waitFor((m) => m.type === 'pose', 'pose');
    assert.strictEqual(pose.playerId, 'p_guest');
    assert.strictEqual(pose.holding, true);
    assert.strictEqual(pose.swordLevel, 7);
    assert.strictEqual(pose.swinging, true);
    console.log('✓ pose relay ok');

    // 6. Quick emote (preset only)
    guest.send({ type: 'quick_emote', emoteId: 4 });
    const emH = await host.waitFor((m) => m.type === 'quick_emote', 'host emote');
    const emG = await guest.waitFor((m) => m.type === 'quick_emote', 'guest emote');
    assert.strictEqual(emH.emoteId, 4);
    assert.strictEqual(emG.emoteId, 4);
    // Out-of-range emote ignored
    guest.send({ type: 'quick_emote', emoteId: 99 });
    console.log('✓ quick_emote broadcast ok');

    // 7. Co-op action -> host -> snapshot + fx_event
    guest.send({ type: 'coop_action', action: 'strike', intArg: 0, strArg: '', clientRttMs: 180 });
    const act = await host.waitFor((m) => m.type === 'coop_action', 'coop_action');
    assert.strictEqual(act.fromPlayerId, 'p_guest');
    assert.strictEqual(act.action, 'strike');
    assert.strictEqual(act.clientRttMs, 180);

    const snapJson = JSON.stringify({ day: 2, gold: 3200, swordLevel: 8 });
    host.send({ type: 'room_snapshot', snapshot: snapJson });
    const rxSnap = await guest.waitFor((m) => m.type === 'room_snapshot', 'room_snapshot');
    assert.strictEqual(rxSnap.snapshot, snapJson);

    host.send({ type: 'fx_event', kind: 'strike', actorPlayerId: 'p_guest', actorName: '小李学徒', outcome: 'great', syncCombo: 2, message: '双锤合鸣 ×2！' });
    const fx = await guest.waitFor((m) => m.type === 'fx_event', 'fx_event');
    assert.strictEqual(fx.syncCombo, 2);
    assert.strictEqual(fx.outcome, 'great');
    console.log('✓ coop_action / room_snapshot / fx_event ok');

    // 8. Reconnect receives cachedSnapshot
    await guestReconnect.connect();
    guestReconnect.send({ type: 'join_room', roomCode, nickname: '小李学徒', playerId: 'p_guest' });
    const reJoined = await guestReconnect.waitFor((m) => m.type === 'room_joined', 'reconnect room_joined');
    assert.strictEqual(reJoined.cachedSnapshot, snapJson);
    assert.strictEqual(reJoined.players.length, 2);
    console.log('✓ reconnect cachedSnapshot ok');

    // 9. Host disconnect migrates host cleanly
    host.close();
    const migrated = await guestReconnect.waitFor((m) => m.type === 'host_changed', 'host_changed');
    assert.strictEqual(migrated.hostId, 'p_guest');
    console.log('✓ host migration ok');

    // 10. Health reflects live room
    const h1 = await getJson(healthUrl);
    assert.strictEqual(h1.rooms, 1);
    assert.strictEqual(h1.players, 1);
    console.log('✓ health live room count ok');

    // 11. Dual-stack IPv6 (ws://[::1]) test
    const v6Server = createServer({ enableLanBeacon: false });
    let v6Supported = true;
    try {
      await new Promise((res, rej) => {
        v6Server.once('error', rej);
        v6Server.listen({ port: 0, host: '::', ipv6Only: false }, res);
      });
    } catch (e) {
      if (e.code === 'EAFNOSUPPORT' || e.code === 'EADDRNOTAVAIL') {
        v6Supported = false;
        console.log('⊘ IPv6 dual-stack test skipped (OS lacks ::)');
      } else {
        throw e;
      }
    }
    if (v6Supported) {
      const v6Port = v6Server.address().port;
      const v6Client = new TestWsClient(`ws://[::1]:${v6Port}/ws`);
      try {
        await v6Client.connect();
        v6Client.send({ type: 'ping', t: 98765 });
        const v6Pong = await v6Client.waitFor((m) => m.type === 'pong', 'v6 pong');
        assert.strictEqual(v6Pong.t, 98765);
        v6Client.send({ type: 'create_room', nickname: 'IPv6铁匠', playerId: 'p_v6' });
        const v6Room = await v6Client.waitFor((m) => m.type === 'room_joined', 'v6 room_joined');
        assert.strictEqual(v6Room.isHost, true);
        console.log(`✓ IPv6 dual-stack ws://[::1] ok (${v6Room.roomCode})`);
      } finally {
        v6Client.close();
        v6Server.close();
      }
    }

    console.log('\nALL 10 FORGETAX CO-OP SERVER E2E TESTS PASSED!');
  } finally {
    host.close();
    guest.close();
    guestReconnect.close();
    server.close();
  }
}

main().catch((err) => {
  console.error('CO-OP SERVER TEST FAILED:', err);
  process.exit(1);
});
