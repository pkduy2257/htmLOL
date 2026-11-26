# Đọc đầy đủ tệp .bin (định dạng PROP của LMHT) thành cây Python: mỗi đối tượng là {'__class': băm lớp, tên trường: giá trị}. Tên lớp và tên trường
# lưu bằng băm FNV-1a 32 của tên viết thường; NAMES là các tên đã biết (đủ cho hệ hiệu ứng), tên chưa biết giữ dạng '#xxxxxxxx'.
# Bảng kiểu theo ltk_meta (league-toolkit): 0..18 nguyên thủy, 128 Container, 129 Unordered, 130 Struct, 131 Embedded, 132 Link, 133 Optional,
# 134 Map, 135 BitBool.
import struct


def fnv1a(s):
    h = 0x811C9DC5
    for c in s.lower().encode('utf-8'):
        h = ((h ^ c) * 0x01000193) & 0xFFFFFFFF
    return h


KNOWN = '''VfxSystemDefinitionData complexEmitterDefinitionData simpleEmitterDefinitionData particleName particlePath flags
VfxEmitterDefinitionData emitterName texture particleColorTexture birthColor color particleLifetime lifetime rate birthScale0 scale0 birthVelocity
bindWeight isSingleParticle primitive texDiv birthRotation0 rotation0 emitOffset blendMode disabled timeBeforeFirstEmission particleLinger
birthUvOffset uvScrollRate emitterLinger birthFrameRate numFrames frameRate alphaRef birthDrag worldAcceleration birthAcceleration velocity
birthRotationalVelocity0 isUniformScale constantValue dynamics times values probabilityTables ValueFloat ValueVector2 ValueVector3 ValueColor
VfxAnimatedFloatVariableData VfxAnimatedVector3fVariableData VfxAnimatedColorVariableData VfxProbabilityTableData
VfxPrimitiveMesh VfxPrimitiveArbitraryQuad VfxPrimitiveCameraQuad VfxPrimitiveCameraUnbound VfxPrimitiveBeam VfxPrimitiveCameraSegmentBeam
VfxPrimitivePlanarProjection VfxPrimitiveArbitraryTrail VfxPrimitiveCameraTrail VfxPrimitiveRay mMesh mSimpleMeshName mMeshName
birthUVScrollRate texAddressModeBase particleUVScrollRate uvMode miscRenderFlags pass depthBiasFactors directionVelocityScale
importance colorLookUpTypeX colorLookUpTypeY particleColorLookUpScaleX particleUvScrollRate textureMult texMult texture_mult
erosionDefinition fieldCollectionDefinition birthOrbitalVelocity orbitalVelocity emitterUvScrollRate emitRotationAngles emitRotationAxes
uvRotation uvScale0 birthUvScale0 birthUvRotate0 particleIsLocalOrientation isDirectionOriented isRandomStartFrame startFrame
textureMultDef TextureMultData textureFlipU textureFlipV scaleOverride visibilityRadius soundOnCreateDefault drag acceleration'''.split()
NAMES = {fnv1a(n): n for n in KNOWN}


class Reader:
    def __init__(self, d, p=0):
        self.d = d
        self.p = p

    def un(self, fmt):
        v = struct.unpack_from('<' + fmt, self.d, self.p)
        self.p += struct.calcsize('<' + fmt)
        return v if len(v) > 1 else v[0]


def name(h):
    return NAMES.get(h, '#%08x' % h)


def value(r, t):
    if t == 0:
        return None
    if t == 1:
        return bool(r.un('B'))
    fmt = {2: 'b', 3: 'B', 4: 'h', 5: 'H', 6: 'i', 7: 'I', 8: 'q', 9: 'Q', 10: 'f', 11: '2f', 12: '3f', 13: '4f', 14: '16f', 15: '4B', 17: 'I', 18: 'Q'}
    if t in fmt:
        return r.un(fmt[t])
    if t == 16:
        n = r.un('H')
        s = r.d[r.p:r.p + n].decode('latin1')
        r.p += n
        return s
    if t in (128, 129):
        et = r.un('B')
        r.un('I')
        n = r.un('I')
        return [value(r, et) for _ in range(n)]
    if t in (130, 131):
        cls = r.un('I')
        if cls == 0:
            return {}
        r.un('I')
        n = r.un('H')
        out = {'__class': name(cls)}
        for _ in range(n):
            fh = r.un('I')
            ft = r.un('B')
            out[name(fh)] = value(r, ft)
        return out
    if t == 132:
        return ('link', r.un('I'))
    if t == 133:
        et = r.un('B')
        present = r.un('B')
        return value(r, et) if present else None
    if t == 134:
        kt = r.un('B')
        vt = r.un('B')
        r.un('I')
        n = r.un('I')
        return {str(value(r, kt)): value(r, vt) for _ in range(n)}
    if t == 135:
        return bool(r.un('B'))
    raise ValueError('kiểu lạ %d ở %d' % (t, r.p))


def read(path):
    d = open(path, 'rb').read()
    r = Reader(d)
    if d[:4] == b'PTCH':
        r.p = 16
    assert d[r.p:r.p + 4] == b'PROP'
    r.p += 4
    version = r.un('I')
    if version >= 2:
        for _ in range(r.un('I')):
            n = r.un('H')
            r.p += n
    count = r.un('I')
    classes = [r.un('I') for _ in range(count)]
    objects = {}
    for cls in classes:
        size = r.un('I')
        end = r.p + size
        path_hash = r.un('I')
        n = r.un('H')
        obj = {'__class': name(cls)}
        for _ in range(n):
            fh = r.un('I')
            ft = r.un('B')
            obj[name(fh)] = value(r, ft)
        objects[path_hash] = obj
        r.p = end
    return objects
