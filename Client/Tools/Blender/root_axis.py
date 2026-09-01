import bpy, os, sys
sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import chibi_rig, bunny_build
from mathutils import Vector

bpy.ops.wm.open_mainfile(filepath=bunny_build.PREPARED)
mesh = bpy.data.objects["Bunny"]
shrink = mesh["leg_shrink"]; low_z = mesh["leg_low_z"]
to_final = lambda z: (z - low_z) * shrink
upper = [(n, (h[0]*shrink, h[1]*shrink, to_final(h[2])),
             (t[0]*shrink, t[1]*shrink, to_final(t[2])), p)
         for n, h, t, p in bunny_build.BONES
         if not n.startswith(("thigh_", "shin_", "foot_"))]
legs, hip_z, toe_z = bunny_build.leg_bones(mesh)
rig = chibi_rig.build_armature(upper + legs, name="T")

foot = rig.pose.bones["foot_L"]
root = rig.pose.bones["root"]
base = (rig.matrix_world @ foot.head).z
print(f"기준 발목 z = {base:.4f}")
for axis, name in ((0,"X"), (1,"Y"), (2,"Z")):
    for bone in rig.pose.bones:
        bone.location = (0,0,0)
    loc = [0.0, 0.0, 0.0]; loc[axis] = -0.100
    root.location = loc
    bpy.context.view_layer.update()
    z = (rig.matrix_world @ foot.head).z
    print(f"  root.location.{name} = -0.100 → 발목 z {z:.4f}  (변화 {z-base:+.4f})")
