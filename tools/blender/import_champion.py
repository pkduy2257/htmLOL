# Nhập mô hình gốc (.glb) của một tướng vào Blender, đổi vật liệu sang tô bóng hoạt hình 3 bậc (giữ nguyên màu từ tranh dán), rồi kết xuất 8 hướng cho
# từng hoạt ảnh bằng cùng camera, ánh sáng và khung với các mô hình khác (pixlib.py). Không tự dựng mô hình: hình dạng và hoạt ảnh lấy từ tệp .glb.
#
# Xem nội dung tệp trước khi lập kế hoạch:
#   blender -b -P import_champion.py -- --list --glb a.glb[,b.glb,...]
# Kết xuất theo kế hoạch (tệp JSON):
#   blender -b -P import_champion.py -- --plan plan.json --out <thư mục>
# Kế hoạch mẫu:
#   {"name": "yasuo", "glb": ["D:/game model/yasuo_idle.glb", "D:/game model/yasuo_run.glb"], "height": 3.7, "yaw": 0,
#    "canvas": [80, 80, 14],
#    "anims": {"idle":   {"action": "Idle1_Raw", "frames": 4, "loop": true},
#              "walk":   {"action": "Run_Base",  "frames": 8, "loop": true},
#              "attack": {"action": "Attack1",   "frames": 5, "loop": false},
#              "cast":   {"action": "Spell1",    "frames": 4, "loop": false}}}
# "hide" (tuỳ chọn) là các mẫu tên bộ phận cần ẩn khỏi kết xuất.
# glb đầu tiên cung cấp mô hình; các glb sau chỉ lấy hoạt ảnh (gán lên cùng bộ xương theo tên xương), rồi bỏ phần mô hình thừa.
# height là chiều cao mô hình trong cảnh (mét của game, 20 điểm ảnh một mét, camera nghiêng 56 độ nên 1 mét chiều cao ứng với khoảng 11 điểm ảnh);
# yaw là góc quay thêm (độ) để mặt mô hình hướng về camera ở hướng 0.
import json
import re
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixlib as px

RAMP_STOPS = ((0.0, 0.8), (0.34, 1.02), (0.78, 1.2))
# Góc ngả quanh trục X (độ) cho mô hình xuất nằm ngang (lính), đặt từ khóa "pitch" của kế hoạch.
PITCH = 0.0


# ----- Nhập -----

def import_glb(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [obj for obj in bpy.data.objects if obj not in before]


def is_helper(obj):
    """Hình dạng xương do trình nhập tạo để hiển thị, không phải mô hình."""
    if obj.type != 'MESH':
        return False
    if obj.name.startswith('Icosphere') or obj.name.startswith('Bone'):
        return True
    for collection in obj.users_collection:
        if collection.name.startswith('glTF_not_exported'):
            return True
    return False


def describe(objects):
    lines = []
    for obj in objects:
        lines.append('%s: %s' % (obj.type, obj.name))
        if obj.type == 'ARMATURE':
            lines.append('   xương: %d' % len(obj.data.bones))
        if obj.type == 'MESH' and not is_helper(obj):
            mats = [m.name for m in obj.data.materials if m]
            lines.append('   đỉnh: %d, vật liệu: %s' % (len(obj.data.vertices), ', '.join(mats)))
    return lines


# ----- Vật liệu hoạt hình giữ màu gốc -----

def image_and_color(material):
    """Tìm nút ảnh (hoặc màu cố định) đang cấp màu nền cho Principled BSDF của vật liệu."""
    if not material.use_nodes:
        return None, (0.8, 0.8, 0.8, 1.0), None
    tree = material.node_tree
    principled = None
    for node in tree.nodes:
        if node.type == 'BSDF_PRINCIPLED':
            principled = node
            break
    if principled is None:
        # Vật liệu không chiếu sáng (KHR_materials_unlit, như mô hình xuất từ modelviewer.lol): ảnh dán nối thẳng vào Emission.
        for node in tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image is not None:
                return node, (0.8, 0.8, 0.8, 1.0), node.outputs.get('Alpha')
        return None, (0.8, 0.8, 0.8, 1.0), None
    base = principled.inputs['Base Color']
    color = tuple(base.default_value)
    image_node = None
    if base.is_linked:
        source = base.links[0].from_node
        if source.type == 'TEX_IMAGE':
            image_node = source
        else:
            for sub in source.inputs:
                if sub.is_linked and sub.links[0].from_node.type == 'TEX_IMAGE':
                    image_node = sub.links[0].from_node
                    break
    alpha_link = None
    alpha = principled.inputs.get('Alpha')
    if alpha is not None and alpha.is_linked:
        alpha_link = alpha.links[0].from_socket
    return image_node, color, alpha_link


def toonify(material):
    """Thay vật liệu bằng: Emission(màu gốc x bậc sáng tối từ Diffuse), cắt trong suốt cứng. Ảnh dùng lọc điểm để không nhoè."""
    image_node, color, alpha_socket = image_and_color(material)
    image = None
    if image_node is not None:
        image = image_node.image
    tree = material.node_tree if material.use_nodes else None
    if tree is None:
        material.use_nodes = True
        tree = material.node_tree
    tree.nodes.clear()
    output = tree.nodes.new('ShaderNodeOutputMaterial')
    diffuse = tree.nodes.new('ShaderNodeBsdfDiffuse')
    to_rgb = tree.nodes.new('ShaderNodeShaderToRGB')
    to_bw = tree.nodes.new('ShaderNodeRGBToBW')
    ramp = tree.nodes.new('ShaderNodeValToRGB')
    mix = tree.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    mix.inputs['Factor'].default_value = 1.0
    emission = tree.nodes.new('ShaderNodeEmission')
    ramp.color_ramp.interpolation = 'CONSTANT'
    elements = ramp.color_ramp.elements
    elements[0].position = RAMP_STOPS[0][0]
    elements[0].color = (RAMP_STOPS[0][1], RAMP_STOPS[0][1], RAMP_STOPS[0][1], 1.0)
    elements[1].position = RAMP_STOPS[1][0]
    elements[1].color = (RAMP_STOPS[1][1], RAMP_STOPS[1][1], RAMP_STOPS[1][1], 1.0)
    third = elements.new(RAMP_STOPS[2][0])
    third.color = (RAMP_STOPS[2][1], RAMP_STOPS[2][1], RAMP_STOPS[2][1], 1.0)
    tree.links.new(diffuse.outputs['BSDF'], to_rgb.inputs['Shader'])
    tree.links.new(to_rgb.outputs['Color'], to_bw.inputs['Color'])
    tree.links.new(to_bw.outputs['Val'], ramp.inputs['Fac'])
    tree.links.new(ramp.outputs['Color'], mix.inputs[7])
    texture = None
    if image is not None:
        texture = tree.nodes.new('ShaderNodeTexImage')
        texture.image = image
        texture.interpolation = 'Closest'
        tree.links.new(texture.outputs['Color'], mix.inputs[6])
    else:
        mix.inputs[6].default_value = color
    tree.links.new(mix.outputs[2], emission.inputs['Color'])
    surface = emission.outputs['Emission']
    if texture is not None and alpha_socket is not None:
        # Cắt cứng độ trong suốt (tóc, vải có lỗ): điểm có alpha dưới 0,5 coi như trong suốt.
        compare = tree.nodes.new('ShaderNodeMath')
        compare.operation = 'GREATER_THAN'
        compare.inputs[1].default_value = 0.5
        tree.links.new(texture.outputs['Alpha'], compare.inputs[0])
        transparent = tree.nodes.new('ShaderNodeBsdfTransparent')
        blend = tree.nodes.new('ShaderNodeMixShader')
        tree.links.new(compare.outputs['Value'], blend.inputs['Fac'])
        tree.links.new(transparent.outputs['BSDF'], blend.inputs[1])
        tree.links.new(emission.outputs['Emission'], blend.inputs[2])
        surface = blend.outputs['Shader']
    tree.links.new(surface, output.inputs['Surface'])


def toonify_all(objects):
    done = set()
    for obj in objects:
        if obj.type != 'MESH' or is_helper(obj):
            continue
        for slot in obj.material_slots:
            material = slot.material
            if material is not None and material.name not in done:
                toonify(material)
                done.add(material.name)
    return done


# ----- Chuẩn hóa vị trí, cỡ, hướng -----

def evaluated_bounds(meshes):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    low = Vector((1e9, 1e9, 1e9))
    high = Vector((-1e9, -1e9, -1e9))
    for obj in meshes:
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        matrix = evaluated.matrix_world
        for vertex in mesh.vertices:
            world = matrix @ vertex.co
            for axis in range(3):
                low[axis] = min(low[axis], world[axis])
                high[axis] = max(high[axis], world[axis])
        evaluated.to_mesh_clear()
    return low, high


def top_level(objects):
    result = []
    for obj in objects:
        if obj.parent is None or obj.parent not in objects:
            result.append(obj)
    return result


def prepare(plan):
    """Nhập mô hình từ glb đầu, gom vào root (xoay hướng) và holder (cỡ, vị trí); trả về (root, armature, meshes)."""
    glbs = plan['glb']
    objects = import_glb(glbs[0])
    helpers = [obj for obj in objects if is_helper(obj)]
    for obj in helpers:
        obj.hide_render = True
        obj.hide_viewport = True
    model = [obj for obj in objects if obj not in helpers]
    # Ẩn các bộ phận không cần (hiệu ứng, đầu dự phòng, vũ khí thừa...) theo mẫu tên trong kế hoạch: "hide": ["Tornado", "^Spear"].
    import re
    for pattern in plan.get('hide', []):
        for obj in model:
            if obj.type == 'MESH' and re.search(pattern, obj.name):
                obj.hide_render = True
                obj.hide_viewport = True
    armature = None
    for obj in model:
        if obj.type == 'ARMATURE':
            armature = obj
            break
    meshes = [obj for obj in model if obj.type == 'MESH' and not obj.hide_render]

    # Hoạt ảnh từ các glb sau: nhập, lấy các action, bỏ phần mô hình thừa.
    for path in glbs[1:]:
        extra = import_glb(path)
        for obj in extra:
            if obj.type != 'ARMATURE' and obj.type != 'MESH' and obj.type != 'EMPTY':
                continue
        for obj in list(extra):
            bpy.data.objects.remove(obj, do_unlink=True)

    root = px.joint('root')
    holder = px.joint('holder', root)
    for obj in top_level(model):
        obj.parent = holder
        obj.matrix_parent_inverse = Matrix.Identity(4)
    # Cắt phần nằm dưới mặt đất của mô hình (trụ có cột chôn sâu 4 mét dưới gốc): bỏ mọi mặt có toàn bộ đỉnh thấp hơn cutBelow (mét, trước khi thu phóng).
    if plan.get('cutBelow') is not None:
        import bmesh
        limit = plan['cutBelow']
        for obj in meshes:
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            doomed = [f for f in bm.faces if any((obj.matrix_world @ v.co).z < limit for v in f.verts)]
            bmesh.ops.delete(bm, geom=doomed, context='FACES')
            bm.to_mesh(obj.data)
            bm.free()
    toonify_all(meshes)
    # Ẩn vật liệu theo mẫu tên (ví dụ lớp vỏ trong suốt của trụ): đổi bề mặt thành trong suốt hoàn toàn.
    for pattern in plan.get('hideMaterials', []):
        for mat in bpy.data.materials:
            if re.search(pattern, mat.name) and mat.use_nodes:
                tree = mat.node_tree
                tree.nodes.clear()
                out = tree.nodes.new('ShaderNodeOutputMaterial')
                clear = tree.nodes.new('ShaderNodeBsdfTransparent')
                tree.links.new(clear.outputs[0], out.inputs['Surface'])
    return root, holder, armature, meshes


def assign_action(armature, action_name):
    action = bpy.data.actions.get(action_name)
    if action is None:
        names = ', '.join(a.name for a in bpy.data.actions)
        raise SystemExit('không có action "%s"; hiện có: %s' % (action_name, names))
    if armature.animation_data is None:
        armature.animation_data_create()
    armature.animation_data.action = action
    return action


def settle(holder, meshes, height, yaw_degrees):
    """Đặt chân chạm mặt đất, tâm ngang về gốc, thu về chiều cao mong muốn (đo ở tư thế hiện tại)."""
    holder.scale = (1.0, 1.0, 1.0)
    holder.location = (0.0, 0.0, 0.0)
    holder.rotation_euler = (math.radians(PITCH), 0.0, math.radians(yaw_degrees))
    bpy.context.view_layer.update()
    low, high = evaluated_bounds(meshes)
    scale = height / max(0.001, high.z - low.z)
    centre = Vector(((low.x + high.x) * 0.5, (low.y + high.y) * 0.5, low.z))
    holder.scale = (scale, scale, scale)
    holder.location = (-centre.x * scale, -centre.y * scale, -centre.z * scale)
    bpy.context.view_layer.update()


def action_frame(action, index, count, loop):
    start, end = action.frame_range
    if count <= 1:
        return start
    if loop:
        return start + (end - start) * index / float(count)
    return start + (end - start) * index / float(count - 1)


def main():
    if '--list' in px.argv_after_dashes():
        px.reset_scene()
        paths = px.option('--glb', '').split(',')
        for path in paths:
            before = set(bpy.data.objects)
            before_actions = set(bpy.data.actions)
            objects = import_glb(path)
            print('=== %s ===' % path)
            for line in describe(objects):
                print(line)
            for action in bpy.data.actions:
                if action not in before_actions:
                    print('ACTION %s: khung %.0f..%.0f' % (action.name, action.frame_range[0], action.frame_range[1]))
            meshes = [o for o in objects if o.type == 'MESH' and not is_helper(o)]
            if meshes:
                low, high = evaluated_bounds(meshes)
                print('KÍCH THƯỚC: %.2f x %.2f x %.2f (rộng x sâu x cao)' % (high.x - low.x, high.y - low.y, high.z - low.z))
            print('ẢNH: ' + ', '.join('%s %dx%d' % (img.name, img.size[0], img.size[1]) for img in bpy.data.images))
        return

    plan_path = px.option('--plan')
    plan = json.load(open(plan_path, encoding='utf-8'))
    global PITCH
    PITCH = plan.get('pitch', 0.0)
    out_dir = px.option('--out', '.')
    os.makedirs(out_dir, exist_ok=True)
    width, height_px, pivot = plan.get('canvas', [80, 80, 14])
    dirs = [int(x) for x in px.option('--dirs', '0,1,2,3,4,5,6,7').split(',')]
    px.reset_scene()
    px.setup_render(width, height_px)
    px.setup_camera(width, height_px, pivot)
    px.setup_light()
    root, holder, armature, meshes = prepare(plan)
    only = px.option('--only', '')
    # Cỡ và vị trí chốt một lần theo tư thế đầu của hoạt ảnh đứng, để mọi khung cùng tỉ lệ và chân không trượt giữa các khung.
    first = list(plan['anims'].values())[0]
    if armature is not None:
        assign_action(armature, first['action'])
        bpy.context.scene.frame_set(int(bpy.data.actions[first['action']].frame_range[0]))
    settle(holder, meshes, plan['height'], plan.get('yaw', 0.0))
    for anim, spec in plan['anims'].items():
        if armature is not None:
            action = assign_action(armature, spec['action'])
        for index in range(spec['frames']):
            if only and only != '%s:%d' % (anim, index):
                continue
            frame = action_frame(action, index, spec['frames'], spec.get('loop', True)) if armature is not None else 1
            whole = int(math.floor(frame))
            bpy.context.scene.frame_set(whole, subframe=frame - whole)
            bpy.context.view_layer.update()
            for d in dirs:
                px.face_direction(root, d)
                px.render_png(os.path.join(out_dir, '%s_d%d_%s_%d.png' % (plan['name'], d, anim, index)))


main()
