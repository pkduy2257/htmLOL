# Chuyển tệp .mapgeo phiên bản 18 (Summoner's Rift hiện hành) về phiên bản 17 để lol2gltf (bản 2025, chỉ đọc tới 17) chuyển được sang glTF.
# Khác biệt duy nhất của v18 theo league-toolkit (ltk_mapgeo/read/version.rs): thêm một u32 "region path hash" vào mỗi lưới (sau cờ hiển thị)
# và vào đầu mỗi đồ thị cảnh. Bỏ hai trường đó, đổi số phiên bản thành 17, mọi byte còn lại giữ nguyên.
# Cách chạy: python mapgeo18to17.py <vào.mapgeo> <ra.mapgeo>
import struct
import sys

src = open(sys.argv[1], 'rb').read()
pos = 0
out = bytearray()


def take(n):
    global pos
    b = src[pos:pos + n]
    pos += n
    return b


def copy(n):
    out.extend(take(n))


def u32():
    return struct.unpack('<I', take(4))[0]


def copy_u32():
    v = u32()
    out.extend(struct.pack('<I', v))
    return v


assert take(4) == b'OEGM'
out.extend(b'OEGM')
version = u32()
assert version == 18, version
out.extend(struct.pack('<I', 17))
# Ghi đè mẫu (v17+): số lượng, mỗi mục chỉ số u32 + chuỗi có độ dài u32.
for _ in range(copy_u32()):
    copy(4)
    copy(copy_u32())
# Khai báo đỉnh: mỗi khai báo 4 + 4 + 15 * 8 byte.
for _ in range(copy_u32()):
    copy(8 + 15 * 8)
# Bộ đệm đỉnh: cờ u8, kích thước u32, dữ liệu.
for _ in range(copy_u32()):
    copy(1)
    copy(copy_u32())
# Bộ đệm chỉ số: cờ u8, kích thước i32, dữ liệu.
for _ in range(copy_u32()):
    copy(1)
    copy(copy_u32())
mesh_count = copy_u32()
for _ in range(mesh_count):
    copy(4)                       # số đỉnh
    decl_count = copy_u32()
    copy(4)                       # khai báo gốc
    copy(4 * decl_count)          # mã bộ đệm đỉnh
    copy(8)                       # số chỉ số, mã bộ đệm chỉ số
    copy(1)                       # cờ hiển thị
    take(4)                       # BỎ: region path hash (v18)
    copy(4)                       # visibility controller path hash
    for _ in range(copy_u32()):   # lưới con
        copy(4)
        copy(copy_u32())
        copy(16)
    copy(1)                       # tắt loại mặt sau
    copy(24 + 64)                 # hộp bao, ma trận
    copy(1)                       # chất lượng
    copy(1 + 2)                   # hành vi chuyển lớp, cờ vẽ u16
    for _ in range(2):            # baked light, stationary light
        copy(copy_u32())
        copy(16)
    for _ in range(copy_u32()):   # ghi đè ảnh của lưới
        copy(4)
        copy(copy_u32())
    copy(16)                      # baked paint scale, bias
graphs = copy_u32()
for _ in range(graphs):
    take(4)                       # BỎ: region path hash (v18)
    copy(4)                       # visibility controller path hash
    copy(32)                      # biên, độ thò, cỡ ô
    per_side = struct.unpack('<H', src[pos:pos + 2])[0]
    copy(2)
    disabled = src[pos]
    copy(1)
    flags = src[pos]
    copy(1)
    vcount = copy_u32()
    icount = copy_u32()
    if disabled:
        continue
    copy(12 * vcount + 2 * icount)
    copy(20 * per_side * per_side)
    if flags & 1:
        copy(icount // 3)
copy(len(src) - pos)              # mặt phản chiếu và phần còn lại
open(sys.argv[2], 'wb').write(out)
print('lưới %d, đồ thị cảnh %d, %d -> %d byte' % (mesh_count, graphs, len(src), len(out)))
