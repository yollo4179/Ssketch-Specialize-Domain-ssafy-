import bpy, os, sys
from mathutils import Matrix, Vector

SOURCE = r"C:\Users\SSAFY\Downloads\Bunny+final.blend"
for o in bpy.data.objects: bpy.data.objects.remove(o, do_unlink=True)
with bpy.data.libraries.load(SOURCE) as (src, dst):
    dst.objects = [n for n in src.objects]
for o in dst.objects:
    if o: bpy.context.collection.objects.link(o)
obj = [o for o in bpy.data.objects if o.type == "MESH"][0]
bpy.context.view_layer.objects.active = obj; obj.select_set(True)
bpy.ops.object.convert(target="MESH"); obj = bpy.context.view_layer.objects.active
obj.data.transform(Matrix.Rotation(3.14159265/2, 4, "Z"))          # 정면 −Y
co = [v.co for v in obj.data.vertices]
lo = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
hi = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
scale = 1.65 / (hi.z - lo.z)
obj.data.transform(Matrix.Diagonal(Vector((scale, scale, scale, 1.0))))
co = [v.co for v in obj.data.vertices]
lo = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
hi = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
body = [c for c in co if 0.10*(hi.z-lo.z) < c.z-lo.z < 0.32*(hi.z-lo.z)]
bx = (min(c.x for c in body)+max(c.x for c in body))/2
by = (min(c.y for c in body)+max(c.y for c in body))/2
obj.data.transform(Matrix.Translation(Vector((-bx, -by, -lo.z))))
co = [v.co for v in obj.data.vertices]

print("원본(정규화 후) 높이별 앞뒤(y) 분포.  −y가 앞(정면), +y가 뒤(꼬리)")
print(f"{'z 구간':>14} {'y 최소(앞)':>10} {'y 최대(뒤)':>10} {'y 중앙':>9} {'무게중심':>9}")
for z0 in (0.02, 0.06, 0.10, 0.14, 0.18, 0.22, 0.26, 0.30, 0.36, 0.42, 0.48):
    band = [c for c in co if z0 <= c.z < z0 + 0.04]
    if not band: continue
    ys = [c.y for c in band]
    print(f"  {z0:.2f}~{z0+0.04:.2f}   {min(ys):+10.3f} {max(ys):+10.3f} "
          f"{(min(ys)+max(ys))/2:+9.3f} {sum(ys)/len(ys):+9.3f}")
