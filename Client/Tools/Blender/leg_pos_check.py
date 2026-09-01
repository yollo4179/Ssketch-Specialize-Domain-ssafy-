import bpy, os
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.open_mainfile(filepath=os.path.normpath(
    os.path.join(HERE, "..", "..", "Art", "Bunny", "bunny_prepared.blend")))
obj = bpy.data.objects["Bunny"]
co = [v.co for v in obj.data.vertices]
hip = obj["leg_hip_z"]; ankle = obj["leg_ankle_z"]
y_hip = obj["leg_y_hip"]; toe_y = obj["leg_toe_y"]

print(f"다리 본 앞뒤: 엉덩이 y={y_hip:+.4f}  발끝 y={toe_y:+.4f}   (−가 앞)")
print()
print("몸통 높이별 앞뒤 — bbox 중앙 vs 무게중심 (꼬리가 bbox를 뒤로 늘립니다)")
for z0 in (hip, hip + 0.06, hip + 0.12, hip + 0.18):
    band = [c for c in co if z0 <= c.z < z0 + 0.06]
    if not band: continue
    ys = [c.y for c in band]
    mid = (min(ys) + max(ys)) / 2.0
    cen = sum(ys) / len(ys)
    print(f"  z {z0:.2f}~{z0+0.06:.2f}  bbox중앙 {mid:+.3f}   무게중심 {cen:+.3f}   "
          f"다리와의 차 {y_hip - cen:+.3f}")
