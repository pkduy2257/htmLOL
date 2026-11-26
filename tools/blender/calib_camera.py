# Kiểm tra camera: đặt vài cột đánh dấu tại gốc và quanh gốc để đo vị trí điểm ảnh của chúng trong khung kết xuất.
import math
import os
import sys
import bpy
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pixlib as px

out = px.option('--out', '.')
W, H, P = 80, 80, 14
px.reset_scene()
px.setup_render(W, H)
px.setup_camera(W, H, P)
px.setup_light()
red = px.flat_material('red', '#ff0000')
green = px.flat_material('green', '#00ff00')
blue = px.flat_material('blue', '#0000ff')
white = px.flat_material('white', '#ffffff')
def marker(name, material, loc, size=0.1):
    bm = px.bm_sphere(size, size, size, segments=6, rings=4, cx=loc[0], cy=loc[1], cz=loc[2])
    px.new_object(name, bm, material)
marker('origin', red, (0, 0, 0))
marker('x1', green, (1.0, 0, 0))
marker('y1', blue, (0, 1.0, 0))
marker('z1', white, (0, 0, 1.0))
marker('z3', white, (0, 0, 3.0))
px.render_png(os.path.join(out, 'calib.png'))
