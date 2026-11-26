// Lấy tệp bin của trang phục gốc (skin0) một tướng từ gói WAD trong thư mục game, ghi ra để đọc mô tả hiệu ứng. Chỉ đọc tệp game.
// Cách chạy: node dump-skin.mjs <tướng> <thư mục ra>
import fs from 'node:fs';
import { Wad } from './wad.mjs';
const name = process.argv[2];
const out = process.argv[3];
const w = new Wad('C:/Riot Games/League of Legends/Game/DATA/FINAL/Champions/' + name + '.wad.client');
for (const p of ['data/characters/' + name.toLowerCase() + '/skins/skin0.bin', 'data/characters/' + name.toLowerCase() + '/' + name.toLowerCase() + '.bin']) {
  const d = w.read(p);
  console.log(p, d ? d.length : 'không có');
  if (d) fs.writeFileSync(out + '/' + p.split('/').slice(-1)[0].replace('.bin', '_' + name.toLowerCase() + '.bin'), d);
}
