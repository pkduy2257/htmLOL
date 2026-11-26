// Đọc tệp .wad.client của LMHT (định dạng 3.x) chỉ để trích tệp, không sửa gì của game. Tên tệp trong WAD là băm xxh64 của đường dẫn viết thường,
// nên muốn lấy một tệp theo đường dẫn thì băm đường dẫn đó (xxh64 dưới đây) rồi tra mục lục.
import fs from 'node:fs';
import zlib from 'node:zlib';

const P1 = 0x9E3779B185EBCA87n, P2 = 0xC2B2AE3D27D4EB4Fn, P3 = 0x165667B19E3779F9n, P4 = 0x85EBCA77C2B2AE63n, P5 = 0x27D4EB2F165667C5n;
const M = (1n << 64n) - 1n;
const rotl = (x, r) => ((x << BigInt(r)) | (x >> BigInt(64 - r))) & M;
const round = (acc, input) => { acc = (acc + input * P2) & M; acc = rotl(acc, 31); return (acc * P1) & M; };
const merge = (acc, val) => { acc ^= round(0n, val); return (acc * P1 + P4) & M; };

export function xxh64(str, seed = 0n) {
  const b = Buffer.from(str.toLowerCase(), 'utf8');
  const len = b.length; let i = 0; let h;
  if (len >= 32) {
    let v1 = (seed + P1 + P2) & M, v2 = (seed + P2) & M, v3 = seed, v4 = (seed - P1) & M;
    while (i <= len - 32) {
      v1 = round(v1, b.readBigUInt64LE(i)); v2 = round(v2, b.readBigUInt64LE(i + 8));
      v3 = round(v3, b.readBigUInt64LE(i + 16)); v4 = round(v4, b.readBigUInt64LE(i + 24)); i += 32;
    }
    h = (rotl(v1, 1) + rotl(v2, 7) + rotl(v3, 12) + rotl(v4, 18)) & M;
    h = merge(h, v1); h = merge(h, v2); h = merge(h, v3); h = merge(h, v4);
  } else { h = (seed + P5) & M; }
  h = (h + BigInt(len)) & M;
  while (i <= len - 8) { h ^= round(0n, b.readBigUInt64LE(i)); h = (rotl(h, 27) * P1 + P4) & M; i += 8; }
  if (i <= len - 4) { h ^= (BigInt(b.readUInt32LE(i)) * P1) & M; h = (rotl(h, 23) * P2 + P3) & M; i += 4; }
  while (i < len) { h ^= (BigInt(b[i]) * P5) & M; h = (rotl(h, 11) * P1) & M; i++; }
  h ^= h >> 33n; h = (h * P2) & M; h ^= h >> 29n; h = (h * P3) & M; h ^= h >> 32n;
  return h;
}

export class Wad {
  constructor(path) {
    this.fd = fs.openSync(path, 'r');
    const head = Buffer.alloc(272); fs.readSync(this.fd, head, 0, 272, 0);
    const count = head.readUInt32LE(268);
    const toc = Buffer.alloc(count * 32); fs.readSync(this.fd, toc, 0, toc.length, 272);
    this.entries = new Map();
    for (let i = 0; i < count; i++) {
      const o = i * 32;
      this.entries.set(toc.readBigUInt64LE(o), { offset: toc.readUInt32LE(o + 8), csize: toc.readUInt32LE(o + 12), usize: toc.readUInt32LE(o + 16), type: toc[o + 20] & 0x0f });
    }
  }
  has(hash) { return this.entries.has(hash); }
  readHash(hash) {
    const e = this.entries.get(hash); if (!e) return null;
    const raw = Buffer.alloc(e.csize); fs.readSync(this.fd, raw, 0, e.csize, e.offset);
    if (e.type === 0) return raw;
    if (e.type === 1) return zlib.gunzipSync(raw);
    if (e.type === 3) return zlib.zstdDecompressSync(raw);
    if (e.type === 4) {
      // Nhiều khúc: có thể mở đầu bằng phần không nén, phần sau là các khung zstd liền nhau.
      const magic = Buffer.from([0x28, 0xB5, 0x2F, 0xFD]);
      const at = raw.indexOf(magic);
      if (at === 0) return zlib.zstdDecompressSync(raw);
      if (at > 0) return Buffer.concat([raw.subarray(0, at), zlib.zstdDecompressSync(raw.subarray(at))]);
      return raw;
    }
    return null;
  }
  read(path) { return this.readHash(xxh64(path)); }
}
