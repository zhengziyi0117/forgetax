// Cloudflare Workers + Durable Objects relay speaking the exact same ForgeTax Co-op JSON v1 protocol.
// Note: For Mainland China users, prefer Tencent CloudBase (微信云托管) or a domestic Node.js server (20-50ms RTT).
// Cloudflare Workers serves as a free global fallback (~150-250ms RTT, compensated by 1.8s Sync Resonance).

const ROOM_CODE_ALPHABET = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
const MAX_PLAYERS_PER_ROOM = 4;
const MAX_EMOTE_ID = 5;

function sanitizeNickname(raw) {
  const s = String(raw || '').trim().replace(/[\r\n\t<>]/g, '').slice(0, 16);
  return s || '无名铁匠';
}

function randomId(len = 12) {
  const arr = new Uint8Array(len);
  crypto.getRandomValues(arr);
  return Array.from(arr, (b) => b.toString(16).padStart(2, '0')).join('').slice(0, len);
}

function randomRoomCode(existing) {
  for (let i = 0; i < 64; i++) {
    const arr = new Uint8Array(6);
    crypto.getRandomValues(arr);
    let code = '';
    for (let j = 0; j < 6; j++) code += ROOM_CODE_ALPHABET[arr[j] % ROOM_CODE_ALPHABET.length];
    if (!existing.has(code)) return code;
  }
  return randomId(6).toUpperCase();
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (url.pathname === '/health' || url.pathname === '/') {
      if (request.headers.get('Upgrade') !== 'websocket') {
        return new Response(JSON.stringify({
          ok: true,
          service: 'forgetax-coop-cf-worker',
          protocol: 'v1',
        }), {
          headers: {
            'Content-Type': 'application/json; charset=utf-8',
            'Access-Control-Allow-Origin': '*',
          },
        });
      }
    }

    if (request.headers.get('Upgrade') === 'websocket') {
      // Single global hub keeps room-code lookup zero-friction without sharding redirects
      const id = env.FORGE_HUB.idFromName('global-v1');
      return env.FORGE_HUB.get(id).fetch(request);
    }

    return new Response(JSON.stringify({ ok: false, error: 'not_found' }), {
      status: 404,
      headers: { 'Content-Type': 'application/json' },
    });
  },
};

export class ForgeHub {
  constructor() {
    this.rooms = new Map();
  }

  buildPlayerList(room) {
    const list = [];
    for (let i = 0; i < room.order.length; i++) {
      const m = room.players.get(room.order[i]);
      if (!m) continue;
      list.push({
        playerId: m.playerId,
        nickname: m.nickname,
        slot: i,
        isHost: m.playerId === room.hostId,
      });
    }
    return list;
  }

  sendJson(ws, obj) {
    try {
      ws.send(JSON.stringify(obj));
    } catch (_) {}
  }

  broadcast(room, obj, excludePlayerId = null) {
    const raw = JSON.stringify(obj);
    for (const [pid, m] of room.players.entries()) {
      if (excludePlayerId && pid === excludePlayerId) continue;
      try { m.ws.send(raw); } catch (_) {}
    }
  }

  broadcastRoomState(room) {
    this.broadcast(room, {
      type: 'room_state',
      roomCode: room.code,
      hostId: room.hostId,
      players: this.buildPlayerList(room),
    });
  }

  removeMember(member) {
    if (!member.roomCode) return;
    const room = this.rooms.get(member.roomCode);
    const oldPid = member.playerId;
    member.roomCode = null;
    if (!room) return;
    if (room.players.get(oldPid) !== member) return;

    room.players.delete(oldPid);
    room.order = room.order.filter((id) => id !== oldPid);
    if (room.players.size === 0) {
      this.rooms.delete(room.code);
      return;
    }
    if (room.hostId === oldPid) {
      room.hostId = room.order[0];
      const nextHost = room.players.get(room.hostId);
      this.broadcast(room, {
        type: 'host_changed',
        roomCode: room.code,
        hostId: room.hostId,
        hostName: nextHost ? nextHost.nickname : '',
      });
    }
    this.broadcastRoomState(room);
  }

  async fetch(request) {
    if (request.headers.get('Upgrade') !== 'websocket') {
      return new Response('Expected WebSocket', { status: 426 });
    }
    const pair = new WebSocketPair();
    const [client, server] = Object.values(pair);
    server.accept();

    const member = {
      ws: server,
      playerId: randomId(12),
      nickname: '无名铁匠',
      roomCode: null,
    };

    server.addEventListener('message', (ev) => {
      this.handleMessage(member, ev.data);
    });
    server.addEventListener('close', () => this.removeMember(member));
    server.addEventListener('error', () => this.removeMember(member));

    return new Response(null, { status: 101, webSocket: client });
  }

  handleMessage(member, raw) {
    if (typeof raw !== 'string') return;
    let msg;
    try { msg = JSON.parse(raw); } catch (_) { return; }
    if (!msg || typeof msg.type !== 'string') return;

    switch (msg.type) {
      case 'ping':
        this.sendJson(member.ws, { type: 'pong', t: msg.t || 0, serverNow: Date.now() });
        break;

      case 'create_room': {
        this.removeMember(member);
        if (typeof msg.playerId === 'string' && msg.playerId.trim()) {
          member.playerId = msg.playerId.trim().slice(0, 32);
        }
        member.nickname = sanitizeNickname(msg.nickname);
        const code = randomRoomCode(this.rooms);
        const room = {
          code,
          hostId: member.playerId,
          cachedSnapshot: '',
          players: new Map([[member.playerId, member]]),
          order: [member.playerId],
        };
        this.rooms.set(code, room);
        member.roomCode = code;
        this.sendJson(member.ws, {
          type: 'room_joined',
          roomCode: code,
          playerId: member.playerId,
          isHost: true,
          hostId: room.hostId,
          players: this.buildPlayerList(room),
          cachedSnapshot: '',
        });
        break;
      }

      case 'join_room': {
        const code = String(msg.roomCode || '').trim().toUpperCase();
        const room = this.rooms.get(code);
        if (!room) {
          this.sendJson(member.ws, { type: 'error', code: 'room_not_found', message: '未找到该房间码' });
          return;
        }
        if (member.roomCode && member.roomCode !== code) this.removeMember(member);
        const requestedPid = (typeof msg.playerId === 'string' && msg.playerId.trim())
          ? msg.playerId.trim().slice(0, 32)
          : member.playerId;
        const existing = room.players.get(requestedPid);
        if (!existing && room.players.size >= MAX_PLAYERS_PER_ROOM) {
          this.sendJson(member.ws, { type: 'error', code: 'room_full', message: '房间已满（最多4人）' });
          return;
        }
        member.playerId = requestedPid;
        member.nickname = sanitizeNickname(msg.nickname);
        member.roomCode = code;
        if (existing && existing !== member) {
          existing.roomCode = null;
          try { existing.ws.close(); } catch (_) {}
        }
        room.players.set(member.playerId, member);
        if (!room.order.includes(member.playerId)) room.order.push(member.playerId);

        const isHost = room.hostId === member.playerId;
        this.sendJson(member.ws, {
          type: 'room_joined',
          roomCode: code,
          playerId: member.playerId,
          isHost,
          hostId: room.hostId,
          players: this.buildPlayerList(room),
          cachedSnapshot: room.cachedSnapshot || '',
        });
        this.broadcastRoomState(room);
        if (!isHost) {
          const host = room.players.get(room.hostId);
          if (host) {
            this.sendJson(host.ws, { type: 'request_snapshot', forPlayerId: member.playerId, forName: member.nickname });
          }
        }
        break;
      }

      case 'leave_room':
        this.removeMember(member);
        this.sendJson(member.ws, { type: 'left_room' });
        break;

      case 'pose': {
        const room = member.roomCode ? this.rooms.get(member.roomCode) : null;
        if (!room) return;
        this.broadcast(room, {
          type: 'pose',
          playerId: member.playerId,
          x: Number(msg.x) || 0,
          y: Number(msg.y) || 0,
          z: Number(msg.z) || 0,
          yaw: Number(msg.yaw) || 0,
          pitch: Number(msg.pitch) || 0,
          holding: Boolean(msg.holding),
          swordLevel: Math.max(0, Math.min(99, Number(msg.swordLevel) || 0)),
          swordForm: String(msg.swordForm || 'worn_sword').slice(0, 32),
          swinging: Boolean(msg.swinging),
        }, member.playerId);
        break;
      }

      case 'coop_action': {
        const room = member.roomCode ? this.rooms.get(member.roomCode) : null;
        const host = room ? room.players.get(room.hostId) : null;
        if (!host) return;
        this.sendJson(host.ws, {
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
        const room = member.roomCode ? this.rooms.get(member.roomCode) : null;
        if (!room || room.hostId !== member.playerId || typeof msg.snapshot !== 'string') return;
        room.cachedSnapshot = msg.snapshot;
        this.broadcast(room, { type: 'room_snapshot', snapshot: msg.snapshot }, member.playerId);
        break;
      }

      case 'fx_event': {
        const room = member.roomCode ? this.rooms.get(member.roomCode) : null;
        if (!room || room.hostId !== member.playerId) return;
        this.broadcast(room, {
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
        const room = member.roomCode ? this.rooms.get(member.roomCode) : null;
        if (!room) return;
        const emoteId = Math.floor(Number(msg.emoteId));
        if (!Number.isFinite(emoteId) || emoteId < 0 || emoteId > MAX_EMOTE_ID) return;
        this.broadcast(room, {
          type: 'quick_emote',
          fromPlayerId: member.playerId,
          fromName: member.nickname,
          emoteId,
        });
        break;
      }
    }
  }
}
