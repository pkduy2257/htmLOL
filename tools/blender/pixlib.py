# Thư viện dùng chung để dựng mô hình 3D trong Blender rồi kết xuất ra khung pixel art (chạy bên trong Blender, không có Pillow).
#
# Cảnh khớp với camera của game: trực giao, nghiêng xuống 56 độ (PixelView.PitchDegrees), 20 điểm ảnh một mét (PixelView.PixelsPerMeter),
# nên một khung kết xuất ghép vào trận mà không phải co giãn (đỡ bể nét). Mỗi khung kết xuất ở độ phân giải gấp SCALE lần rồi được
# pixelize.py (Pillow) thu về đúng cỡ bằng lấy màu phổ biến nhất của từng khối, viền tối và giới hạn bảng màu.
#
# Quy ước trục của Blender: X sang phải màn hình, Y đi vào xa, Z hướng lên. Camera nhìn theo +Y và cúi xuống 56 độ; gốc toạ độ của mô hình là
# tâm bàn chân (hoặc tâm đáy công trình) và được đặt tại điểm neo của khung (giữa ngang, cách hàng đáy pivot_px điểm ảnh).
# Hướng nhìn của mô hình: bậc 0 quay mặt về phía camera (nhìn về -Y), mỗi bậc 45 độ theo chiều kim đồng hồ nhìn từ màn hình: 1 chếch phải gần,
# 2 sang phải (+X), 3 chếch phải xa, 4 quay lưng, 5 chếch trái xa, 6 sang trái, 7 chếch trái gần.
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

PIXELS_PER_METER = 20.0
PITCH_DEGREES = 56.0
SCALE = 4


# ----- Màu -----

def hex_rgb(text):
    """'#aabbcc' thành bộ ba 0..1 theo sRGB."""
    text = text.lstrip('#')
    return (int(text[0:2], 16) / 255.0, int(text[2:4], 16) / 255.0, int(text[4:6], 16) / 255.0)


def to_linear(rgb):
    out = []
    for v in rgb[:3]:
        if v <= 0.04045:
            out.append(v / 12.92)
        else:
            out.append(((v + 0.055) / 1.055) ** 2.4)
    return tuple(out) + (1.0,)


# ----- Cảnh, camera, đèn -----

def argv_after_dashes():
    if '--' in sys.argv:
        return sys.argv[sys.argv.index('--') + 1:]
    return []


def option(name, default=None):
    args = argv_after_dashes()
    if name in args:
        index = args.index(name)
        if index + 1 < len(args):
            return args[index + 1]
    return default


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def setup_render(width, height):
    """Khung kết xuất width x height điểm ảnh cuối, thực tế vẽ ở SCALE lần; nền trong suốt, màu chuẩn, không làm mượt."""
    scene = bpy.context.scene
    engine_names = [item.identifier for item in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
    if 'BLENDER_EEVEE_NEXT' in engine_names:
        scene.render.engine = 'BLENDER_EEVEE_NEXT'
    else:
        scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = width * SCALE
    scene.render.resolution_y = height * SCALE
    scene.render.resolution_percentage = 100
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    scene.render.image_settings.color_depth = '8'
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.view_settings.exposure = 0.0
    scene.view_settings.gamma = 1.0
    scene.display_settings.display_device = 'sRGB'
    try:
        scene.render.filter_size = 0.0
    except Exception:
        pass
    try:
        scene.eevee.taa_render_samples = 1
    except Exception:
        pass
    try:
        scene.eevee.use_shadows = True
    except Exception:
        pass
    return scene


def setup_camera(width, height, pivot_px):
    """
    Camera trực giao nghiêng 56 độ. Điểm gốc (0, 0, 0) rơi vào giữa ngang khung, cách hàng đáy pivot_px điểm ảnh cuối.
    Cỡ cảnh: width điểm ảnh ứng với width / 20 mét.
    """
    scene = bpy.context.scene
    data = bpy.data.cameras.new('camera')
    data.type = 'ORTHO'
    data.ortho_scale = max(width, height) / PIXELS_PER_METER
    data.clip_start = 0.1
    data.clip_end = 400.0
    camera = bpy.data.objects.new('camera', data)
    scene.collection.objects.link(camera)
    pitch = math.radians(PITCH_DEGREES)
    camera.rotation_euler = (math.radians(90.0 - PITCH_DEGREES), 0.0, 0.0)
    distance = 60.0
    camera.location = (0.0, -distance * math.cos(pitch), distance * math.sin(pitch))
    # Dịch khung để gốc toạ độ nằm cách đáy pivot_px điểm ảnh: lens shift tính theo phần của cạnh dài nhất.
    longest = float(max(width, height))
    data.shift_x = 0.0
    data.shift_y = (height / 2.0 - pivot_px) / longest
    scene.camera = camera
    return camera


def setup_light(strength=4.0, ambient=0.55, ambient_color=(0.78, 0.84, 1.0)):
    """Mặt trời từ phía trên bên trái (bóng đổ sang phải như ảnh chụp game gốc) cùng ánh sáng nền xanh nhạt."""
    scene = bpy.context.scene
    sun = bpy.data.lights.new('sun', 'SUN')
    sun.energy = strength
    sun.angle = math.radians(4.0)
    obj = bpy.data.objects.new('sun', sun)
    scene.collection.objects.link(obj)
    travel = Vector((0.55, 0.38, -0.85))
    obj.rotation_euler = travel.to_track_quat('-Z', 'Y').to_euler()
    world = bpy.data.worlds.new('world')
    world.use_nodes = True
    background = world.node_tree.nodes.get('Background')
    background.inputs['Color'].default_value = to_linear(ambient_color)
    background.inputs['Strength'].default_value = ambient
    scene.world = world
    return obj


# ----- Vật liệu hoạt hình (ba bậc tô bóng) -----

def toon_material(name, shadow, base, light, thresholds=(0.34, 0.78)):
    """
    Vật liệu tô bóng ba bậc: tối, thường, sáng, mỗi bậc một màu cố định (hex). Độ sáng lấy từ Diffuse qua Shader to RGB rồi cắt bằng ColorRamp
    hằng số, cho đúng chất pixel art (không có dải chuyển màu).
    """
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    tree = material.node_tree
    tree.nodes.clear()
    output = tree.nodes.new('ShaderNodeOutputMaterial')
    diffuse = tree.nodes.new('ShaderNodeBsdfDiffuse')
    diffuse.inputs['Color'].default_value = (1.0, 1.0, 1.0, 1.0)
    to_rgb = tree.nodes.new('ShaderNodeShaderToRGB')
    to_bw = tree.nodes.new('ShaderNodeRGBToBW')
    ramp = tree.nodes.new('ShaderNodeValToRGB')
    emission = tree.nodes.new('ShaderNodeEmission')
    ramp.color_ramp.interpolation = 'CONSTANT'
    elements = ramp.color_ramp.elements
    elements[0].position = 0.0
    elements[0].color = to_linear(hex_rgb(shadow))
    elements[1].position = thresholds[0]
    elements[1].color = to_linear(hex_rgb(base))
    third = elements.new(thresholds[1])
    third.color = to_linear(hex_rgb(light))
    tree.links.new(diffuse.outputs['BSDF'], to_rgb.inputs['Shader'])
    tree.links.new(to_rgb.outputs['Color'], to_bw.inputs['Color'])
    tree.links.new(to_bw.outputs['Val'], ramp.inputs['Fac'])
    tree.links.new(ramp.outputs['Color'], emission.inputs['Color'])
    emission.inputs['Strength'].default_value = 1.0
    tree.links.new(emission.outputs['Emission'], output.inputs['Surface'])
    return material


def flat_material(name, color):
    """Màu phẳng không phụ thuộc ánh sáng (tinh thể phát sáng, mắt, vạch kẻ)."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    tree = material.node_tree
    tree.nodes.clear()
    output = tree.nodes.new('ShaderNodeOutputMaterial')
    emission = tree.nodes.new('ShaderNodeEmission')
    emission.inputs['Color'].default_value = to_linear(hex_rgb(color))
    emission.inputs['Strength'].default_value = 1.0
    tree.links.new(emission.outputs['Emission'], output.inputs['Surface'])
    return material


# ----- Hình khối (bmesh) -----

def new_object(name, bm, material, parent=None, location=(0.0, 0.0, 0.0), smooth=False):
    mesh = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        for polygon in mesh.polygons:
            polygon.use_smooth = True
    mesh.materials.append(material)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = location
    if parent is not None:
        obj.parent = parent
    return obj


def joint(name, parent=None, location=(0.0, 0.0, 0.0)):
    """Khớp (empty) để xoay bộ phận: các bộ phận con đặt trong toạ độ của khớp."""
    obj = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(obj)
    obj.location = location
    obj.rotation_mode = 'XYZ'
    if parent is not None:
        obj.parent = parent
    return obj


def _finish(bm):
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return bm


def bm_box(sx, sy, sz, cx=0.0, cy=0.0, cz=0.0, top_scale=1.0):
    """Hộp kích thước sx, sy, sz đặt tâm tại (cx, cy, cz); top_scale thu mặt trên theo cả hai chiều (hình chóp cụt)."""
    bm = bmesh.new()
    hx, hy, hz = sx / 2.0, sy / 2.0, sz / 2.0
    ts = top_scale
    pts = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
           (-hx * ts, -hy * ts, hz), (hx * ts, -hy * ts, hz), (hx * ts, hy * ts, hz), (-hx * ts, hy * ts, hz)]
    verts = [bm.verts.new((p[0] + cx, p[1] + cy, p[2] + cz)) for p in pts]
    for idx in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        bm.faces.new([verts[i] for i in idx])
    return _finish(bm)


def bm_frustum(segments, r_bottom, r_top, height, z0=0.0, rotation=0.0, squash=(1.0, 1.0), cx=0.0, cy=0.0, cap_bottom=True, cap_top=True):
    """Hình nón cụt nhiều cạnh (segments cạnh) từ độ cao z0 lên z0 + height; segments 8 cho tháp đá bát giác, 12 trở lên cho tròn."""
    bm = bmesh.new()
    bottom = []
    top = []
    for i in range(segments):
        a = rotation + 2.0 * math.pi * i / segments
        ca, sa = math.cos(a), math.sin(a)
        bottom.append(bm.verts.new((cx + r_bottom * ca * squash[0], cy + r_bottom * sa * squash[1], z0)))
        top.append(bm.verts.new((cx + r_top * ca * squash[0], cy + r_top * sa * squash[1], z0 + height)))
    for i in range(segments):
        j = (i + 1) % segments
        bm.faces.new((bottom[i], bottom[j], top[j], top[i]))
    if cap_bottom and r_bottom > 0.0:
        bm.faces.new(list(reversed(bottom)))
    if cap_top and r_top > 0.0:
        bm.faces.new(top)
    return _finish(bm)


def bm_sphere(rx, ry=None, rz=None, segments=10, rings=7, cx=0.0, cy=0.0, cz=0.0):
    """Mặt cầu hoặc ellipsoid (rx, ry, rz)."""
    if ry is None:
        ry = rx
    if rz is None:
        rz = rx
    bm = bmesh.new()
    top = bm.verts.new((cx, cy, cz + rz))
    bottom = bm.verts.new((cx, cy, cz - rz))
    ring_verts = []
    for r in range(1, rings):
        phi = math.pi * r / rings
        ring = []
        for s in range(segments):
            theta = 2.0 * math.pi * s / segments
            ring.append(bm.verts.new((cx + rx * math.sin(phi) * math.cos(theta), cy + ry * math.sin(phi) * math.sin(theta), cz + rz * math.cos(phi))))
        ring_verts.append(ring)
    first = ring_verts[0]
    last = ring_verts[-1]
    for s in range(segments):
        t = (s + 1) % segments
        bm.faces.new((top, first[t], first[s]))
        bm.faces.new((bottom, last[s], last[t]))
    for r in range(len(ring_verts) - 1):
        for s in range(segments):
            t = (s + 1) % segments
            bm.faces.new((ring_verts[r][s], ring_verts[r][t], ring_verts[r + 1][t], ring_verts[r + 1][s]))
    return _finish(bm)


def bm_tube(points, radii, sides=6, cap_end=True, cap_start=True, flatten=(1.0, 1.0)):
    """
    Ống bám theo đường gấp khúc points (danh sách Vector) với bán kính radii tại từng điểm: búi tóc, khăn, kiếm cong, cần trụ.
    flatten dẹt mặt cắt theo hai trục của ống.
    """
    bm = bmesh.new()
    rings = []
    count = len(points)
    for i in range(count):
        if i == 0:
            tangent = (points[1] - points[0])
        elif i == count - 1:
            tangent = (points[i] - points[i - 1])
        else:
            tangent = (points[i + 1] - points[i - 1])
        tangent = tangent.normalized()
        helper = Vector((0.0, 0.0, 1.0))
        if abs(tangent.dot(helper)) > 0.9:
            helper = Vector((1.0, 0.0, 0.0))
        side = tangent.cross(helper).normalized()
        up = side.cross(tangent).normalized()
        ring = []
        for s in range(sides):
            a = 2.0 * math.pi * s / sides
            offset = side * (math.cos(a) * radii[i] * flatten[0]) + up * (math.sin(a) * radii[i] * flatten[1])
            ring.append(bm.verts.new(points[i] + offset))
        rings.append(ring)
    for i in range(count - 1):
        for s in range(sides):
            t = (s + 1) % sides
            bm.faces.new((rings[i][s], rings[i][t], rings[i + 1][t], rings[i + 1][s]))
    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])
    return _finish(bm)


def bm_transform(bm, matrix):
    bmesh.ops.transform(bm, matrix=matrix, verts=list(bm.verts))
    return bm


def bm_merge(*parts):
    """Gộp nhiều bmesh thành một (để một bộ phận gồm nhiều khối cùng vật liệu)."""
    merged = bmesh.new()
    for part in parts:
        mesh = bpy.data.meshes.new('tmp')
        part.to_mesh(mesh)
        part.free()
        merged.from_mesh(mesh)
        bpy.data.meshes.remove(mesh)
    return _finish(merged)


# ----- Kết xuất -----

def render_png(path):
    scene = bpy.context.scene
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def face_direction(root, direction_index, directions=8):
    """Quay mô hình để nhìn theo hướng direction_index (0 là quay mặt về camera, tăng dần sang phải màn hình)."""
    root.rotation_euler = (0.0, 0.0, math.radians(360.0 * direction_index / directions))
