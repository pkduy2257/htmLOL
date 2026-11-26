// Trích địa hình Summoner's Rift (base_srx.mapgeo + materials.bin) cùng mọi ảnh dán mà vật liệu tham chiếu từ Map11.wad.client của bản game
// cài trên máy, ghi vào <thư mục>/gamedata theo đúng đường dẫn gốc để lol2gltf mapgeo2gltf đóng gói ảnh. Chỉ đọc, không sửa tệp game.
// Cách chạy: node extract-map.mjs <thư mục ra> [tên=base_srx]
import fs from 'node:fs';
import path from 'node:path';
import { Wad } from './wad.mjs';

const out = process.argv[2];
const name = process.argv[3] || 'base_srx';
const game = 'C:/Riot Games/League of Legends/Game/DATA/FINAL';
const wads = [new Wad(game + '/Maps/Shipping/Map11.wad.client'), new Wad(game + '/Global.wad.client')];
const read = (p) => { for (const w of wads) { const b = w.read(p); if (b) return b; } return null; };
const save = (p, data) => { const f = path.join(out, 'gamedata', p.toLowerCase()); fs.mkdirSync(path.dirname(f), { recursive: true }); fs.writeFileSync(f, data); };

const geo = 'data/maps/mapgeometry/map11/' + name + '.mapgeo';
const mat = 'data/maps/mapgeometry/map11/' + name + '.materials.bin';
const geoData = read(geo); const matData = read(mat);
fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, name + '.mapgeo'), geoData);
fs.writeFileSync(path.join(out, name + '.materials.bin'), matData);
save(geo, geoData); save(mat, matData);
// Đường dẫn ảnh trong materials.bin là chuỗi ASCII (độ dài 2 byte rồi nội dung).
const text = matData.toString('latin1');
const found = new Set();
for (const m of text.matchAll(/[A-Za-z0-9_\/\.\-]+\.(?:tex|dds)/g)) found.add(m[0]);
let ok = 0, miss = [];
for (const p of found) {
  const variants = [p, p.replace(/\.dds$/i, '.tex'), p.replace(/\.tex$/i, '.dds')];
  let done = false;
  for (const v of variants) { const d = read(v); if (d) { save(v, d); if (v !== p) save(p, d); ok++; done = true; break; } }
  if (!done) miss.push(p);
}
console.log(JSON.stringify({ mapgeo: geoData.length, materials: matData.length, textures: found.size, extracted: ok, missing: miss.length, sampleMissing: miss.slice(0, 5) }));
