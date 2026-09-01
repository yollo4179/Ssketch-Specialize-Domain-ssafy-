import bpy, os
from mathutils import Vector

path = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),
                                     "..", "..", "Art", "Bunny", "bunny_prepared.blend"))
bpy.ops.wm.open_mainfile(filepath=path)
obj = bpy.data.objects["Bunny"]
co = [v.co for v in obj.data.vertices]
H = max(c.z for c in co)

def bands(z0, z1, label):
    """구간을 x로 훑어 덩어리(다리·팔)의 좌우 위치를 찾습니다."""
    band = [c for c in co if z0 <= c.z < z1]
    if not band:
        print(f"{label}: 없음"); return
    xs = sorted(c.x for c in band)
    # x축 히스토그램에서 빈 구간 찾기
    clusters, start, prev = [], xs[0], xs[0]
    for x in xs[1:]:
        if x - prev > 0.030:
            clusters.append((start, prev)); start = x
        prev = x
    clusters.append((start, prev))
    desc = "  ".join(f"[{a:+.3f}~{b:+.3f}]" for a, b in clusters)
    ys = [c.y for c in band]
    print(f"{label} (z {z0:.2f}~{z1:.2f}): 덩어리 {len(clusters)}  {desc}  y {min(ys):+.3f}~{max(ys):+.3f}")

print(f"키 {H:.3f}m\n")
print("=== 다리 (아래에서) ===")
for z in (0.02, 0.06, 0.10, 0.14, 0.18, 0.22, 0.26, 0.30):
    bands(z, z + 0.04, f"  z{z:.2f}")
print("\n=== 팔·몸통 ===")
for z in (0.30, 0.34, 0.38, 0.42, 0.46, 0.50):
    bands(z, z + 0.04, f"  z{z:.2f}")
print("\n=== 귀 ===")
for z in (1.15, 1.30, 1.45, 1.60):
    bands(z, z + 0.05, f"  z{z:.2f}")
