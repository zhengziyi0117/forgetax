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

function attachWsHandlers(socket, onMessage, onClose) {
  let buf = Buffer.alloc(0);
  let closed = false;
  let fragOpcode = 0;
  let fragChunks = [];
  let fragTotal = 0;

  const closeNow = () => {
    if (closed) return;
    closed = true;
    clearInterval(keepalive);
    try { socket.destroy(); } catch (_) {}
    onClose();
  };

  const sendFrame = (opcode, payloadBuf) => {
    if (closed || socket.destroyed || !socket.writable) return false;
    try {
      socket.write(encodeWsFrame(opcode, payloadBuf));
      return true;
    } catch (_) {
      closeNow();
      return false;
    }
  };

  const keepalive = setInterval(() => {
    if (closed || socket.destroyed) { clearInterval(keepalive); return; }
    sendFrame(0x9, Buffer.alloc(0));
  }, WS_KEEPALIVE_MS);
  if (keepalive.unref) keepalive.unref();

  socket.on('data', (chunk) => {
    if (closed) return;
    buf = Buffer.concat([buf, chunk]);
    if (buf.length > MAX_PAYLOAD_BYTES * 2) { closeNow(); return; }

    while (buf.length >= 2) {
      const b0 = buf[0];
      const b1 = buf[1];
      const fin = (b0 & 0x80) !== 0;
      const opcode = b0 & 0x0f;
      const masked = (b1 & 0x80) !== 0;
      let payloadLen = b1 & 0x7f;
      let offset = 2;

      if (payloadLen === 126) {
        if (buf.length < 4) return;
        payloadLen = buf.readUInt16BE(2);
        offset = 4;
      } else if (payloadLen === 127) {
        if (buf.length < 10) return;
        const bigLen = buf.readBigUInt64BE(2);
        if (bigLen > BigInt(MAX_PAYLOAD_BYTES)) { closeNow(); return; }
        payloadLen = Number(bigLen);
        offset = 10;
      }

      if (payloadLen > MAX_PAYLOAD_BYTES) { closeNow(); return; }
      const maskSize = masked ? 4 : 0;
      const totalFrame = offset + maskSize + payloadLen;
      if (buf.length < totalFrame) return;

      const payload = Buffer.allocUnsafe(payloadLen);
      if (masked) {
        const mask = buf.subarray(offset, offset + 4);
        const dataStart = offset + 4;
        for (let i = 0; i < payloadLen; i++) {
          payload[i] = buf[dataStart + i] ^ mask[i & 3];
        }
      } else {
        buf.copy(payload, 0, offset, offset + payloadLen);
      }
      buf = buf.subarray(totalFrame);

      if (opcode === 0x8) {
        sendFrame(0x8, Buffer.alloc(0));
        closeNow();
        return;
      }
      if (opcode === 0x9) {
        sendFrame(0xa, payload);
        continue;
      }
      if (opcode === 0xa) continue;

      if (opcode === 0x1 || opcode === 0x2) {
        if (fin) {
          if (opcode === 0x1) onMessage(payload.toString('utf8'));
        } else {
          fragOpcode = opcode;
          fragChunks = [payload];
          fragTotal = payload.length;
        }
      } else if (opcode === 0x0 && fragOpcode !== 0) {
        fragTotal += payload.length;
        if (fragTotal > MAX_PAYLOAD_BYTES) { closeNow(); return; }
        fragChunks.push(payload);
        if (fin) {
          const full = Buffer.concat(fragChunks);
          const op = fragOpcode;
          fragOpcode = 0;
          fragChunks = [];
          fragTotal = 0;
          if (op === 0x1) onMessage(full.toString('utf8'));
        }
      }
    }
  });

  socket.on('close', closeNow);
  socket.on('end', closeNow);
  socket.on('error', closeNow);

  return {
    sendJson(obj) {
      return sendFrame(0x1, Buffer.from(JSON.stringify(obj), 'utf8'));
    },
    close() {
      sendFrame(0x8, Buffer.alloc(0));
      closeNow();
    },
    isOpen() {
      return !closed && !socket.destroyed;
    },
  };
}

function renderStatusHtml(req, rooms) {
  const host = req.headers['x-forwarded-host'] || req.headers.host || 'forgetax-coop.cloud.run';
  const proto = req.headers['x-forwarded-proto'] || 'https';
  const wsProto = proto === 'https' ? 'wss' : 'ws';
  const wsUrl = `${wsProto}://${host}/ws`;
  let totalPlayers = 0;
  for (const r of rooms.values()) totalPlayers += r.players.size;

  return `<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8" />
<meta name="viewport" content="width=device-width,initial-scale=1" />
<title>ForgeTax 铁匠街联机站点</title>
<style>
  body { margin:0; font-family: system-ui, -apple-system, sans-serif; background:#120f0d; color:#f5e8d6; display:flex; align-items:center; justify-content:center; min-height:100vh; padding:24px; box-sizing:border-box; }
  .card { max-width:560px; width:100%; background:#1b1613; border:1.5px solid #c49a4a; border-top:4px solid #b91c1c; border-radius:12px; padding:28px; box-shadow:0 18px 48px rgba(0,0,0,0.55); }
  h1 { margin:0 0 8px; font-size:24px; color:#e8b860; }
  p { margin:0 0 14px; color:#b3a38f; line-height:1.6; font-size:14px; }
  .pill { display:inline-block; background:#1e8449; color:#fff; font-weight:700; font-size:12px; padding:4px 10px; border-radius:999px; margin-bottom:14px; }
  .box { background:#110e0d; border:1px solid #4a3014; border-radius:8px; padding:12px 14px; font-family: ui-monospace, monospace; font-size:13px; color:#f5e8d6; word-break:break-all; margin-bottom:16px; }
  .stats { display:flex; gap:16px; font-size:13px; color:#e8b860; }
</style>
</head>
<body>
  <div class="card">
    <div class="pill">ONLINE · 铁匠街无缝联机</div>
    <h1>ForgeTax 铁匠街联机中继站</h1>
    <p>每人独立 3D 工坊，推开北墙木门直接走上铁匠街串门、顺剑、亮剑炫耀、全员敲钟同步进下一天。</p>
    <div class="box">${wsUrl}</div>
    <div class="stats">
      <span>活跃街道：${rooms.size}</span>
      <span>在线铁匠：${totalPlayers}</span>
    </div>
  </div>
</body>
</html>`;
}

function createCoopServer() {
  const rooms = new Map();

  function allocateSlot(room) {
    const used = new Set();
    for (const m of room.players.values()) used.add(m.slot);
    for (let s = 0; s < MAX_PLAYERS_PER_ROOM; s++) {
      if (!used.has(s)) return s;
    }
    return -1;
  }

  function buildPlayerList(room) {
    return Array.from(room.players.values())
      .sort((a, b) => a.slot - b.slot)
      .map((m) => ({
        playerId: m.playerId,
        nickname: m.nickname,
        slot: m.slot,
        isHost: m.playerId === room.hostId,
        bellReady: !!m.bellReady,
        doorOpen: !!m.doorOpen,
        day: m.day || 1,
        swordCount: m.swordCount || 0,
      }));
  }

  function broadcast(room, msg, excludePlayerId = null) {
    for (const m of room.players.values()) {
      if (excludePlayerId && m.playerId === excludePlayerId) continue;
      if (m.ws && m.ws.isOpen()) m.ws.sendJson(msg);
    }
  }

  function broadcastRoomState(room) {
    broadcast(room, {
      type: 'room_state',
      roomCode: room.code,
      hostId: room.hostId,
      players: buildPlayerList(room),
    });
  }

  function checkAndTriggerAllBellAdvance(room) {
    if (!room || room.players.size === 0) return;
    let readyCount = 0;
    for (const m of room.players.values()) {
      if (m.bellReady) readyCount++;
    }
    if (readyCount === room.players.size) {
      for (const m of room.players.values()) m.bellReady = false;
      broadcastRoomState(room);
      broadcast(room, {
        type: 'advance_day',
        message: '全员已敲响纳贡金钟，同步结算进入下一天！',
      });
    }
  }

  function removeMemberFromRoom(member) {
    if (!member.roomCode) return;
    const room = rooms.get(member.roomCode);
    member.roomCode = null;
    member.bellReady = false;
    member.doorOpen = false;
    if (!room) return;

    const pid = member.playerId;
    if (room.players.get(pid) === member) {
      room.players.delete(pid);
    }
    if (room.players.size === 0) {
      rooms.delete(room.code);
      return;
    }
    if (room.hostId === pid) {
      const next = Array.from(room.players.values()).sort((a, b) => a.slot - b.slot)[0];
      room.hostId = next ? next.playerId : '';
    }
    broadcastRoomState(room);
    checkAndTriggerAllBellAdvance(room);
  }

  function handleMessage(member, raw) {
    let msg;
    try { msg = JSON.parse(raw); } catch (_) { return; }
    if (!msg || typeof msg.type !== 'string') return;

    switch (msg.type) {
      case 'ping':
        member.ws.sendJson({ type: 'pong', t: Number(msg.t) || 0, serverNow: Date.now() });
        break;

      case 'create_room': {
        removeMemberFromRoom(member);
        if (typeof msg.playerId === 'string' && msg.playerId.trim()) {
          member.playerId = msg.playerId.trim().slice(0, 32);
        }
        member.nickname = sanitizeNickname(msg.nickname);
        member.slot = 0;
        member.bellReady = false;
        member.doorOpen = false;
        member.day = 1;
        member.swordCount = 3;
        member.workshopSnapshot = '';

        const code = genRoomCode(rooms);
        const room = { code, hostId: member.playerId, players: new Map([[member.playerId, member]]) };
        rooms.set(code, room);
        member.roomCode = code;

        member.ws.sendJson({
          type: 'room_joined',
          roomCode: code,
          playerId: member.playerId,
          slot: member.slot,
          hostId: room.hostId,
          players: buildPlayerList(room),
        });
        break;
      }

      case 'join_room': {
        const code = sanitizeRoomCode(msg.roomCode);
        const room = rooms.get(code);
        if (!room) {
          member.ws.sendJson({ type: 'error', code: 'room_not_found', message: '未找到该房间码，请确认后重试' });
          return;
        }
        if (member.roomCode && member.roomCode !== code) removeMemberFromRoom(member);

        const pid = (typeof msg.playerId === 'string' && msg.playerId.trim())
          ? msg.playerId.trim().slice(0, 32)
          : member.playerId;
        const existing = room.players.get(pid);
        if (!existing && room.players.size >= MAX_PLAYERS_PER_ROOM) {
          member.ws.sendJson({ type: 'error', code: 'room_full', message: '铁匠街已满（最多 4 人）' });
          return;
        }

        const slot = existing ? existing.slot : allocateSlot(room);
        if (slot < 0) {
          member.ws.sendJson({ type: 'error', code: 'room_full', message: '铁匠街已满（最多 4 人）' });
          return;
        }

        member.playerId = pid;
        member.nickname = sanitizeNickname(msg.nickname);
        member.roomCode = code;
        member.slot = slot;
        member.bellReady = existing ? existing.bellReady : false;
        member.doorOpen = existing ? existing.doorOpen : false;
        member.day = existing ? existing.day : 1;
        member.swordCount = existing ? existing.swordCount : 3;
        member.workshopSnapshot = existing ? existing.workshopSnapshot : '';

        if (existing && existing !== member) {
          existing.roomCode = null;
          try { existing.ws.close(); } catch (_) {}
        }
        room.players.set(pid, member);

        member.ws.sendJson({
          type: 'room_joined',
          roomCode: code,
          playerId: pid,
          slot: member.slot,
          hostId: room.hostId,
          players: buildPlayerList(room),
        });
        broadcastRoomState(room);

        // Immediately hydrate every neighbor's 3D workshop for the newcomer & ask everyone to push fresh snapshots
        for (const other of room.players.values()) {
          if (other.playerId === pid) continue;
          if (other.workshopSnapshot) {
            member.ws.sendJson({
              type: 'workshop_snapshot',
              ownerPlayerId: other.playerId,
              slot: other.slot,
              snapshot: other.workshopSnapshot,
              day: other.day,
              swordCount: other.swordCount,
            });
          }
          if (other.ws && other.ws.isOpen()) {
            other.ws.sendJson({ type: 'request_workshop_snapshot' });
          }
        }
        break;
      }

      case 'leave_room':
        removeMemberFromRoom(member);
        member.ws.sendJson({ type: 'left_room' });
        break;

      case 'pose': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        broadcast(room, {
          type: 'pose',
          playerId: member.playerId,
          x: Number(msg.x) || 0,
          y: Number(msg.y) || 0,
          z: Number(msg.z) || 0,
          yaw: Number(msg.yaw) || 0,
          pitch: Number(msg.pitch) || 0,
          holding: !!msg.holding,
          swordLevel: Number(msg.swordLevel) || 0,
          swordForm: typeof msg.swordForm === 'string' ? msg.swordForm.slice(0, 32) : 'worn_sword',
          forgedBy: typeof msg.forgedBy === 'string' ? msg.forgedBy.slice(0, 20) : '',
          swinging: !!msg.swinging,
        }, member.playerId);
        break;
      }

      case 'workshop_snapshot': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room || typeof msg.snapshot !== 'string') return;
        member.workshopSnapshot = msg.snapshot;
        const prevDay = member.day;
        const prevCount = member.swordCount;
        if (Number.isFinite(Number(msg.day)) && Number(msg.day) > 0) member.day = Math.floor(Number(msg.day));
        if (Number.isFinite(Number(msg.swordCount)) && Number(msg.swordCount) >= 0) member.swordCount = Math.floor(Number(msg.swordCount));

        broadcast(room, {
          type: 'workshop_snapshot',
          ownerPlayerId: member.playerId,
          slot: member.slot,
          snapshot: member.workshopSnapshot,
          day: member.day,
          swordCount: member.swordCount,
        }, member.playerId);

        if (member.day !== prevDay || member.swordCount !== prevCount) {
          broadcastRoomState(room);
        }
        break;
      }

      case 'door_state': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const ownerId = (typeof msg.ownerPlayerId === 'string' && msg.ownerPlayerId.trim())
          ? msg.ownerPlayerId.trim()
          : member.playerId;
        const owner = room.players.get(ownerId);
        if (!owner) return;
        owner.doorOpen = !!msg.open;
        broadcast(room, {
          type: 'door_state',
          ownerPlayerId: owner.playerId,
          open: owner.doorOpen,
          fromPlayerId: member.playerId,
          fromName: member.nickname,
        });
        broadcastRoomState(room);
        break;
      }

      case 'bell_ready': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        member.bellReady = !!msg.ready;
        broadcastRoomState(room);
        let readyCount = 0;
        for (const m of room.players.values()) if (m.bellReady) readyCount++;
        if (readyCount < room.players.size) {
          broadcast(room, {
            type: 'coop_notice',
            message: member.bellReady
              ? `${member.nickname} 已敲响金钟等待进入下一天（${readyCount}/${room.players.size}）`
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
          member.ws.sendJson({ type: 'sword_transfer_result', ok: false, message: '对方工坊已离线' });
          return;
        }
        target.ws.sendJson({
          type: 'steal_sword_request',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          swordId: Number(msg.swordId) || 0,
        });
        break;
      }

      case 'sword_transfer_result': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const thief = room.players.get(String(msg.toPlayerId || ''));
        if (thief && thief.ws && thief.ws.isOpen()) {
          thief.ws.sendJson({
            type: 'sword_transfer_result',
            ok: !!msg.ok,
            ownerPlayerId: member.playerId,
            ownerName: member.nickname,
            swordJson: typeof msg.swordJson === 'string' ? msg.swordJson : '',
            swordName: typeof msg.swordName === 'string' ? msg.swordName.slice(0, 32) : '',
            swordLevel: Number(msg.swordLevel) || 0,
            forgedBy: typeof msg.forgedBy === 'string' ? msg.forgedBy.slice(0, 20) : '',
            message: typeof msg.message === 'string' ? msg.message.slice(0, 120) : '',
          });
        }
        if (msg.ok && typeof msg.message === 'string' && msg.message) {
          broadcast(room, { type: 'coop_notice', message: msg.message.slice(0, 120) }, thief ? thief.playerId : null);
        }
        break;
      }

      case 'gift_sword': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const target = room.players.get(String(msg.targetPlayerId || ''));
        if (!target || target.playerId === member.playerId) return;
        target.ws.sendJson({
          type: 'gift_sword_receive',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          swordJson: typeof msg.swordJson === 'string' ? msg.swordJson : '',
          swordName: typeof msg.swordName === 'string' ? msg.swordName.slice(0, 32) : '',
          swordLevel: Number(msg.swordLevel) || 0,
          forgedBy: typeof msg.forgedBy === 'string' ? msg.forgedBy.slice(0, 20) : '',
          x: Number(msg.x) || 0,
          z: Number(msg.z) || 0,
        });
        broadcast(room, {
          type: 'coop_notice',
          message: `${member.nickname} 把 +${Number(msg.swordLevel) || 0} ${String(msg.swordName || '宝剑').slice(0, 20)} 留在了 ${target.nickname} 工坊地上`,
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
          swordName: typeof msg.swordName === 'string' ? msg.swordName.slice(0, 32) : '宝剑',
          swordLevel: Number(msg.swordLevel) || 0,
          swordValue: Number(msg.swordValue) || 0,
          swordForm: typeof msg.swordForm === 'string' ? msg.swordForm.slice(0, 32) : 'worn_sword',
          forgedBy: typeof msg.forgedBy === 'string' ? msg.forgedBy.slice(0, 20) : member.nickname,
        });
        break;
      }

      case 'quick_emote': {
        if (!member.roomCode) return;
        const room = rooms.get(member.roomCode);
        if (!room) return;
        const emoteId = Math.max(0, Math.min(MAX_EMOTE_ID, Math.floor(Number(msg.emoteId) || 0)));
        broadcast(room, {
          type: 'quick_emote',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          emoteId,
        });
        break;
      }
    }
  }

  const server = http.createServer((req, res) => {
    const parsed = new URL(req.url || '/', `http://${req.headers.host || 'localhost'}`);
    const urlPath = parsed.pathname;
    const accept = String(req.headers.accept || '');

    if (urlPath === '/health' || (urlPath === '/' && !accept.includes('text/html'))) {
      let totalPlayers = 0;
      for (const r of rooms.values()) totalPlayers += r.players.size;
      res.writeHead(200, {
        'Content-Type': 'application/json',
        'Access-Control-Allow-Origin': '*',
      });
      res.end(JSON.stringify({
        ok: true,
        service: 'forgetax-coop-street',
        rooms: rooms.size,
        players: totalPlayers,
        uptimeSec: Math.floor(process.uptime()),
      }));
      return;
    }

    if (urlPath === '/' || urlPath === '/join') {
      res.writeHead(200, { 'Content-Type': 'text/html; charset=utf-8', 'Cache-Control': 'no-store' });
      res.end(renderStatusHtml(req, rooms));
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
      slot: 0,
      bellReady: false,
      doorOpen: false,
      day: 1,
      swordCount: 3,
      workshopSnapshot: '',
    };

    member.ws = attachWsHandlers(
      socket,
      (raw) => handleMessage(member, raw),
      () => removeMemberFromRoom(member)
    );
  });

  return { server, rooms };
}

if (require.main === module) {
  const port = Number(process.env.PORT || 8080);
  const host = process.env.HOST || '0.0.0.0';
  const { server } = createCoopServer();
  server.listen(port, host, () => {
    console.log(`[forgetax-coop-street] listening on ${host}:${port}`);
  });
}

module.exports = { createCoopServer };
