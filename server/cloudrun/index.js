'use strict';

const http = require('http');
const crypto = require('crypto');

const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const ROOM_CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
const MAX_PLAYERS_PER_ROOM = 4;
const MAX_EMOTE_ID = 5;
const MAX_PAYLOAD_BYTES = 512 * 1024;
const WS_KEEPALIVE_MS = 25000;

function genId(len = 12) {
  return crypto.randomBytes(len).toString('hex').slice(0, len);
}

function genRoomCode(existingRooms) {
  for (let attempt = 0; attempt < 100; attempt++) {
    let code = '';
    const bytes = crypto.randomBytes(6);
    for (let i = 0; i < 6; i++) {
      code += ROOM_CODE_ALPHABET[bytes[i] % ROOM_CODE_ALPHABET.length];
    }
    if (!existingRooms.has(code)) return code;
  }
  return genId(6).toUpperCase();
}

function sanitizeNickname(raw) {
  const s = String(raw || '').trim().replace(/[\r\n\t<>]/g, '').slice(0, 16);
  return s || '无名铁匠';
}

function sanitizeRoomCode(raw) {
  return String(raw || '').trim().toUpperCase().replace(/[^A-Z0-9]/g, '').slice(0, 6);
}

function sanitizeEndpoint(raw) {
  const s = String(raw || '').trim().slice(0, 128);
  if (/^wss?:\/\/[a-zA-Z0-9.\[\]:_-]+(\/[a-zA-Z0-9._~/-]*)?$/.test(s)) return s;
  return '';
}

function encodeWsFrame(opcode, payloadBuf) {
  const len = payloadBuf.length;
  let header;
  if (len < 126) {
    header = Buffer.allocUnsafe(2);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = len;
  } else if (len < 65536) {
    header = Buffer.allocUnsafe(4);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = 126;
    header.writeUInt16BE(len, 2);
  } else {
    header = Buffer.allocUnsafe(10);
    header[0] = 0x80 | (opcode & 0x0f);
    header[1] = 127;
    header.writeBigUInt64BE(BigInt(len), 2);
  }
  return Buffer.concat([header, payloadBuf]);
}

function attachWsClient(socket, onMessage, onClose) {
  let buffer = Buffer.alloc(0);
  let fragOpcode = 0;
  let fragParts = [];
  let closed = false;

  const sendRaw = (opcode, buf) => {
    if (closed || socket.destroyed || !socket.writable) return;
    try {
      socket.write(encodeWsFrame(opcode, buf));
    } catch (_) {
      closeNow();
    }
  };

  const sendJson = (obj) => {
    sendRaw(0x01, Buffer.from(JSON.stringify(obj), 'utf8'));
  };

  const sendPingFrame = () => {
    sendRaw(0x09, Buffer.alloc(0));
  };

  const closeNow = () => {
    if (closed) return;
    closed = true;
    try { socket.end(); } catch (_) {}
    try { socket.destroy(); } catch (_) {}
    onClose();
  };

  socket.on('data', (chunk) => {
    buffer = Buffer.concat([buffer, chunk]);
    while (buffer.length >= 2) {
      const b0 = buffer[0];
      const b1 = buffer[1];
      const fin = (b0 & 0x80) !== 0;
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      let payloadLen = b1 & 0x7f;
      let offset = 2;

      if (payloadLen === 126) {
        if (buffer.length < 4) return;
        payloadLen = buffer.readUInt16BE(2);
        offset = 4;
      } else if (payloadLen === 127) {
        if (buffer.length < 10) return;
        const bigLen = buffer.readBigUInt64BE(2);
        if (bigLen > BigInt(MAX_PAYLOAD_BYTES)) {
          sendRaw(0x08, Buffer.alloc(0));
          closeNow();
          return;
        }
        payloadLen = Number(bigLen);
        offset = 10;
      }

      if (payloadLen > MAX_PAYLOAD_BYTES) {
        sendRaw(0x08, Buffer.alloc(0));
        closeNow();
        return;
      }

      const maskLen = masked ? 4 : 0;
      if (buffer.length < offset + maskLen + payloadLen) return;

      let maskKey = null;
      if (masked) {
        maskKey = buffer.subarray(offset, offset + 4);
        offset += 4;
      }

      const payload = Buffer.from(buffer.subarray(offset, offset + payloadLen));
      buffer = buffer.subarray(offset + payloadLen);

      if (masked && maskKey) {
        for (let i = 0; i < payload.length; i++) {
          payload[i] ^= maskKey[i & 3];
        }
      }

      if (opcode === 0x08) {
        sendRaw(0x08, Buffer.alloc(0));
        closeNow();
        return;
      }
      if (opcode === 0x09) {
        sendRaw(0x0a, payload);
        continue;
      }
      if (opcode === 0x0a) {
        continue;
      }

      if (opcode === 0x01 || opcode === 0x02) {
        if (fin) {
          onMessage(payload.toString('utf8'));
        } else {
          fragOpcode = opcode;
          fragParts = [payload];
        }
      } else if (opcode === 0x00 && fragOpcode !== 0) {
        fragParts.push(payload);
        let total = 0;
        for (const p of fragParts) total += p.length;
        if (total > MAX_PAYLOAD_BYTES) {
          sendRaw(0x08, Buffer.alloc(0));
          closeNow();
          return;
        }
        if (fin) {
          const full = Buffer.concat(fragParts);
          fragOpcode = 0;
          fragParts = [];
          onMessage(full.toString('utf8'));
        }
      }
    }
  });

  socket.on('error', () => closeNow());
  socket.on('close', () => closeNow());
  socket.on('end', () => closeNow());

  return {
    sendJson,
    sendPingFrame,
    close: () => {
      sendRaw(0x08, Buffer.alloc(0));
      closeNow();
    },
    isClosed: () => closed,
  };
}

function escapeHtml(s) {
  return String(s || '')
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

function renderLandingHtml({ host, roomsCount, playersCount, uptimeSec, inviteRoom }) {
  const safeHost = escapeHtml(host || 'localhost');
  const safeRoom = sanitizeRoomCode(inviteRoom);
  const wsUrl = `wss://${safeHost}/ws`;
  const ftInvite = safeRoom ? `ft://${safeHost}/${safeRoom}` : '';
  return `<!DOCTYPE html>
<html lang="zh-CN">
<head>
  <meta charset="utf-8" />
  <meta name="viewport" content="width=device-width,initial-scale=1" />
  <title>ForgeTax 铁匠造剑铺 · 云端联机站</title>
  <style>
    :root {
      --bg:#120f0d; --card:#1c1714; --brass:#c4994a; --ember:#e8b861;
      --crimson:#b91c1c; --text:#f5e8d6; --muted:#b3a38f; --ok:#52d68a;
    }
    * { box-sizing:border-box; }
    body {
      margin:0; min-height:100vh; display:flex; align-items:center; justify-content:center;
      background:radial-gradient(circle at 50% 20%, #2a1d14 0%, var(--bg) 68%);
      color:var(--text); font-family:-apple-system,BlinkMacSystemFont,"Segoe UI","PingFang SC","Microsoft YaHei",sans-serif;
      padding:20px;
    }
    .card {
      width:100%; max-width:560px; background:var(--card);
      border:1.5px solid var(--brass); border-top:4px solid var(--crimson);
      border-radius:12px; padding:24px; box-shadow:0 20px 50px rgba(0,0,0,0.6);
    }
    h1 { margin:0 0 6px; font-size:24px; color:var(--ember); letter-spacing:0.5px; }
    .sub { margin:0 0 18px; font-size:14px; color:var(--muted); }
    .stats { display:grid; grid-template-columns:repeat(3,1fr); gap:10px; margin-bottom:18px; }
    .stat { background:#14100e; border:1px solid rgba(196,153,74,0.35); border-radius:8px; padding:10px; text-align:center; }
    .stat b { display:block; font-size:20px; color:var(--ok); }
    .stat span { font-size:12px; color:var(--muted); }
    .box { background:#14100e; border:1px solid rgba(196,153,74,0.45); border-radius:8px; padding:14px; margin-bottom:14px; }
    .label { font-size:12px; color:var(--muted); margin-bottom:6px; }
    .code { font-family:ui-monospace,SFMono-Regular,Menlo,monospace; font-size:14px; color:var(--text); word-break:break-all; }
    .room-big { font-size:32px; font-weight:800; letter-spacing:6px; color:var(--ember); margin:4px 0 8px; }
    .row { display:flex; gap:10px; flex-wrap:wrap; margin-top:10px; }
    button {
      flex:1; min-width:130px; cursor:pointer; border-radius:8px; padding:10px 14px;
      font-size:14px; font-weight:600; border:1px solid var(--brass);
      background:#261e19; color:var(--text); transition:opacity .15s;
    }
    button.primary { background:#b87a28; border-color:var(--ember); color:#fff; }
    button:active { opacity:0.8; }
    #msg { font-size:13px; color:var(--ok); min-height:20px; margin-top:8px; }
    .hint { font-size:12px; color:var(--muted); line-height:1.6; margin-top:12px; }
  </style>
</head>
<body>
  <main class="card">
    <h1>铁匠造剑铺 · 多人共锻联机站</h1>
    <p class="sub">无 IPv6 / 跨 NAT 稳定 443 端口 WSS 穿透 · 兼容局域网与 IPv6 混合联机</p>
    <div class="stats">
      <div class="stat"><b>${roomsCount}</b><span>在线房间</span></div>
      <div class="stat"><b>${playersCount}</b><span>在线铁匠</span></div>
      <div class="stat"><b id="rtt">--</b><span>实时延迟</span></div>
    </div>
    ${safeRoom ? `
    <div class="box">
      <div class="label">好友邀请房间码（复制到游戏内「多人共锻 → 加入好友工坊」）</div>
      <div class="room-big">${safeRoom}</div>
      <div class="code">${ftInvite}</div>
      <div class="row">
        <button class="primary" onclick="copyText('${ftInvite}','已复制口令 ${ftInvite}')">复制一键加入口令</button>
        <button onclick="copyText('${safeRoom}','已复制房间码 ${safeRoom}')">仅复制 6 位房号</button>
      </div>
    </div>` : ''}
    <div class="box">
      <div class="label">联机服 WebSocket 地址（游戏新版已默认内置）</div>
      <div class="code" id="wsUrl">${wsUrl}</div>
      <div class="row">
        <button class="primary" onclick="copyText('${wsUrl}','已复制服务器地址')">复制 WSS 地址</button>
        <button onclick="testPing()">测试 WSS 延迟</button>
      </div>
    </div>
    <div id="msg">服务已运行 ${uptimeSec}s · 就绪</div>
    <div class="hint">
      使用方式：打开《铁匠造剑铺》→ 点击「多人共锻」→ 直接点「云端建房（免 IPv6）」或输入 6 位房间码加入；同一 Wi-Fi 下也可使用本机直连零延迟开服。
    </div>
  </main>
  <script>
    function copyText(t, okMsg) {
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(t).then(() => { document.getElementById('msg').textContent = okMsg; });
      } else {
        prompt('请手动复制：', t);
      }
    }
    function testPing() {
      const el = document.getElementById('rtt');
      const msg = document.getElementById('msg');
      const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
      const ws = new WebSocket(proto + '//' + location.host + '/ws');
      const t0 = performance.now();
      msg.textContent = '正在握手测速...';
      ws.onopen = () => ws.send(JSON.stringify({ type: 'ping', t: Date.now() }));
      ws.onmessage = () => {
        const ms = Math.round(performance.now() - t0);
        el.textContent = ms + 'ms';
        msg.textContent = 'WSS 连通正常，往返延迟 ' + ms + ' ms';
        ws.close();
      };
      ws.onerror = () => { el.textContent = '失败'; msg.textContent = 'WSS 连接失败'; };
    }
    testPing();
  </script>
</body>
</html>`;
}

function createServer() {
  const startedAt = Date.now();
  const rooms = new Map();
  const clients = new Set();

  function buildPlayerList(room) {
    const list = [];
    for (let i = 0; i < room.order.length; i++) {
      const m = room.players.get(room.order[i]);
      if (!m) continue;
      list.push({
        playerId: m.playerId,
        nickname: m.nickname,
        slot: i,
        isHost: m.playerId === room.hostId,
        workshopOwnerId: m.workshopOwnerId || m.playerId,
        bellReady: Boolean(m.bellReady),
        day: m.day || 1,
        swordCount: m.swordCount || 0,
      });
    }
    return list;
  }

  function broadcast(room, msg, excludePlayerId = null) {
    for (const [pid, m] of room.players.entries()) {
      if (excludePlayerId && pid === excludePlayerId) continue;
      m.ws.sendJson(msg);
    }
  }

  function broadcastRoomState(room) {
    broadcast(room, {
      type: 'room_state',
      roomCode: room.code,
      hostId: room.hostId,
      players: buildPlayerList(room),
      directEndpoints: room.directEndpoints || [],
    });
  }

  function checkAndTriggerAllBellAdvance(room) {
    if (!room || room.players.size === 0) return;
    for (const m of room.players.values()) {
      if (!m.bellReady) return;
    }
    for (const m of room.players.values()) {
      m.bellReady = false;
    }
    broadcast(room, {
      type: 'advance_day',
      roomCode: room.code,
      message: '全员已敲钟！所有工坊同步进入下一天！',
    });
    broadcastRoomState(room);
  }

  function removeMember(member) {
    if (!member.roomCode) return;
    const room = rooms.get(member.roomCode);
    const oldPid = member.playerId;
    member.roomCode = null;
    member.bellReady = false;
    member.workshopOwnerId = oldPid;
    if (!room) return;

    const current = room.players.get(oldPid);
    if (current !== member) return;

    room.players.delete(oldPid);
    room.order = room.order.filter((id) => id !== oldPid);

    if (room.players.size === 0) {
      rooms.delete(room.code);
      return;
    }

    // Any visitor inside the leaving player's workshop returns home
    for (const m of room.players.values()) {
      if (m.workshopOwnerId === oldPid) {
        m.workshopOwnerId = m.playerId;
        m.ws.sendJson({
          type: 'force_return_home',
          message: `${member.nickname} 离开了房间，已自动回到你的工坊`,
        });
      }
    }

    if (room.hostId === oldPid) {
      room.hostId = room.order[0];
      room.directEndpoints = [];
      const nextHost = room.players.get(room.hostId);
      broadcast(room, {
        type: 'host_changed',
        roomCode: room.code,
        hostId: room.hostId,
        hostName: nextHost ? nextHost.nickname : '',
      });
    }
    broadcastRoomState(room);
    checkAndTriggerAllBellAdvance(room);
  }

  function countPlayers() {
    let total = 0;
    for (const r of rooms.values()) total += r.players.size;
    return total;
  }

  const server = http.createServer((req, res) => {
    const parsed = new URL(req.url || '/', `http://${req.headers.host || 'localhost'}`);
    const urlPath = parsed.pathname;
    const accept = String(req.headers.accept || '');

    if (urlPath === '/health' || (urlPath === '/' && !accept.includes('text/html'))) {
      res.writeHead(200, {
        'Content-Type': 'application/json; charset=utf-8',
        'Access-Control-Allow-Origin': '*',
        'Cache-Control': 'no-store',
      });
      res.end(JSON.stringify({
        ok: true,
        service: 'forgetax-coop-server',
        mode: 'cloudrun-wss-relay',
        protocol: 'v1',
        rooms: rooms.size,
        players: countPlayers(),
        uptimeSec: Math.floor((Date.now() - startedAt) / 1000),
      }));
      return;
    }

    if (urlPath === '/' || urlPath === '/join') {
      const inviteRoom = parsed.searchParams.get('room') || '';
      const html = renderLandingHtml({
        host: req.headers['x-forwarded-host'] || req.headers.host || 'localhost',
        roomsCount: rooms.size,
        playersCount: countPlayers(),
        uptimeSec: Math.floor((Date.now() - startedAt) / 1000),
        inviteRoom,
      });
      res.writeHead(200, {
        'Content-Type': 'text/html; charset=utf-8',
        'Cache-Control': 'no-store',
      });
      res.end(html);
      return;
    }

    res.writeHead(404, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({ ok: false, error: 'not_found' }));
  });

  server.on('upgrade', (req, socket) => {
    const urlPath = (req.url || '/').split('?')[0];
    if (urlPath !== '/' && urlPath !== '/ws') {
      socket.write('HTTP/1.1 404 Not Found\r\n\r\n');
      socket.destroy();
      return;
    }

    const key = req.headers['sec-websocket-key'];
    if (!key) {
      socket.write('HTTP/1.1 400 Bad Request\r\n\r\n');
      socket.destroy();
      return;
    }

    const accept = crypto.createHash('sha1').update(key + WS_GUID).digest('base64');
    socket.write(
      'HTTP/1.1 101 Switching Protocols\r\n' +
      'Upgrade: websocket\r\n' +
      'Connection: Upgrade\r\n' +
      `Sec-WebSocket-Accept: ${accept}\r\n\r\n`
    );
    socket.setNoDelay(true);

    const pid = genId(12);
    const member = {
      ws: null,
      playerId: pid,
      nickname: '无名铁匠',
      roomCode: null,
      workshopOwnerId: pid,
      bellReady: false,
      day: 1,
      swordCount: 3,
      workshopSnapshot: '',
    };

    const ws = attachWsClient(
      socket,
      (rawText) => handleMessage(member, rawText),
      () => {
        clients.delete(member);
        removeMember(member);
      }
    );
    member.ws = ws;
    clients.add(member);
  });

  const keepaliveTimer = setInterval(() => {
    for (const m of clients) {
      if (m.ws && !m.ws.isClosed()) {
        m.ws.sendPingFrame();
      }
    }
  }, WS_KEEPALIVE_MS);
  if (keepaliveTimer.unref) keepaliveTimer.unref();

  server.on('close', () => clearInterval(keepaliveTimer));

  function handleMessage(member, rawText) {
    let msg;
    try {
      msg = JSON.parse(rawText);
    } catch (_) {
      member.ws.sendJson({ type: 'error', code: 'bad_json', message: 'Invalid JSON payload' });
      return;
    }
    if (!msg || typeof msg.type !== 'string') return;

    switch (msg.type) {
      case 'ping': {
        member.ws.sendJson({
          type: 'pong',
          t: msg.t || 0,
          serverNow: Date.now(),
        });
        break;
      }

      case 'create_room': {
        removeMember(member);
        if (typeof msg.playerId === 'string' && msg.playerId.trim().length > 0) {
          member.playerId = msg.playerId.trim().slice(0, 32);
        }
        member.nickname = sanitizeNickname(msg.nickname);
        member.workshopOwnerId = member.playerId;
        member.bellReady = false;
        const code = genRoomCode(rooms);
        const directEndpoints = Array.isArray(msg.directEndpoints)
          ? msg.directEndpoints.map(sanitizeEndpoint).filter(Boolean).slice(0, 4)
          : [];
        const room = {
          code,
          hostId: member.playerId,
          cachedSnapshot: '',
          directEndpoints,
          players: new Map([[member.playerId, member]]),
          order: [member.playerId],
        };
        rooms.set(code, room);
        member.roomCode = code;
        member.ws.sendJson({
          type: 'room_joined',
          roomCode: code,
          playerId: member.playerId,
          isHost: true,
          hostId: room.hostId,
          players: buildPlayerList(room),
          cachedSnapshot: '',
          directEndpoints: room.directEndpoints,
        });
        break;
      }

      case 'register_direct_endpoints': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room || room.hostId !== member.playerId) return;
        room.directEndpoints = Array.isArray(msg.directEndpoints)
          ? msg.directEndpoints.map(sanitizeEndpoint).filter(Boolean).slice(0, 4)
          : [];
        broadcastRoomState(room);
        break;
      }

      case 'join_room': {
        const code = sanitizeRoomCode(msg.roomCode);
        const room = rooms.get(code);
        if (!room) {
          member.ws.sendJson({ type: 'error', code: 'room_not_found', message: '未找到该房间码，请确认后重试' });
          return;
        }
        if (member.roomCode && member.roomCode !== code) {
          removeMember(member);
        }

        const requestedPid = (typeof msg.playerId === 'string' && msg.playerId.trim().length > 0)
          ? msg.playerId.trim().slice(0, 32)
          : member.playerId;

        const existingSlot = room.players.get(requestedPid);
        if (!existingSlot && room.players.size >= MAX_PLAYERS_PER_ROOM) {
          member.ws.sendJson({ type: 'error', code: 'room_full', message: '房间已满（最多4人）' });
          return;
        }

        member.playerId = requestedPid;
        member.nickname = sanitizeNickname(msg.nickname);
        member.roomCode = code;
        member.workshopOwnerId = member.playerId;
        member.bellReady = existingSlot ? Boolean(existingSlot.bellReady) : false;
        if (existingSlot && existingSlot.workshopSnapshot) {
          member.workshopSnapshot = existingSlot.workshopSnapshot;
        }

        if (existingSlot && existingSlot !== member) {
          existingSlot.roomCode = null;
          existingSlot.ws.close();
        }
        room.players.set(member.playerId, member);
        if (!room.order.includes(member.playerId)) {
          room.order.push(member.playerId);
        }

        const isHost = room.hostId === member.playerId;
        member.ws.sendJson({
          type: 'room_joined',
          roomCode: code,
          playerId: member.playerId,
          isHost,
          hostId: room.hostId,
          players: buildPlayerList(room),
          cachedSnapshot: room.cachedSnapshot || '',
          directEndpoints: room.directEndpoints || [],
        });
        broadcastRoomState(room);

        if (!isHost) {
          const host = room.players.get(room.hostId);
          if (host) {
            host.ws.sendJson({
              type: 'request_snapshot',
              forPlayerId: member.playerId,
              forName: member.nickname,
            });
          }
        }
        break;
      }

      case 'leave_room': {
        removeMember(member);
        member.ws.sendJson({ type: 'left_room' });
        break;
      }

      case 'pose': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        broadcast(room, {
          type: 'pose',
          playerId: member.playerId,
          workshopOwnerId: member.workshopOwnerId || member.playerId,
          x: Number(msg.x) || 0,
          y: Number(msg.y) || 0,
          z: Number(msg.z) || 0,
          yaw: Number(msg.yaw) || 0,
          pitch: Number(msg.pitch) || 0,
          holding: Boolean(msg.holding),
          swordLevel: Math.max(0, Math.min(99, Number(msg.swordLevel) || 0)),
          swordForm: String(msg.swordForm || 'worn_sword').slice(0, 32),
          forgedBy: String(msg.forgedBy || '').slice(0, 24),
          swinging: Boolean(msg.swinging),
        }, member.playerId);
        break;
      }

      case 'workshop_snapshot': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const payload = typeof msg.snapshot === 'string' ? msg.snapshot : '';
        if (!payload || payload.length > MAX_PAYLOAD_BYTES - 1024) return;
        member.workshopSnapshot = payload;
        const newDay = Math.max(1, Math.floor(Number(msg.day) || member.day || 1));
        const newCount = Math.max(0, Math.floor(Number(msg.swordCount) || 0));
        const metaChanged = newDay !== member.day || newCount !== member.swordCount;
        member.day = newDay;
        member.swordCount = newCount;

        for (const [pid, m] of room.players.entries()) {
          if (pid === member.playerId) continue;
          if (m.workshopOwnerId === member.playerId) {
            m.ws.sendJson({
              type: 'workshop_snapshot',
              ownerPlayerId: member.playerId,
              ownerName: member.nickname,
              snapshot: payload,
            });
          }
        }
        if (metaChanged) broadcastRoomState(room);
        break;
      }

      case 'visit_workshop': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const reqTarget = String(msg.targetPlayerId || member.playerId).trim();
        const target = room.players.get(reqTarget) || member;
        const prevOwner = member.workshopOwnerId;
        member.workshopOwnerId = target.playerId;
        broadcastRoomState(room);

        if (target.playerId !== member.playerId) {
          if (target.workshopSnapshot) {
            member.ws.sendJson({
              type: 'workshop_snapshot',
              ownerPlayerId: target.playerId,
              ownerName: target.nickname,
              snapshot: target.workshopSnapshot,
            });
          }
          target.ws.sendJson({
            type: 'request_workshop_snapshot',
            forPlayerId: member.playerId,
            forName: member.nickname,
          });
          if (prevOwner !== target.playerId) {
            broadcast(room, {
              type: 'coop_notice',
              message: `${member.nickname} 推门串门，进入了 ${target.nickname} 的工坊！`,
            });
          }
        } else if (prevOwner && prevOwner !== member.playerId) {
          broadcast(room, {
            type: 'coop_notice',
            message: `${member.nickname} 推门回到了自己的工坊`,
          });
        }
        break;
      }

      case 'bell_ready': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        member.bellReady = Boolean(msg.ready);
        let readyCount = 0;
        for (const m of room.players.values()) {
          if (m.bellReady) readyCount++;
        }
        broadcastRoomState(room);
        if (readyCount < room.players.size) {
          broadcast(room, {
            type: 'coop_notice',
            message: member.bellReady
              ? `${member.nickname} 已敲钟等待进入下一天（${readyCount}/${room.players.size}）`
              : `${member.nickname} 取消了敲钟等待（${readyCount}/${room.players.size}）`,
          });
        }
        checkAndTriggerAllBellAdvance(room);
        break;
      }

      case 'steal_sword': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const target = room.players.get(String(msg.targetPlayerId || ''));
        if (!target || target.playerId === member.playerId) {
          member.ws.sendJson({ type: 'sword_transfer_result', ok: false, message: '目标工坊已离线' });
          return;
        }
        target.ws.sendJson({
          type: 'steal_sword_request',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          swordId: Math.floor(Number(msg.swordId) || -1),
        });
        break;
      }

      case 'sword_transfer_result': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const thief = room.players.get(String(msg.toPlayerId || ''));
        const ok = Boolean(msg.ok);
        const swordJson = typeof msg.swordJson === 'string' ? msg.swordJson.slice(0, 16384) : '';
        const swordName = String(msg.swordName || '剑').slice(0, 32);
        const swordLevel = Math.max(0, Math.min(99, Math.floor(Number(msg.swordLevel) || 0)));
        const forgedBy = String(msg.forgedBy || member.nickname).slice(0, 24);
        const textMsg = String(msg.message || '').slice(0, 120);
        if (thief) {
          thief.ws.sendJson({
            type: 'sword_transfer_result',
            ok,
            fromPlayerId: member.playerId,
            fromName: member.nickname,
            swordJson,
            swordName,
            swordLevel,
            forgedBy,
            message: textMsg,
          });
        }
        if (ok) {
          const notice = textMsg || `${thief ? thief.nickname : '队友'} 顺走了 ${member.nickname} 的 +${swordLevel} ${swordName}！`;
          broadcast(room, { type: 'coop_notice', message: notice });
        }
        break;
      }

      case 'gift_sword': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const target = room.players.get(String(msg.targetPlayerId || ''));
        if (!target || target.playerId === member.playerId) return;
        const swordJson = typeof msg.swordJson === 'string' ? msg.swordJson.slice(0, 16384) : '';
        if (!swordJson) return;
        const swordName = String(msg.swordName || '剑').slice(0, 32);
        const swordLevel = Math.max(0, Math.min(99, Math.floor(Number(msg.swordLevel) || 0)));
        const forgedBy = String(msg.forgedBy || member.nickname).slice(0, 24);
        target.ws.sendJson({
          type: 'gift_sword_receive',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          swordJson,
          swordName,
          swordLevel,
          forgedBy,
          x: Number(msg.x) || 0,
          z: Number(msg.z) || 0,
        });
        broadcast(room, {
          type: 'coop_notice',
          message: `${member.nickname} 把 +${swordLevel} ${swordName} 留在了 ${target.nickname} 工坊地上！`,
        });
        break;
      }

      case 'showcase_sword': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        broadcast(room, {
          type: 'showcase_sword',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          workshopOwnerId: member.workshopOwnerId || member.playerId,
          swordName: String(msg.swordName || '宝剑').slice(0, 32),
          swordLevel: Math.max(0, Math.min(99, Math.floor(Number(msg.swordLevel) || 0))),
          swordValue: Math.max(0, Math.floor(Number(msg.swordValue) || 0)),
          swordForm: String(msg.swordForm || 'worn_sword').slice(0, 32),
          forgedBy: String(msg.forgedBy || member.nickname).slice(0, 24),
        });
        break;
      }

      case 'coop_action': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const host = room.players.get(room.hostId);
        if (!host) return;
        host.ws.sendJson({
          type: 'coop_action',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          action: String(msg.action || '').slice(0, 32),
          intArg: Number(msg.intArg) || 0,
          strArg: String(msg.strArg || '').slice(0, 128),
          clientRttMs: Math.max(0, Math.min(2000, Number(msg.clientRttMs) || 0)),
        });
        break;
      }

      case 'room_snapshot': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room || room.hostId !== member.playerId) return;
        const payload = typeof msg.snapshot === 'string' ? msg.snapshot : '';
        if (!payload || payload.length > MAX_PAYLOAD_BYTES - 1024) return;
        room.cachedSnapshot = payload;
        broadcast(room, {
          type: 'room_snapshot',
          snapshot: payload,
        }, member.playerId);
        break;
      }

      case 'fx_event': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room || room.hostId !== member.playerId) return;
        broadcast(room, {
          type: 'fx_event',
          kind: String(msg.kind || '').slice(0, 32),
          actorPlayerId: String(msg.actorPlayerId || member.playerId).slice(0, 32),
          actorName: sanitizeNickname(msg.actorName || member.nickname),
          outcome: String(msg.outcome || '').slice(0, 24),
          syncCombo: Math.max(0, Number(msg.syncCombo) || 0),
          message: String(msg.message || '').slice(0, 120),
          x: Number(msg.x) || 0,
          y: Number(msg.y) || 0,
          z: Number(msg.z) || 0,
        }, member.playerId);
        break;
      }

      case 'quick_emote': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const emoteId = Math.floor(Number(msg.emoteId));
        if (!Number.isFinite(emoteId) || emoteId < 0 || emoteId > MAX_EMOTE_ID) return;
        broadcast(room, {
          type: 'quick_emote',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          emoteId,
        });
        break;
      }

      default:
        break;
    }
  }

  return server;
}

if (require.main === module) {
  const port = Number(process.env.PORT || 8080);
  const host = process.env.HOST || '0.0.0.0';
  const server = createServer();
  server.listen(port, host, () => {
    console.log(`[forgetax-coop-cloudrun] listening on ${host}:${port}`);
  });
}

module.exports = { createServer };
