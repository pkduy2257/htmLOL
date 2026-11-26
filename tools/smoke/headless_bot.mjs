/**
 * Headless Node.js WebSocket Bot for real-hardware 1vs1 (STEP-06A/6B) and 5vs5 (STEP-07) combat benchmarks.
 * Speaks native Moba.Server REST + binary Moba.Protocol WebSocket so Client 1 keeps 100% of GPU
 * in a single WebGL 3D tab while opponent champion(s) dodge, trade, and spam full combos (5-8 cmd/s).
 */

const MSG_PING = 1;
const MSG_PONG = 2;
const MSG_MATCH_STARTED = 7;
const MSG_MATCH_SNAPSHOT = 8;
const MSG_MATCH_ENDED = 9;
const MSG_COMMAND = 10;
const MSG_MATCH_DELTA_SNAPSHOT = 11;

const COORD_CENTER_X = 7200;
const INV_COORD_SCALE = 0.5;
const MASK_POS = 1 << 0;
const MASK_FACING = 1 << 1;
const MASK_HEALTH = 1 << 2;
const MASK_MAX_HEALTH = 1 << 3;
const MASK_STATE_FLAGS = 1 << 4;
const MASK_TIMER = 1 << 5;
const MASK_SHIELD = 1 << 6;

const CMD_MOVE = 1;
const CMD_ATTACK = 2;
const CMD_ABILITY = 5;
const CMD_LEVEL_UP_ABILITY = 6;

const KIND_CHAMPION = 1;
const KIND_MINION = 2;
const KIND_TOWER = 3;

function encodeCommand(kind, x = 0, y = 0, targetId = 0, slot = 0) {
  const buf = new ArrayBuffer(15);
  const view = new DataView(buf);
  view.setUint8(0, MSG_COMMAND);
  view.setUint8(1, kind);
  view.setFloat32(2, x, true);
  view.setFloat32(6, y, true);
  view.setInt32(10, targetId, true);
  view.setUint8(14, slot);
  return new Uint8Array(buf);
}

function encodePing(seq) {
  const buf = new ArrayBuffer(13);
  const view = new DataView(buf);
  view.setUint8(0, MSG_PING);
  view.setUint32(1, seq >>> 0, true);
  view.setBigInt64(5, BigInt(Date.now()), true);
  return new Uint8Array(buf);
}

class BinaryReader {
  constructor(u8) {
    this.u8 = u8;
    this.view = new DataView(u8.buffer, u8.byteOffset, u8.byteLength);
    this.offset = 0;
  }
  readU8() { const v = this.view.getUint8(this.offset); this.offset += 1; return v; }
  readU16() { const v = this.view.getUint16(this.offset, true); this.offset += 2; return v; }
  readI16() { const v = this.view.getInt16(this.offset, true); this.offset += 2; return v; }
  readI32() { const v = this.view.getInt32(this.offset, true); this.offset += 4; return v; }
  readI64() { const v = this.view.getBigInt64(this.offset, true); this.offset += 8; return v; }
  readF32() { const v = this.view.getFloat32(this.offset, true); this.offset += 4; return v; }
  readCompactFloat() {
    const raw = this.readU16();
    return raw === 65535 ? this.readF32() : raw;
  }
  readString() {
    const len = this.readU16();
    if (len === 0) return '';
    const slice = this.u8.subarray(this.offset, this.offset + len);
    this.offset += len;
    return new TextDecoder('utf-8').decode(slice);
  }
}

export class HeadlessMobaBot {
  constructor(options) {
    this.serverHttp = (options.serverHttp || 'http://localhost:5080').replace(/\/$/, '');
    this.serverWs = (options.serverWs || 'ws://localhost:5080').replace(/\/$/, '');
    this.userName = options.userName || ('bot_' + Math.floor(Math.random() * 900000 + 100000));
    this.password = options.password || 'Password123!';
    this.inviteCode = options.inviteCode;
    this.champion = options.champion || 'ZED';
    this.commandIntervalMs = options.commandIntervalMs || 150; // ~6.6 commands/sec (within 5-8 cmd/s)

    this.token = null;
    this.ws = null;
    this.myUnitId = 0;
    this.myTeam = 0;
    this.units = [];
    this.unitsById = new Map();
    this.lastTick = -1n;
    this.snapshotsReceived = 0;
    this.keyframePackets = 0;
    this.deltaPackets = 0;
    this.totalBytesReceived = 0;
    this.firstSnapshotAt = 0;
    this.lastServerTickMs = 0;
    this.commandsSent = 0;
    this.matchStarted = false;
    this.matchEnded = false;
    this.running = false;
    this.aiTimer = null;
    this.pingTimer = null;
    this.pingSeq = 1;
    this.stepCounter = 0;
    this.strafeSign = 1;
    this.lastError = null;
  }

  async api(method, path, body) {
    const headers = { 'Content-Type': 'application/json' };
    if (this.token) headers['Authorization'] = 'Bearer ' + this.token;
    const res = await fetch(this.serverHttp + path, {
      method,
      headers,
      body: body !== undefined ? JSON.stringify(body) : undefined
    });
    const text = await res.text();
    if (!res.ok) {
      throw new Error(`Bot API ${method} ${path} failed (${res.status}): ${text}`);
    }
    return text ? JSON.parse(text) : null;
  }

  async register() {
    const auth = await this.api('POST', '/api/v1/auth/register', {
      userName: this.userName,
      password: this.password,
      inviteCode: this.inviteCode
    });
    this.token = auth.accessToken || auth.token;
    if (!this.token) {
      throw new Error('Bot register missing accessToken: ' + JSON.stringify(auth));
    }
    return auth;
  }

  async connectSocket() {
    const ticketRes = await this.api('POST', '/api/v1/auth/realtime-ticket');
    const ticket = ticketRes.ticket;
    if (!ticket) throw new Error('Bot missing realtime ticket');

    await new Promise((resolve, reject) => {
      const ws = new WebSocket(`${this.serverWs}/ws?ticket=${encodeURIComponent(ticket)}`);
      ws.binaryType = 'arraybuffer';
      this.ws = ws;

      const timer = setTimeout(() => reject(new Error('Bot WS connect timeout')), 15000);
      ws.addEventListener('open', () => {
        clearTimeout(timer);
        resolve();
      });
      ws.addEventListener('error', (err) => {
        this.lastError = String(err?.message || 'WS error');
        clearTimeout(timer);
        reject(new Error(this.lastError));
      });
      ws.addEventListener('message', (ev) => {
        if (ev.data instanceof ArrayBuffer) {
          this.handleBinary(new Uint8Array(ev.data));
        }
      });
      ws.addEventListener('close', () => {
        this.stopLoops();
      });
    });

    this.pingTimer = setInterval(() => {
      if (this.ws && this.ws.readyState === WebSocket.OPEN) {
        this.ws.send(encodePing(this.pingSeq++));
      }
    }, 2000);
  }

  async joinPickAndReady(roomCode) {
    await this.api('POST', `/api/v1/rooms/${encodeURIComponent(roomCode)}/join`);
    await this.api('POST', `/api/v1/rooms/${encodeURIComponent(roomCode)}/pick`, { champion: this.champion });
    await this.api('POST', `/api/v1/rooms/${encodeURIComponent(roomCode)}/ready`, { ready: true });
  }

  handleBinary(u8) {
    if (!u8 || u8.length < 1) return;
    this.totalBytesReceived += u8.length;
    try {
      const r = new BinaryReader(u8);
      const type = r.readU8();
      if (type === MSG_MATCH_STARTED) {
        r.readString(); // MatchId
        this.myUnitId = r.readI32();
        this.myTeam = r.readU8();
        this.unitsById.clear();
        this.lastTick = -1n;
        this.matchStarted = true;
        this.startCombatLoop();
      } else if (type === MSG_MATCH_SNAPSHOT) {
        const tick = r.readI64();
        r.readI64(); // ServerTimeMs
        r.readF32(); // ElapsedSeconds
        const unitCount = r.readU16();
        this.unitsById.clear();
        for (let i = 0; i < unitCount; i++) {
          const u = this.readFullUnit(r);
          this.unitsById.set(u.id, u);
        }
        this.lastTick = tick;
        this.units = Array.from(this.unitsById.values());
        this.keyframePackets++;
        this.snapshotsReceived++;
        if (this.firstSnapshotAt === 0) this.firstSnapshotAt = Date.now();
      } else if (type === MSG_MATCH_DELTA_SNAPSHOT) {
        const tick = r.readI64();
        const baseTick = r.readI64();
        r.readI64(); // ServerTimeMs
        r.readF32(); // ElapsedSeconds
        this.lastServerTickMs = r.readU8() * 0.25;
        if (baseTick !== this.lastTick) {
          return; // Strict BaseTick guard: ignore stale delta until next keyframe
        }
        const removedCount = r.readU16();
        for (let i = 0; i < removedCount; i++) {
          this.unitsById.delete(r.readI32());
        }
        const spawnedCount = r.readU16();
        for (let i = 0; i < spawnedCount; i++) {
          const u = this.readFullUnit(r);
          this.unitsById.set(u.id, u);
        }
        const updatedCount = r.readU16();
        for (let i = 0; i < updatedCount; i++) {
          const id = r.readI32();
          const mask = r.readU8();
          const existing = this.unitsById.get(id);
          let x = existing ? existing.x : 0;
          let y = existing ? existing.y : 0;
          let health = existing ? existing.health : 0;
          let maxHealth = existing ? existing.maxHealth : 0;
          let state = existing ? existing.state : 0;
          if (mask & MASK_POS) {
            x = COORD_CENTER_X + r.readI16() * INV_COORD_SCALE;
            y = r.readI16() * INV_COORD_SCALE;
          }
          if (mask & MASK_FACING) {
            r.readI16();
          }
          if (mask & MASK_HEALTH) {
            health = r.readCompactFloat();
          }
          if (mask & MASK_MAX_HEALTH) {
            maxHealth = r.readCompactFloat();
          }
          if (mask & MASK_STATE_FLAGS) {
            state = r.readU8();
            r.readU8(); // StatusFlags
          }
          if (mask & MASK_TIMER) {
            r.readU16();
          }
          if (mask & MASK_SHIELD) {
            r.readCompactFloat();
          }
          if (existing) {
            existing.x = x;
            existing.y = y;
            existing.health = health;
            existing.maxHealth = maxHealth;
            existing.state = state;
          }
        }
        this.lastTick = tick;
        this.units = Array.from(this.unitsById.values());
        this.deltaPackets++;
        this.snapshotsReceived++;
        if (this.firstSnapshotAt === 0) this.firstSnapshotAt = Date.now();
      } else if (type === MSG_MATCH_ENDED) {
        this.matchEnded = true;
        this.stopLoops();
      }
    } catch (err) {
      this.lastError = String(err?.message || err);
    }
  }

  readFullUnit(r) {
    const id = r.readI32();
    const kind = r.readU8();
    const team = r.readU8();
    const variant = r.readU8();
    r.readString(); // OwnerName
    const x = r.readF32();
    const y = r.readF32();
    r.readF32(); // Facing
    r.readF32(); // Radius
    const health = r.readF32();
    const maxHealth = r.readF32();
    const state = r.readU8();
    r.readF32(); // TimerRemaining
    r.readU8();  // StatusFlags
    r.readF32(); // Shield
    return { id, kind, team, variant, x, y, health, maxHealth, state };
  }

  sendCmd(kind, x = 0, y = 0, targetId = 0, slot = 0) {
    if (!this.ws || this.ws.readyState !== WebSocket.OPEN) return;
    this.ws.send(encodeCommand(kind, x, y, targetId, slot));
    this.commandsSent++;
  }

  startCombatLoop() {
    if (this.running) return;
    this.running = true;
    // Immediately queue Q/W/E/R level ups as levels unlock
    for (let slot = 0; slot < 4; slot++) {
      this.sendCmd(CMD_LEVEL_UP_ABILITY, 0, 0, 0, slot);
    }

    this.aiTimer = setInterval(() => {
      if (!this.running || this.matchEnded) return;
      this.stepCombatAi();
    }, this.commandIntervalMs);
  }

  stepCombatAi() {
    this.stepCounter++;
    const me = this.units.find(u => u.id === this.myUnitId);
    if (!me || me.health <= 0) return;

    // Periodically level up abilities as XP grows
    if (this.stepCounter % 15 === 0) {
      const slot = (this.stepCounter / 15) % 4;
      this.sendCmd(CMD_LEVEL_UP_ABILITY, 0, 0, 0, slot | 0);
    }

    // Find enemy champion first, fallback to nearest enemy minion in Mid Lane
    let enemyChamp = null;
    let bestChampDist = Infinity;
    let enemyMinion = null;
    let bestMinionDist = Infinity;

    for (const u of this.units) {
      if (u.team === this.myTeam || u.health <= 0) continue;
      const dist = Math.hypot(u.x - me.x, u.y - me.y);
      if (u.kind === KIND_CHAMPION && dist < bestChampDist) {
        bestChampDist = dist;
        enemyChamp = u;
      } else if (u.kind === KIND_MINION && dist < bestMinionDist) {
        bestMinionDist = dist;
        enemyMinion = u;
      }
    }

    // Keep contesting center Mid Lane (~7200, 0) so combat always overlaps client camera
    const target = (enemyChamp && bestChampDist < 2200) ? enemyChamp : (enemyMinion || enemyChamp);
    if (!target) {
      const midX = this.myTeam === 2 ? 7380 : 6980;
      const midY = (this.stepCounter % 6 - 3) * 45;
      this.sendCmd(CMD_MOVE, midX, midY, 0, 0);
      return;
    }

    const dx = target.x - me.x;
    const dy = target.y - me.y;
    const dist = Math.hypot(dx, dy);

    // If too far from Mid Lane center, walk aggressively toward opponent
    if (dist > 680) {
      const jitterY = ((this.stepCounter & 1) === 0 ? 1 : -1) * 90;
      this.sendCmd(CMD_MOVE, target.x, target.y + jitterY, 0, 0);
      return;
    }

    // Combat rotation at 6.6 cmd/s: alternate weave-strafe, Q/W/E/R combo, and basic attacks
    const phase = this.stepCounter % 6;
    if (phase === 0) {
      this.strafeSign = -this.strafeSign;
      const nx = dist > 1 ? (-dy / dist) : 0;
      const ny = dist > 1 ? (dx / dist) : 1;
      // Strafe perpendicular around target while maintaining combat spacing (~340u)
      const pull = dist > 420 ? 160 : (dist < 220 ? -120 : 0);
      const px = me.x + (dist > 1 ? (dx / dist) * pull : 0) + nx * 165 * this.strafeSign;
      const py = me.y + (dist > 1 ? (dy / dist) * pull : 0) + ny * 165 * this.strafeSign;
      this.sendCmd(CMD_MOVE, px, py, 0, 0);
    } else if (phase === 1) {
      this.sendCmd(CMD_ABILITY, target.x, target.y, target.id, 0); // Q
    } else if (phase === 2) {
      this.sendCmd(CMD_ATTACK, target.x, target.y, target.id, 0); // AA
    } else if (phase === 3) {
      this.sendCmd(CMD_ABILITY, target.x, target.y, target.id, 1); // W
    } else if (phase === 4) {
      this.sendCmd(CMD_ABILITY, target.x, target.y, target.id, 2); // E
    } else {
      // Try R if champion is in range, otherwise weave Q/AA
      if (target.kind === KIND_CHAMPION && dist <= 625) {
        this.sendCmd(CMD_ABILITY, target.x, target.y, target.id, 3); // R
      } else {
        this.sendCmd(CMD_ATTACK, target.x, target.y, target.id, 0);
      }
    }
  }

  stopLoops() {
    this.running = false;
    if (this.aiTimer) { clearInterval(this.aiTimer); this.aiTimer = null; }
    if (this.pingTimer) { clearInterval(this.pingTimer); this.pingTimer = null; }
  }

  async close() {
    this.stopLoops();
    if (this.ws) {
      try { this.ws.close(); } catch {}
      this.ws = null;
    }
  }

  stats() {
    const elapsedSec = this.firstSnapshotAt > 0 ? Math.max(0.1, (Date.now() - this.firstSnapshotAt) / 1000) : 0.1;
    return {
      userName: this.userName,
      champion: this.champion,
      myUnitId: this.myUnitId,
      myTeam: this.myTeam,
      matchStarted: this.matchStarted,
      snapshotsReceived: this.snapshotsReceived,
      keyframePackets: this.keyframePackets,
      deltaPackets: this.deltaPackets,
      bandwidthKBps: Number(((this.totalBytesReceived / 1024) / elapsedSec).toFixed(2)),
      lastServerTickMs: this.lastServerTickMs,
      commandsSent: this.commandsSent,
      lastError: this.lastError
    };
  }
}
