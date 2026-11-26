# Băm xxh64 (dùng cho đường dẫn tệp trong WAD của LMHT), Python thuần.
P1, P2, P3, P4, P5 = 0x9E3779B185EBCA87, 0xC2B2AE3D27D4EB4F, 0x165667B19E3779F9, 0x85EBCA77C2B2AE63, 0x27D4EB2F165667C5
M = (1 << 64) - 1


def _rotl(x, r):
    return ((x << r) | (x >> (64 - r))) & M


def _round(acc, v):
    acc = (acc + v * P2) & M
    return (_rotl(acc, 31) * P1) & M


def xxh64(s, seed=0):
    b = s.lower().encode('utf-8')
    n = len(b)
    i = 0
    if n >= 32:
        v1, v2, v3, v4 = (seed + P1 + P2) & M, (seed + P2) & M, seed, (seed - P1) & M
        while i <= n - 32:
            v1 = _round(v1, int.from_bytes(b[i:i + 8], 'little'))
            v2 = _round(v2, int.from_bytes(b[i + 8:i + 16], 'little'))
            v3 = _round(v3, int.from_bytes(b[i + 16:i + 24], 'little'))
            v4 = _round(v4, int.from_bytes(b[i + 24:i + 32], 'little'))
            i += 32
        h = (_rotl(v1, 1) + _rotl(v2, 7) + _rotl(v3, 12) + _rotl(v4, 18)) & M
        for v in (v1, v2, v3, v4):
            h ^= _round(0, v)
            h = (h * P1 + P4) & M
    else:
        h = (seed + P5) & M
    h = (h + n) & M
    while i <= n - 8:
        h ^= _round(0, int.from_bytes(b[i:i + 8], 'little'))
        h = (_rotl(h, 27) * P1 + P4) & M
        i += 8
    if i <= n - 4:
        h ^= (int.from_bytes(b[i:i + 4], 'little') * P1) & M
        h = (_rotl(h, 23) * P2 + P3) & M
        i += 4
    while i < n:
        h ^= (b[i] * P5) & M
        h = (_rotl(h, 11) * P1) & M
        i += 1
    h ^= h >> 33
    h = (h * P2) & M
    h ^= h >> 29
    h = (h * P3) & M
    h ^= h >> 32
    return h
