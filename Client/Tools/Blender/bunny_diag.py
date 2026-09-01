import bpy, math, os, sys
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import chibi_rig
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.open_mainfile(filepath=os.path.normpath(
    os.path.join(HERE, "..", "..", "Art", "Bunny", "bunny_prepared.blend")))

mesh = bpy.data.objects["Bunny"]
print("메시 transform: loc", tuple(round(v,4) for v in mesh.location),
      " rot", tuple(round(math.degrees(v),2) for v in mesh.rotation_euler),
      " scale", tuple(round(v,4) for v in mesh.scale))
co = [v.co for v in mesh.data.vertices]
print(f"로컬 좌표 범위: x {min(c.x for c in co):+.3f}~{max(c.x for c in co):+.3f}  "
      f"y {min(c.y for c in co):+.3f}~{max(c.y for c in co):+.3f}  "
      f"z {min(c.z for c in co):+.3f}~{max(c.z for c in co):+.3f}")
wc = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
print(f"월드 좌표 범위: x {min(c.x for c in wc):+.3f}~{max(c.x for c in wc):+.3f}  "
      f"y {min(c.y for c in wc):+.3f}~{max(c.y for c in wc):+.3f}  "
      f"z {min(c.z for c in wc):+.3f}~{max(c.z for c in wc):+.3f}")

import bunny_build
rig = chibi_rig.build_armature(bunny_build.BONES, name="BunnyRig")
chibi_rig.bind_weights(mesh, rig, bunny_build.BONES,
                       rigid_above_z=bunny_build.HEAD_RIGID_Z,
                       leg_top_z=bunny_build.LEG_TOP_Z)

# 정지 포즈(액션 없음)로 렌더 — 여기서 깨지면 애니메이션이 아니라 결합 문제다
OUT = r"C:\Users\SSAFY\AppData\Local\Temp\claude\C--Users-SSAFY-specialized-project\e51530df-e351-4d0f-a081-753924a8ec1a\scratchpad\bunny"
ld = bpy.data.lights.new("K","AREA"); ld.energy=400; ld.size=4
lt = bpy.data.objects.new("K", ld); lt.location=(2.4,-3.2,3.4)
lt.rotation_euler=(math.radians(48),0,math.radians(38)); bpy.context.collection.objects.link(lt)
w = bpy.data.worlds.new("W"); w.use_nodes=True
next(n for n in w.node_tree.nodes if n.type=="BACKGROUND").inputs[0].default_value=(0.22,0.22,0.22,1)
bpy.context.scene.world = w
cd = bpy.data.cameras.new("C"); cd.lens=70
cam = bpy.data.objects.new("C", cd); bpy.context.collection.objects.link(cam)
bpy.context.scene.camera = cam
sc = bpy.context.scene; sc.render.engine="BLENDER_EEVEE"
sc.render.resolution_x=sc.render.resolution_y=640
t=Vector((0,0,0.80)); a=math.radians(38)
cam.location=(t.x+3.6*math.sin(a), t.y-3.6*math.cos(a), t.z+0.35)
cam.rotation_euler=(t-Vector(cam.location)).to_track_quat("-Z","Y").to_euler()
sc.render.filepath=os.path.join(OUT,"bind_pose.png")
bpy.ops.render.render(write_still=True)
print("정지 포즈 렌더:", sc.render.filepath)
