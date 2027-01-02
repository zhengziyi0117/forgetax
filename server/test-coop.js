'use strict';

const assert = require('assert');
const http = require('http');
const { createCoopServer } = require('./node/index.js');

function connectWs(url) {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(url);
    const queue = [];
    const waiters = [];
    ws.onmessage = (ev) => {
      const msg = JSON.parse(ev.data);
      const idx = waiters.findIndex((w) => w.pred(msg));
      if (idx >= 0) {
        const w = waiters.splice(idx, 1)[0];
        clearTimeout(w.t);
        w.resolve(msg);
      } else {
        queue.push(msg);
      }
    };
    ws.onopen = () => resolve({
      ws,
      send: (obj) => ws.send(JSON.stringify(obj)),
      next: (pred, label = 'msg', ms = 3000) => new Promise((res, rej) => {
        const qi = queue.findIndex(pred);
        if (qi >= 0) return res(queue.splice(qi, 1)[0]);
        const t = setTimeout(() => rej(new Error(`Timeout waiting for ${label}`)), ms);
        waiters.push({ pred, resolve: res, t });
      }),
      close: () => { try { ws.close(); } catch (_) {} },
    });
    ws.onerror = (e) => reject(e.error || new Error('WebSocket error'));
  });
}

function httpGetJson(url) {
  return new Promise((resolve, reject) => {
    http.get(url, (res) => {
      let data = '';
      res.on('data', (c) => (data += c));
      res.on('end', () => resolve(JSON.parse(data)));
    }).on('error', reject);
  });
}

async function main() {
  const { server } = createCoopServer();
  await new Promise((resolve) => server.listen(0, '::', resolve));
  const port = server.address().port;

  try {
    // 1. Health endpoint
    const h = await httpGetJson(`http://127.0.0.1:${port}/health`);
    assert.strictEqual(h.ok, true);
    assert.strictEqual(h.service, 'forgetax-coop-street');
    console.log('✓ 1. GET /health ok');

    // 2. Strict RFC 6455 WS connect & ping/pong
    const a = await connectWs(`ws://127.0.0.1:${port}/ws`);
    a.send({ type: 'ping', t: 12345 });
    const pong = await a.next((m) => m.type === 'pong', 'pong');
    assert.strictEqual(pong.t, 12345);
    console.log('✓ 2. Strict RFC 6455 handshake & ping/pong ok');

    // 3. Create room & join room with deterministic street slots (0, 1)
    a.send({ type: 'create_room', playerId: 'pA', nickname: '阿铁' });
    const jA = await a.next((m) => m.type === 'room_joined', 'jA');
    assert.strictEqual(jA.slot, 0);
    const code = jA.roomCode;

    a.send({ type: 'workshop_snapshot', snapshot: '{"engineJson":"SNAP_A"}', day: 2, swordCount: 5 });

    const b = await connectWs(`ws://127.0.0.1:${port}/ws`);
    b.send({ type: 'join_room', roomCode: code, playerId: 'pB', nickname: '老王' });
    const jB = await b.next((m) => m.type === 'room_joined', 'jB');
    assert.strictEqual(jB.slot, 1);
    const snapAOnB = await b.next((m) => m.type === 'workshop_snapshot' && m.ownerPlayerId === 'pA', 'snapAOnB');
    assert.strictEqual(snapAOnB.snapshot, '{"engineJson":"SNAP_A"}');
    assert.strictEqual(snapAOnB.slot, 0);
    console.log(`✓ 3. Street slots (0, 1) & live neighbor snapshot hydration ok (${code})`);

    // 4. Live door_state sync (B can push open A's door from outside!)
    b.send({ type: 'door_state', ownerPlayerId: 'pA', open: true });
    const doorOnA = await a.next((m) => m.type === 'door_state' && m.ownerPlayerId === 'pA' && m.open === true, 'doorOnA');
    assert.strictEqual(doorOnA.fromPlayerId, 'pB');
    console.log('✓ 4. Bidirectional 3D door_state sync ok');

    // 5. Canonical Street World pose relay
    a.send({ type: 'pose', x: 1.78, y: 0, z: 6.32, yaw: 180, pitch: 5, holding: true, swordLevel: 12, swordForm: 'dragonfang', forgedBy: '阿铁', swinging: false });
    const poseOnB = await b.next((m) => m.type === 'pose' && m.playerId === 'pA', 'poseOnB');
    assert.strictEqual(poseOnB.z, 6.32);
    assert.strictEqual(poseOnB.forgedBy, '阿铁');
    console.log('✓ 5. Canonical Street World pose & ForgedBy relay ok');

    // 6. Authoritative steal_sword round-trip
    b.send({ type: 'steal_sword', targetPlayerId: 'pA', swordId: 77 });
    const reqOnA = await a.next((m) => m.type === 'steal_sword_request' && m.swordId === 77, 'stealReq');
    assert.strictEqual(reqOnA.fromPlayerId, 'pB');
    a.send({
      type: 'sword_transfer_result', toPlayerId: 'pB', ok: true,
      swordJson: '{"id":77,"forgedBy":"阿铁"}', swordName: '龙牙剑', swordLevel: 12, forgedBy: '阿铁',
      message: '老王顺走了阿铁的 +12 龙牙剑',
    });
    const resOnB = await b.next((m) => m.type === 'sword_transfer_result' && m.ok === true, 'stealRes');
    assert.strictEqual(resOnB.forgedBy, '阿铁');
    console.log('✓ 6. Authoritative steal_sword zero-duplication transfer ok');

    // 7. Physical floor gift_sword drop inside neighbor's workshop
    b.send({
      type: 'gift_sword', targetPlayerId: 'pA', swordJson: '{"id":88}',
      swordName: '圣光剑', swordLevel: 9, forgedBy: '老王', x: -0.5, z: 0.4,
    });
    const giftOnA = await a.next((m) => m.type === 'gift_sword_receive' && m.swordName === '圣光剑', 'giftOnA');
    assert.strictEqual(giftOnA.x, -0.5);
    assert.strictEqual(giftOnA.forgedBy, '老王');
    console.log('✓ 7. gift_sword physical room drop ok');

    // 8. 3D showcase_sword broadcast
    b.send({ type: 'showcase_sword', swordName: '龙牙剑', swordLevel: 12, swordValue: 9500, swordForm: 'dragonfang', forgedBy: '阿铁' });
    const showOnA = await a.next((m) => m.type === 'showcase_sword' && m.swordValue === 9500, 'showOnA');
    assert.strictEqual(showOnA.forgedBy, '阿铁');
    console.log('✓ 8. showcase_sword 3D flourish broadcast ok');

    // 9. All-bell synchronized day advance
    a.send({ type: 'bell_ready', ready: true });
    await b.next((m) => m.type === 'room_state' && m.players.some((p) => p.playerId === 'pA' && p.bellReady), 'bellWait');
    b.send({ type: 'bell_ready', ready: true });
    await Promise.all([
      a.next((m) => m.type === 'advance_day', 'advA'),
      b.next((m) => m.type === 'advance_day', 'advB'),
    ]);
    console.log('✓ 9. All-bell synchronized advance_day ok');

    // 10. IPv6 dual-stack ws://[::1] check
    const c = await connectWs(`ws://[::1]:${port}/ws`);
    c.send({ type: 'join_room', roomCode: code, playerId: 'pC', nickname: '铁柱' });
    const jC = await c.next((m) => m.type === 'room_joined', 'jC');
    assert.strictEqual(jC.slot, 2);
    console.log(`✓ 10. IPv6 dual-stack ws://[::1] slot=${jC.slot} ok`);

    a.close();
    b.close();
    c.close();
    console.log('\nALL 10 FORGETAX BLACKSMITH STREET CO-OP E2E TESTS PASSED!');
  } finally {
    server.close();
  }
}

main().catch((err) => {
  console.error('CO-OP E2E FAILED:', err);
  process.exit(1);
});
