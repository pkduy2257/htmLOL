// Lấy nhiều tệp theo đường dẫn từ một gói WAD. Danh sách đường dẫn là JSON; tệp ghi theo đường dẫn viết thường dưới thư mục ra. Chỉ đọc tệp game.
// Cách chạy: node get-files.mjs <wad> <danh sách.json> <thư mục ra>
import fs from 'node:fs';
import path from 'node:path';
import { Wad, xxh64 } from './wad.mjs';
const w = new Wad(process.argv[2]);
const list = JSON.parse(fs.readFileSync(process.argv[3], 'utf8'));
let ok = 0;
for (const p of list) {
  const d = w.read(p);
  if (!d) continue;
  // Tên tệp theo băm của đường dẫn (đường dẫn bin gộp trang phục dài quá giới hạn của Windows).
  const f = path.join(process.argv[4], 'files', xxh64(p).toString(16).padStart(16, '0') + path.extname(p).toLowerCase());
  fs.mkdirSync(path.dirname(f), { recursive: true });
  fs.writeFileSync(f, d);
  ok++;
}
console.log('lấy được', ok, '/', list.length);
