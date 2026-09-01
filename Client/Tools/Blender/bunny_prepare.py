"""Bunny 원본(Downloads/Bunny+final.blend)을 게임용으로 정리하고 해부 치수를 잽니다.

리깅 전에 먼저 하는 일입니다 — 뼈를 어디 놓을지는 <b>실제 형태에서 재야</b> 하고,
그러려면 크기·방향·폴리곤이 먼저 정리돼 있어야 합니다.
"""

import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import chibi_rig

SOURCE = r"C:\Users\SSAFY\Downloads\Bunny+final.blend"
TARGET_HEIGHT = 1.65          # 플레이어(CharacterController height)와 동일
TRIANGLE_BUDGET = 6000        # BlackCat과 같은 기준(명세 §5)

# ── 다리 새로 만들기 ──
# 원본은 다리가 키의 9%뿐이라(0.14m/1.65m) 보폭이 이동 속도를 못 따라가 발이 미끄러집니다.
#
# 예전에는 다리 구간을 <b>세로로 늘렸는데</b>, 뭉툭한 발 덩어리가 그대로 늘어나 다리도
# 발도 아닌 형태가 됐습니다. 지금은 그 덩어리를 <b>잘라내고</b> 허벅지·종아리·발을
# 실제 지오메트리로 새로 만들어 붙입니다.
LEG_CUT_Z = 0.150             # 이 아래 원본 다리 덩어리를 잘라낸다
LEG_HIP_Z = 0.210             # 새 다리가 몸통에 물리는 높이(안쪽으로 넉넉히 넣는다)
LEG_KNEE_DROP = 0.210         # 엉덩이에서 무릎까지
LEG_ANKLE_DROP = 0.200        # 무릎에서 발목까지
# 다리의 좌우·앞뒤 위치는 상수로 정하지 않고 <b>원본이 다리를 둔 자리를 측정</b>해서
# 씁니다. 눈대중으로 옮겼더니 두 번 다 틀렸습니다 — 처음엔 꼬리 쪽으로 붙었고,
# 보정하니 이번엔 배 앞으로 튀어나왔습니다. 원본 작가가 놓은 자리가 정답입니다.
LEG_RADII = (0.095, 0.078, 0.060)   # 허벅지 / 무릎 / 발목 굵기
FOOT_SIZE = (0.135, 0.235, 0.090)   # 발 (가로, 앞뒤, 높이)

for obj in bpy.data.objects:
    bpy.data.objects.remove(obj, do_unlink=True)

with bpy.data.libraries.load(SOURCE) as (src, dst):
    dst.objects = [n for n in src.objects]
for obj in dst.objects:
    if obj is not None:
        bpy.context.collection.objects.link(obj)

mesh_objects = [o for o in bpy.data.objects if o.type == "MESH"]
print("가져온 메시:", [o.name for o in mesh_objects])
obj = mesh_objects[0]
bpy.context.view_layer.objects.active = obj
obj.select_set(True)

# Geometry Nodes 등 모디파이어를 실제 지오메트리로 굽습니다.
bpy.ops.object.convert(target="MESH")
obj = bpy.context.view_layer.objects.active
print(f"모디파이어 적용 후 삼각형 {sum(len(p.vertices)-2 for p in obj.data.polygons):,}")

# 정면을 −Y로 맞춥니다(BlackCat과 같은 규약). 원본은 −X를 봅니다.
obj.data.transform(Matrix.Rotation(math.radians(90), 4, "Z"))

# 크기 정규화 + 피벗을 발바닥 중앙으로
co = [v.co for v in obj.data.vertices]
lo = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
hi = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
scale = TARGET_HEIGHT / (hi.z - lo.z)
obj.data.transform(Matrix.Diagonal(Vector((scale, scale, scale, 1.0))))
co = [v.co for v in obj.data.vertices]
lo = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
hi = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))

# 좌우 중심을 <b>몸통</b>에서 잡습니다. 전체 bbox로 잡으면 귀가 비대칭이라 몸이 치우치고,
# 그 상태로 리깅하면 좌우 본이 살에서 어긋납니다(실측 0.038m 치우쳐 있었습니다).
body = [c for c in co if 0.10 * (hi.z - lo.z) < c.z - lo.z < 0.32 * (hi.z - lo.z)]
body_x = (min(c.x for c in body) + max(c.x for c in body)) / 2.0 if body else (lo.x + hi.x) / 2.0
body_y = (min(c.y for c in body) + max(c.y for c in body)) / 2.0 if body else (lo.y + hi.y) / 2.0
print(f"좌우 중심: 전체 bbox {(lo.x+hi.x)/2:+.4f} → 몸통 기준 {body_x:+.4f}")

obj.data.transform(Matrix.Translation(Vector((-body_x, -body_y, -lo.z))))
obj.location = (0, 0, 0)

# 잘라내기 <b>전에</b> 원본 다리 덩어리의 중심을 잽니다.
# 다리(세로 기둥)와 발(앞으로 뻗은 덩어리)은 <b>앞뒤 위치가 다릅니다.</b>
# 원본을 재보면 몸통은 y≈0에 가운데 있고 발만 y≈−0.14로 앞에 나와 있습니다.
# 둘을 같은 자리에 두면(제가 두 번 그랬습니다) 다리가 배 앞으로 튀어나오거나
# 꼬리 쪽으로 밀립니다. 다리는 <b>몸 아래</b>, 발만 앞으로 둡니다.
# 재는 구간이 <b>새 엉덩이 높이</b>와 맞아야 합니다. 자르는 높이 기준으로 잡았더니
# 가랑이 근처(앞으로 치우친 부분)가 섞여 무게중심이 앞으로 끌려갔습니다.
torso = [v.co for v in obj.data.vertices
         if LEG_HIP_Z + 0.02 <= v.co.z < LEG_HIP_Z + 0.10]
feet = [v.co for v in obj.data.vertices if v.co.z < LEG_CUT_Z]
side = [c for c in feet if c.x > 0.02]

LEG_SIDE_X = sum(c.x for c in side) / len(side) if side else 0.132
# bbox 중앙이 아니라 <b>무게중심</b>을 씁니다. 꼬리가 뒤로 튀어나와 bbox를 늘리는 바람에
# 중앙으로 잡으면 다리가 몸통 살보다 4.8cm 뒤에 붙었습니다.
LEG_ATTACH_Y = (sum(c.y for c in torso) / len(torso)) if torso else 0.0
FOOT_CENTER_Y = (sum(c.y for c in feet) / len(feet)) if feet else -0.13
print(f"원본 실측: 다리 x=±{LEG_SIDE_X:.4f}  다리 앞뒤(몸통 중앙) y={LEG_ATTACH_Y:+.4f}  "
      f"발 앞뒤 y={FOOT_CENTER_Y:+.4f}")

# ── 원본 다리 덩어리를 잘라내고 진짜 다리를 만들어 붙입니다 ──
#
# 새로 만든 지오메트리는 재질이 없어서 그대로 두면 <b>하얗게</b> 나옵니다. 몸통에서 가장
# 넓게 쓰인 재질을 찾아 물려줍니다 — 원본이 재질을 5개 쓰고 있어 아무거나 고르면
# 귀 안쪽 분홍색 같은 게 다리에 칠해집니다.
usage = {}
for polygon in obj.data.polygons:
    center_z = sum(obj.data.vertices[i].co.z for i in polygon.vertices) / len(polygon.vertices)
    if 0.20 < center_z < 0.55:                       # 몸통 높이 구간
        usage[polygon.material_index] = usage.get(polygon.material_index, 0) + polygon.area
body_material_index = max(usage, key=usage.get) if usage else 0
body_material = (obj.data.materials[body_material_index]
                 if body_material_index < len(obj.data.materials) else None)
print(f"몸통 재질: 슬롯 {body_material_index} "
      f"({body_material.name if body_material else '없음'})")

chibi_rig.cut_below(obj, LEG_CUT_Z)

knee_z = LEG_HIP_Z - LEG_KNEE_DROP
ankle_z = knee_z - LEG_ANKLE_DROP
parts = []
for side in (1, -1):
    x = side * LEG_SIDE_X
    # 허벅지 → 무릎 → 발목. 무릎에서 살짝 앞으로 나가야 다리가 곧은 막대로 안 보입니다.
    fy = LEG_ATTACH_Y
    parts.append(chibi_rig.tapered_tube(
        f"Leg_{'L' if side > 0 else 'R'}",
        [(x, fy + 0.010, LEG_HIP_Z), (x, fy - 0.006, knee_z), (x, fy, ankle_z)],
        list(LEG_RADII), segments=10))
    # 발만 앞으로 나옵니다(발목이 뒤꿈치 쪽에 오도록).
    parts.append(chibi_rig.rounded_box(
        f"Foot_{'L' if side > 0 else 'R'}", FOOT_SIZE,
        (x, FOOT_CENTER_Y, ankle_z - FOOT_SIZE[2] * 0.30)))

for part in parts:
    if body_material is not None:
        part.data.materials.append(body_material)
    for polygon in part.data.polygons:
        polygon.use_smooth = True

obj = chibi_rig.join_into(obj, parts)
obj.name = "Bunny"
for polygon in obj.data.polygons:
    polygon.use_smooth = True

# 다리가 아래로 자라 키가 커졌으니 균등 축소로 1.65m에 맞춥니다(형태 왜곡 없음).
co = [v.co for v in obj.data.vertices]
low_z = min(c.z for c in co)
shrink = TARGET_HEIGHT / (max(c.z for c in co) - low_z)
obj.data.transform(Matrix.Diagonal(Vector((shrink, shrink, shrink, 1.0))))
co = [v.co for v in obj.data.vertices]
obj.data.transform(Matrix.Translation(Vector((0, 0, -min(c.z for c in co)))))

def to_final(z):
    """다리 만들기 전 좌표 → 최종(1.65m, 바닥 0) 좌표. 본도 같은 식을 써야 합니다."""
    return (z - low_z) * shrink

leg_length = (LEG_HIP_Z - (ankle_z - FOOT_SIZE[2] * 0.30 - FOOT_SIZE[2] * 0.5)) * shrink
print(f"다리 새로 만듦: 무릎 z={knee_z:.3f} 발목 z={ankle_z:.3f} → 균등 축소 {shrink:.4f}")
print(f"  다리 길이 {leg_length:.3f}m (키의 {100*leg_length/TARGET_HEIGHT:.0f}%)")

# 리깅이 같은 좌표를 쓰도록 <b>최종 공간</b> 값으로 남깁니다. 수치를 두 파일에 두 번
# 적으면 반드시 어긋나므로, 여기서 계산한 것만 넘깁니다.
obj["leg_hip_z"] = to_final(LEG_HIP_Z)
obj["leg_knee_z"] = to_final(knee_z)
obj["leg_ankle_z"] = to_final(ankle_z)
obj["leg_toe_z"] = to_final(ankle_z - FOOT_SIZE[2] * 0.55)
obj["leg_toe_y"] = (FOOT_CENTER_Y + FOOT_SIZE[1] * 0.30) * shrink
obj["leg_y_hip"] = (LEG_ATTACH_Y + 0.010) * shrink
obj["leg_y_knee"] = (LEG_ATTACH_Y - 0.006) * shrink
obj["leg_y_ankle"] = LEG_ATTACH_Y * shrink
obj["leg_side_x"] = LEG_SIDE_X * shrink
obj["leg_shrink"] = shrink
obj["leg_low_z"] = low_z

# 폴리곤 예산에 맞춰 줄입니다.
tris = sum(len(p.vertices)-2 for p in obj.data.polygons)
if tris > TRIANGLE_BUDGET:
    dec = obj.modifiers.new("Decimate", "DECIMATE")
    dec.ratio = TRIANGLE_BUDGET / tris
    bpy.ops.object.modifier_apply(modifier=dec.name)
    print(f"데시메이트 {tris:,} → {sum(len(p.vertices)-2 for p in obj.data.polygons):,}")

for p in obj.data.polygons:
    p.use_smooth = True
obj.name = "Bunny"

# ---- 해부 치수 측정 ----
# 높이별로 잘라 가로폭을 재면 목(가장 좁은 곳), 다리 갈라지는 곳을 찾을 수 있습니다.
co = [v.co for v in obj.data.vertices]
H = max(c.z for c in co)
print(f"\n정규화 후: 키 {H:.3f}m  폭 {max(c.x for c in co)-min(c.x for c in co):.3f}  "
      f"깊이 {max(c.y for c in co)-min(c.y for c in co):.3f}")
print("\n높이별 가로폭 / 앞뒤깊이 / 좌우로 갈라진 덩어리 수:")
SLICES = 40
for i in range(SLICES):
    z0, z1 = H * i / SLICES, H * (i + 1) / SLICES
    band = [c for c in co if z0 <= c.z < z1]
    if not band:
        continue
    xs = sorted(c.x for c in band)
    width = xs[-1] - xs[0]
    depth = max(c.y for c in band) - min(c.y for c in band)
    # x축으로 큰 빈틈이 있으면 다리/팔처럼 갈라진 것
    gaps = sum(1 for a, b in zip(xs, xs[1:]) if b - a > width * 0.15)
    print(f"  z {z0:.3f}~{z1:.3f} ({100*z0/H:4.0f}%)  폭 {width:.3f}  깊이 {depth:.3f}  덩어리 {gaps+1}")

bpy.ops.wm.save_as_mainfile(filepath=os.path.normpath(os.path.join(
    os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Bunny", "bunny_prepared.blend")))
print("\n저장 완료")
