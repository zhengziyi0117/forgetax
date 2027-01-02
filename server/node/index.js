'use strict';

const http = require('http');
const crypto = require('crypto');
const dgram = require('dgram');
const os = require('os');

const WS_GUID = '258EAFA5-E914-47DA-95CA-C5AB0DC85B11';
const ROOM_CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
const MAX_PLAYERS_PER_ROOM = 4;
const MAX_EMOTE_ID = 5;
const MAX_PAYLOAD_BYTES = 512 * 1024; // 512 KB cap per JSON frame (snapshots are ~10-40 KB)
const LAN_DISCOVERY_PORT = 8788;

function detectLocalEndpoints(port) {
  const ipv4 = [];
  const ipv6Global = [];
  const ifaces = os.networkInterfaces();
  for (const name of Object.keys(ifaces)) {
    for (const info of ifaces[name] || []) {
      if (info.internal) continue;
      if (info.family === 'IPv4' || info.family === 4) {
        ipv4.push(`ws://${info.address}:${port}/ws`);
      } else if (info.family === 'IPv6' || info.family === 6) {
        const addr = String(info.address || '').split('%')[0].toLowerCase();
        // Global unicast IPv6: 2000::/3 (skip fe80 link-local, fc/fd ULA, ::1)
        const firstHex = parseInt(addr.split(':')[0] || '0', 16);
        if (firstHex >= 0x2000 && firstHex <= 0x3fff) {
          ipv6Global.push(`ws://[${addr}]:${port}/ws`);
        }
      }
    }
  }
  return { ipv4, ipv6Global };
}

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
          if (opcode === 0x01) {
            onMessage(payload.toString('utf8'));
          }
        } else {
          fragOpcode = opcode;
          fragParts = [payload];
        }
      } else if (opcode === 0x00 && fragOpcode !== 0) {
        fragParts.push(payload);
        let total = 0;
        for (let i = 0; i < fragParts.length; i++) total += fragParts[i].length;
        if (total > MAX_PAYLOAD_BYTES) {
          sendRaw(0x08, Buffer.alloc(0));
          closeNow();
          return;
        }
        if (fin) {
          const full = Buffer.concat(fragParts);
          const wasText = fragOpcode === 0x01;
          fragOpcode = 0;
          fragParts = [];
          if (wasText) onMessage(full.toString('utf8'));
        }
      }
    }
  });

  socket.on('error', () => closeNow());
  socket.on('close', () => closeNow());
  socket.on('end', () => closeNow());

  return {
    sendJson,
    close: () => {
      sendRaw(0x08, Buffer.alloc(0));
      closeNow();
    },
    isClosed: () => closed,
  };
}

function createServer(opts = {}) {
  const startedAt = Date.now();
  const rooms = new Map(); // code -> { code, hostId, cachedSnapshot, players: Map<playerId, member>, order: [] }
  const clients = new Set();
  const enableLanBeacon = Boolean(opts.enableLanBeacon);
  let lanTimer = null;
  let udpSocket = null;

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
    if (current !== member) return; // Already replaced by newer reconnect socket

    room.players.delete(oldPid);
    room.order = room.order.filter((id) => id !== oldPid);

    if (room.players.size === 0) {
      rooms.delete(room.code);
      return;
    }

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
    const urlPath = (req.url || '/').split('?')[0];
    if (urlPath === '/health' || urlPath === '/') {
      res.writeHead(200, {
        'Content-Type': 'application/json; charset=utf-8',
        'Access-Control-Allow-Origin': '*',
      });
      res.end(JSON.stringify({
        ok: true,
        service: 'forgetax-coop-server',
        protocol: 'v1',
        rooms: rooms.size,
        players: countPlayers(),
        uptimeSec: Math.floor((Date.now() - startedAt) / 1000),
      }));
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
        const room = {
          code,
          hostId: member.playerId,
          cachedSnapshot: '',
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
        });
        break;
      }

      case 'join_room': {
        const code = String(msg.roomCode || '').trim().toUpperCase();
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
        for (const m of room.players.values()) if (m.bellReady) readyCount++;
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

  if (enableLanBeacon) {
    try {
      udpSocket = dgram.createSocket({ type: 'udp4', reuseAddr: true });
      udpSocket.on('error', () => {});
      udpSocket.bind(() => {
        try { udpSocket.setBroadcast(true); } catch (_) {}
      });
      lanTimer = setInterval(() => {
        if (!udpSocket || rooms.size === 0) return;
        const addrObj = server.address();
        const port = addrObj && typeof addrObj === 'object' ? addrObj.port : 8787;
        for (const room of rooms.values()) {
          const host = room.players.get(room.hostId);
          const payload = Buffer.from(JSON.stringify({
            app: 'forgetax',
            v: 1,
            roomCode: room.code,
            hostName: host ? host.nickname : '房主',
            port,
            players: room.players.size,
            maxPlayers: MAX_PLAYERS_PER_ROOM,
          }), 'utf8');
          try {
            udpSocket.send(payload, 0, payload.length, LAN_DISCOVERY_PORT, '255.255.255.255');
          } catch (_) {}
        }
      }, 1500);
      if (lanTimer.unref) lanTimer.unref();
    } catch (_) {}
  }

  server.on('close', () => {
    if (lanTimer) { clearInterval(lanTimer); lanTimer = null; }
    if (udpSocket) { try { udpSocket.close(); } catch (_) {} udpSocket = null; }
  });

  return server;
}

if (require.main === module) {
  const port = Number(process.env.PORT || 8787);
  const requestedHost = process.env.HOST || '::';
  const server = createServer({ enableLanBeacon: process.env.DISABLE_LAN_BEACON !== '1' });

  const printEndpoints = (boundHost) => {
    const { ipv4, ipv6Global } = detectLocalEndpoints(port);
    console.log(`[forgetax-coop-server] listening on host=${boundHost} port=${port} (dual-stack IPv6+IPv4 when host=::)`);
    console.log(`[forgetax-coop-server] health check: http://127.0.0.1:${port}/health`);
    if (ipv4.length > 0) {
      console.log('[forgetax-coop-server] LAN IPv4 addresses:');
      for (const u of ipv4) console.log(`  - ${u}`);
    }
    if (ipv6Global.length > 0) {
      console.log('[forgetax-coop-server] Global IPv6 addresses (share directly over 4G/5G/broadband!):');
      for (const u of ipv6Global) console.log(`  - ${u}`);
    } else {
      console.log('[forgetax-coop-server] No global IPv6 (2000::/3) detected on this network.');
    }
  };

  server.once('error', (err) => {
    if (requestedHost === '::' && (err.code === 'EAFNOSUPPORT' || err.code === 'EADDRNOTAVAIL')) {
      console.warn(`[forgetax-coop-server] IPv6 dual-stack unavailable (${err.code}), falling back to 0.0.0.0`);
      server.listen(port, '0.0.0.0', () => printEndpoints('0.0.0.0'));
      return;
    }
    console.error('[forgetax-coop-server] failed to start:', err);
    process.exit(1);
  });

  server.listen({ port, host: requestedHost, ipv6Only: false }, () => printEndpoints(requestedHost));
}

module.exports = { createServer, detectLocalEndpoints };
