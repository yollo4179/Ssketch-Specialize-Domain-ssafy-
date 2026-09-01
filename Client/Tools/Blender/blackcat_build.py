"""BlackCat 모델 빌드 스크립트.

`ProjectDocs/Design/BLACKCAT_MODELING.md`의 명세를 그대로 옮긴 것입니다.
이 파일이 원본이고 .blend / .fbx는 산출물입니다 — 형태를 고칠 일이 생기면 여기 수치를
고쳐 다시 굽습니다. 그래야 "어떤 치수가 왜 그런지"가 코드에 남습니다.

사용법:
    blender --background --python blackcat_build.py -- --stage 9
    blender --background --python blackcat_build.py -- --stage 9 --render <출력폴더>

좌표 규약(Blender 기준):
    +Z = 위, −Y = 캐릭터가 바라보는 정면, +X = 캐릭터의 왼쪽(화면 오른쪽)
    전체 높이 1.0 유닛 = 발바닥 z=0 → 귀 끝 z=1.0
    (Unity로 내보낼 때 +Z 정면 / +Y 업으로 변환합니다. 명세 §8)
"""

import bpy
import bmesh
import math
import os
import sys
from mathutils import Vector, Matrix

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import chibi_rig

# ---------------------------------------------------------------- 명세 수치
#
# 명세 §2의 측정 결과입니다. 정수리 0% → 발바닥 100%를 z로 뒤집어 적습니다.

TOTAL_HEIGHT = 1.0          # 모델링 작업 단위(명세 §2). 비율을 먼저 고정합니다.

# 실제 반출 크기입니다. 플레이어(UnityChanPlayer)의 CharacterController가 height 1.65라
# 같은 키로 맞춥니다 — 플레이어블 캐릭터로 쓸 것이므로 사람 크기여야 합니다.
EXPORT_HEIGHT = 1.65

# ── 다리 늘리기 ──
# 원본 비율(레퍼런스 피규어)은 다리가 키의 9%뿐이라 보폭이 이동 속도를 못 따라가고
# 발이 미끄러집니다. 머리·몸통 형태는 건드리지 않고 <b>다리 구간만</b> 늘린 뒤 전체를
# 균등 축소합니다 — 세로로 압축하면 머리가 찌그러지므로, 늘려서 커진 키를 균등
# 스케일로 되돌려 "머리 모양은 그대로, 전체 대비 비율만 작게" 만듭니다.
#
# 명세(BLACKCAT_MODELING.md §4)는 형태 왜곡을 금지하지만, 그건 <b>정지 모델을 레퍼런스와
# 맞추는</b> 규칙입니다. 여기서는 조종 가능한 캐릭터로 쓰려고 의도적으로 비율을 바꿉니다.
LEG_STRETCH_TOP = 0.220        # 반출 크기(1.65m) 기준, 이 아래가 다리 구간
# 1.0 = 끔(레퍼런스 비율 유지). 늘리면 미끄러짐은 줄지만 명세 §4의 형태 규칙에서 벗어납니다.
LEG_STRETCH_FACTOR = 1.0

EAR_TIP_Z = 1.000          # 0%   귀 끝
HEAD_TOP_Z = 0.840         # 16%  머리통 최상단 — 명세 §6 검증에서 귀가 길어(24.1% vs
                           #      레퍼런스 17.7%) 전체 높이를 부풀리고 있어 올렸다
NECK_Z = 0.340             # 66%  목 — 세 시점에서 63~68%로 일치한 값
GROUND_Z = 0.000           # 100% 발바닥

# 머리: 가로 > 세로 > 깊이 (명세 §3.1, §4-5). 구가 아니다.
HEAD_WIDTH = TOTAL_HEIGHT * 0.635      # 명세 §2 측정값
HEAD_BOTTOM_Z = 0.340
HEAD_HEIGHT = HEAD_TOP_Z - HEAD_BOTTOM_Z
HEAD_CENTER_Z = (HEAD_TOP_Z + HEAD_BOTTOM_Z) / 2.0
# 깊이는 정측면 도면이 없어 추론값이다(명세 §9). §6 렌더 비교에서 가장 먼저 조정될 값.
HEAD_DEPTH = 0.482

# 몸통: 머리에 비해 아주 작은 서양배 (명세 §3.5)
BODY_TOP_Z = NECK_Z
BODY_BOTTOM_Z = 0.105
BODY_WIDTH = 0.235
BODY_DEPTH = 0.215

MATERIAL_BODY = "BlackCat_Body"
MATERIAL_EYE_WHITE = "BlackCat_EyeWhite"

SUBSURF_LEVELS = 2


# ------------------------------------------------------------------- 기반

def clear_scene():
    """빈 씬에서 시작합니다. 스크립트를 여러 번 돌려도 같은 결과가 나와야 합니다."""
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for collection in (bpy.data.meshes, bpy.data.materials, bpy.data.curves,
                       bpy.data.objects, bpy.data.cameras, bpy.data.lights):
        for item in list(collection):
            collection.remove(item)


def make_material(name, base_color, roughness):
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    # 노드를 이름으로 찾으면 Blender 버전·언어에 따라 깨집니다(5.1에서 실제로 KeyError).
    bsdf = next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Roughness"].default_value = roughness
    return material


def build_materials():
    """명세 §7. 레퍼런스 실측 밝기 하위 1%가 0.024~0.035(선형)이라 완전한 검정이 아닙니다 —
    0으로 두면 형태가 안 읽힙니다. 머리 위 하이라이트가 뚜렷하므로 매트도 아닙니다."""
    make_material(MATERIAL_BODY, (0.025, 0.025, 0.027), 0.35)
    make_material(MATERIAL_EYE_WHITE, (0.78, 0.78, 0.76), 0.40)


def assign(obj, material_name):
    obj.data.materials.append(bpy.data.materials[material_name])


def add_subsurf(obj, levels=1):
    """명세 §5: 레퍼런스가 매끄러운 곡면이라 저폴리 각진 메시로는 실루엣이 안 나옵니다."""
    modifier = obj.modifiers.new("Subdivision", "SUBSURF")
    modifier.levels = levels
    modifier.render_levels = levels
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    return modifier


def evaluated_bounds(obj):
    """모디파이어까지 적용된 <b>실제</b> 크기입니다. 케이지 크기가 아니라 이 값이
    화면에 보이는 형태이므로, 명세와 비교할 때는 반드시 이쪽을 씁니다."""
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = obj.evaluated_get(depsgraph)
    mesh = evaluated.to_mesh()
    if not mesh.vertices:
        evaluated.to_mesh_clear()
        return Vector((0, 0, 0)), Vector((0, 0, 0))
    coords = [obj.matrix_world @ v.co for v in mesh.vertices]
    lo = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
    hi = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
    evaluated.to_mesh_clear()
    return lo, hi


def fit_to_size(obj, target_size, target_center, axes=(0, 1, 2)):
    """
    서브디비전(Catmull-Clark)은 정점을 안쪽으로 당겨서 결과를 약 10% 줄입니다. 케이지를
    명세 치수로 만들면 <b>화면에 보이는 형태가 명세보다 작아집니다</b> — 실제로 머리 폭이
    0.635 대신 0.574로 나왔습니다.

    그래서 케이지가 아니라 <b>결과</b>가 명세와 맞도록 되맞춥니다. 명세 §4-3이 금지하는
    "비균등 스케일로 형태를 만들기"와는 다릅니다. 여기서 만들려는 형태(세 축이 정해진
    타원체)는 그대로 두고, 수축분만 되돌리는 보정입니다.
    """
    for _ in range(4):                       # 보정 자체도 미세하게 어긋나므로 몇 번 조인다
        lo, hi = evaluated_bounds(obj)
        size = hi - lo
        factors = [1.0, 1.0, 1.0]
        done = True
        for axis in axes:
            if size[axis] < 1e-6 or target_size[axis] <= 0:
                continue
            factors[axis] = target_size[axis] / size[axis]
            if abs(factors[axis] - 1.0) > 0.002:
                done = False
        pivot = (lo + hi) / 2.0
        matrix = (Matrix.Translation(pivot)
                  @ Matrix.Diagonal(Vector(factors)).to_4x4()
                  @ Matrix.Translation(-pivot))
        obj.data.transform(obj.matrix_world.inverted() @ matrix @ obj.matrix_world)
        if done:
            break

    lo, hi = evaluated_bounds(obj)
    center = (lo + hi) / 2.0
    offset = Vector(target_center) - center
    obj.location = obj.location + offset


def new_mesh_object(name, verts, faces, material=MATERIAL_BODY, subsurf=True):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    if subsurf:
        add_subsurf(obj)
    assign(obj, material)
    return obj


def rounded_box(name, size, location, cuts=1, material=MATERIAL_BODY):
    """서브디비전으로 둥글려지는 상자입니다. 부위 대부분이 "모서리가 완전히 죽은 덩어리"라
    이 하나로 머리·몸통·발을 다 만듭니다."""
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    obj = bpy.context.active_object
    obj.name = name
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    bmesh.ops.subdivide_edges(mesh, edges=mesh.edges[:], cuts=cuts, use_grid_fill=True)
    mesh.to_mesh(obj.data)
    mesh.free()
    obj.data.transform(Matrix.Diagonal(Vector(size)).to_4x4())
    add_subsurf(obj)
    assign(obj, material)
    return obj


def ellipsoid(name, size, location, cuts=3, material=MATERIAL_BODY, levels=1):
    """큐브를 구면 투영해 만든 타원체입니다.

    UV 구를 안 쓰는 이유: 극점에 정점이 몰려서 나중에 눈·귀를 심을 때 토폴로지가
    지저분해집니다. 사각형 면만으로 이루어진 큐브 기반이 서브디비전 결과를 예측
    가능하게 만듭니다(명세 §5).
    """
    bpy.ops.mesh.primitive_cube_add(size=2.0, location=location)
    obj = bpy.context.active_object
    obj.name = name
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    bmesh.ops.subdivide_edges(mesh, edges=mesh.edges[:], cuts=cuts, use_grid_fill=True)
    for vert in mesh.verts:
        direction = vert.co.normalized()
        vert.co = Vector((direction.x * size[0] / 2.0,
                          direction.y * size[1] / 2.0,
                          direction.z * size[2] / 2.0))
    mesh.to_mesh(obj.data)
    mesh.free()
    add_subsurf(obj, levels)
    assign(obj, material)
    return obj


def tapered_tube(name, points, radii, segments=8, material=MATERIAL_BODY):
    """중심선을 따라가며 굵기가 변하는 관입니다. 팔과 꼬리처럼 "굵다가 가늘어지며 휘는"
    부위에 씁니다 — 이런 형태를 상자로 만들면 휘는 부분에서 단면이 찌그러집니다."""
    verts, faces = [], []
    count = len(points)
    for i in range(count):
        center = Vector(points[i])
        # 진행 방향을 잡아 그에 수직인 단면을 만든다.
        if i == 0:
            forward = (Vector(points[1]) - center)
        elif i == count - 1:
            forward = (center - Vector(points[-2]))
        else:
            forward = (Vector(points[i + 1]) - Vector(points[i - 1]))
        forward.normalize()
        helper = Vector((1, 0, 0)) if abs(forward.x) < 0.9 else Vector((0, 0, 1))
        right = forward.cross(helper).normalized()
        up = right.cross(forward).normalized()
        for s in range(segments):
            angle = 2.0 * math.pi * s / segments
            offset = (right * math.cos(angle) + up * math.sin(angle)) * radii[i]
            verts.append(center + offset)

    for i in range(count - 1):
        for s in range(segments):
            a = i * segments + s
            b = i * segments + (s + 1) % segments
            faces.append([a, b, b + segments, a + segments])

    # 양 끝을 막는다(열린 메시는 서브디비전에서 얇아지고 그림자가 샌다).
    faces.append(list(range(segments))[::-1])
    faces.append(list(range((count - 1) * segments, count * segments)))
    return new_mesh_object(name, verts, faces, material)


def bake_transform(obj):
    """오브젝트의 위치·회전을 메시 데이터에 굽고 트랜스폼을 초기화합니다.

    미러 모디파이어는 <b>오브젝트 원점</b>을 기준으로 뒤집습니다. 원점이 x=0이 아니면
    반대쪽에 생기는 대신 제자리에 겹쳐서, 미러를 걸었는데 아무 일도 안 일어난 것처럼
    보입니다(실제로 발·눈·동공이 그랬습니다). 굽고 나면 원점이 월드 원점이 됩니다.
    """
    obj.data.transform(obj.matrix_world)
    obj.matrix_world = Matrix.Identity(4)
    return obj


def mirror_x(obj):
    """명세 §4-4: 좌우 대칭은 미러 모디파이어로 강제합니다. 레퍼런스의 좌우 미세한 차이는
    원본의 오차이지 재현 대상이 아닙니다(꼬리만 예외 — §3.8)."""
    bake_transform(obj)
    modifier = obj.modifiers.new("Mirror", "MIRROR")
    modifier.use_axis = (True, False, False)
    # 미러는 서브디비전보다 먼저 와야 접합부가 매끄럽습니다.
    obj.modifiers.move(len(obj.modifiers) - 1, 0)
    return modifier


# ------------------------------------------------------------- 단계 1: 머리

def muzzle_bulge(x, z):
    """주둥이는 별도 덩어리가 아니라 표면의 완만한 융기입니다(명세 §3.1).

    머리와 눈이 <b>같은 식</b>을 써야 합니다. 눈을 얹을 때 이 융기를 빼먹었더니
    융기가 눈을 뚫고 나와 흰자 아래가 V자로 파였습니다.
    """
    band = math.exp(-((z - 0.452) / 0.055) ** 2)     # 눈 아래 코 높이에만
    narrow = math.exp(-(x / 0.075) ** 2)             # 정중앙 부근만
    return 0.030 * band * narrow


def build_head():
    """가로로 넓은 회전타원체(명세 §3.1)."""
    head = ellipsoid("Head", (HEAD_WIDTH, HEAD_DEPTH, HEAD_HEIGHT),
                     (0, 0, HEAD_CENTER_Z), cuts=2, levels=2)

    # 주둥이: 눈 아래 높이에서 앞쪽(−Y)으로 살짝 부풀린다.
    for vert in head.data.vertices:
        forwardness = max(0.0, -vert.co.y / (HEAD_DEPTH / 2.0))
        vert.co.y -= muzzle_bulge(vert.co.x, vert.co.z + HEAD_CENTER_Z) * forwardness

    fit_to_size(head,
                (HEAD_WIDTH, HEAD_DEPTH, HEAD_HEIGHT),
                (0, 0, HEAD_CENTER_Z),
                axes=(0, 2))       # 깊이는 주둥이 때문에 늘어난 것이라 되맞추지 않는다

    return head


# --------------------------------------------------------------- 단계 2: 귀

def build_ears():
    """두께가 있는 삼각 쐐기입니다(명세 §3.2). 평면이 아닙니다 — 레퍼런스에서 귀 뒷면이
    보입니다. 머리 위에 얹는 게 아니라 머리 안에서 솟아 나오도록 밑동을 머리 안에 묻습니다."""
    base_z = 0.660          # 밑동은 머리 안쪽 (얹는 게 아니라 솟아 나온다)
    tip_z = EAR_TIP_Z
    half_base = 0.150       # 밑동 반폭 — 좁으면 귀가 아니라 뿔로 보인다
    thickness = 0.200       # 명세 §3.2: 판이 아니라 쐐기 — 얇으면 옆에서 더듬이로 보인다
    lean_back = 0.050       # 측면에서 뒤로 눕는 양
    spread = 0.168          # 정면에서 바깥으로 벌어지는 중심

    verts = [
        # 밑동 사각형 (앞/뒤 × 안/바깥)
        Vector((spread - half_base, -thickness / 2, base_z)),
        Vector((spread + half_base, -thickness / 2, base_z)),
        Vector((spread + half_base, thickness / 2, base_z)),
        Vector((spread - half_base, thickness / 2, base_z)),
        # 끝은 뾰족하지 않고 살짝 둥글게 마감(명세 §3.2) → 점이 아니라 짧은 모서리
        Vector((spread + 0.060, -thickness * 0.34 + lean_back, tip_z)),
        Vector((spread + 0.098, -thickness * 0.34 + lean_back, tip_z)),
        Vector((spread + 0.098, thickness * 0.34 + lean_back, tip_z)),
        Vector((spread + 0.060, thickness * 0.34 + lean_back, tip_z)),
    ]
    faces = [[0, 1, 2, 3], [4, 7, 6, 5],
             [0, 4, 5, 1], [1, 5, 6, 2], [2, 6, 7, 3], [3, 7, 4, 0]]

    ear = new_mesh_object("Ear", [tuple(v) for v in verts], faces)

    # 귓속: 앞면을 살짝 안으로 눌러 얕게 판다(명세 §3.2 — front에서 귀 안쪽이 어둡다).
    for vert in ear.data.vertices:
        if vert.co.y < 0:
            vert.co.y += 0.012

    mirror_x(ear)
    return ear


# --------------------------------------- 단계 3~5: 몸통 계열(하나의 연속 메시)

def build_body_skin():
    """목·몸통·팔·다리·발·꼬리를 <b>하나로 이어진</b> 메시로 만듭니다.

    왜 바꿨는가: 처음에는 부위별로 따로 만들어 겹쳐 놓았습니다. 겹쳐 놔도 표면이 이어지지
    않아서 옆에서 보면 <b>따로 노는 덩어리 여섯 개</b>로 보였습니다. 좌표를 아무리 조정해도
    안 풀리는 문제입니다 — 애초에 별개 오브젝트이기 때문입니다.

    Skin 모디파이어는 "정점 뼈대 + 반경"을 받아 가지가 갈라지는 곳까지 하나로 이어진
    유기적 메시를 만듭니다. 팔이 몸통에서 자라나오는 형태가 정확히 이 도구가 풀라고 만들어진
    문제입니다(명세 §3.5~3.8: 몸통·팔·다리가 하나의 덩어리로 읽혀야 함).

    미러 모디파이어를 쓰지 않고 좌우를 직접 적습니다 — 뼈대가 중심선을 지나가서 미러를
    걸면 접합부에서 가지가 겹칩니다. 꼬리는 어차피 비대칭입니다(명세 §3.8).
    """
    # (좌표, 반경). 반경은 명세 §3의 부위별 굵기.
    spine = [
        ((0.000, 0.000, 0.362), 0.052),   # 0 목 위 — 머리 안에 묻힌다
        ((0.000, 0.000, 0.325), 0.048),   # 1 목(최소폭, 전체 높이의 66%)
        ((0.000, 0.006, 0.283), 0.086),   # 2 가슴
        ((0.000, 0.008, 0.215), 0.098),   # 3 배 — 아래로 갈수록 살짝 벌어진다
        ((0.000, 0.010, 0.150), 0.090),   # 4 엉덩이
    ]

    def arm(side):
        return [((side * 0.062, 0.000, 0.288), 0.046),
                ((side * 0.094, -0.004, 0.232), 0.045),
                ((side * 0.104, -0.010, 0.172), 0.043),
                ((side * 0.100, -0.013, 0.128), 0.038)]

    def leg(side):
        return [((side * 0.052, 0.000, 0.122), 0.054),
                ((side * 0.056, -0.004, 0.066), 0.050),
                ((side * 0.058, -0.052, 0.034), 0.045)]   # 앞으로 향한 발

    tail = [((0.038, 0.078, 0.146), 0.050),
            ((0.108, 0.132, 0.130), 0.046),
            ((0.182, 0.150, 0.138), 0.041),
            ((0.248, 0.134, 0.172), 0.035),
            ((0.292, 0.094, 0.228), 0.029),
            ((0.298, 0.048, 0.292), 0.023),
            ((0.268, 0.014, 0.346), 0.018),
            ((0.224, -0.006, 0.374), 0.013)]

    verts, radii, edges = [], [], []

    def add_chain(points, parent):
        """뼈대 한 줄을 붙입니다. parent가 있으면 거기서 갈라져 나옵니다."""
        previous = parent
        for position, radius in points:
            verts.append(position)
            radii.append(radius)
            index = len(verts) - 1
            if previous is not None:
                edges.append((previous, index))
            previous = index
        return previous

    add_chain(spine, None)
    CHEST, HIP = 2, 4
    for side in (1, -1):
        add_chain(arm(side), CHEST)
        add_chain(leg(side), HIP)
    add_chain(tail, HIP)

    mesh = bpy.data.meshes.new("Body")
    mesh.from_pydata(verts, edges, [])
    mesh.validate()
    obj = bpy.data.objects.new("Body", mesh)
    bpy.context.collection.objects.link(obj)

    skin = obj.modifiers.new("Skin", "SKIN")
    skin.use_smooth_shade = True

    # skin_vertices 레이어는 모디파이어를 붙인 뒤에야 생깁니다.
    layer = mesh.skin_vertices[0].data
    for index, radius in enumerate(radii):
        layer[index].radius = (radius, radius)
    layer[0].use_root = True          # 목 위를 뿌리로 — 여기서부터 굵기가 퍼진다

    add_subsurf(obj, 1)
    assign(obj, MATERIAL_BODY)
    return obj


def head_surface_y(head, x, z, protrusion):
    """머리 앞면(−Y)에서 x, z에 해당하는 y를, <b>실제 메시에 광선을 쏴서</b> 찾습니다.

    처음에는 타원체 해석식으로 계산했습니다. 두 번 실패했습니다:
    1. 서브디비전으로 실제 머리가 식보다 얇아서, 눈이 앞에 떠 있다가 옆에서 보면
       실루엣 밖으로 삐져나왔습니다.
    2. 실측 깊이로 바꿨더니 그 값에 주둥이 융기가 이미 포함돼 있어서, 식이 융기를
       한 번 더 더해 눈 아래가 잘려 나갔습니다(이중 계산).

    식을 실제 형태와 계속 맞추는 대신 실제 형태에 직접 물어봅니다. 머리를 어떻게 고쳐도
    눈이 따라옵니다.
    """
    depsgraph = bpy.context.evaluated_depsgraph_get()
    evaluated = head.evaluated_get(depsgraph)
    to_local = head.matrix_world.inverted()

    origin = to_local @ Vector((x, -2.0, z))
    target = to_local @ Vector((x, 2.0, z))
    hit, location, _, _ = evaluated.ray_cast(origin, (target - origin).normalized())
    if not hit:
        return -protrusion

    return (head.matrix_world @ location).y - protrusion


def build_eyes(head):
    """머리 표면에 박힌 큰 타원입니다(명세 §3.3).

    위쪽 눈꺼풀의 <b>사선</b>이 이 캐릭터 인상의 거의 전부이므로(명세 §4-6), 타원을
    그대로 쓰지 않고 윤곽선을 직접 만듭니다: 아래쪽은 타원 호, 위쪽은 직선입니다.
    """
    # 레퍼런스 실측: 두 눈 사이 간격 = 전체 높이의 0.034 (거의 붙어 있다).
    half_w, half_h = 0.098, 0.126
    center_x, center_z = 0.017 + half_w, 0.548
    roll = math.radians(-16.0)      # 얼굴 곡면을 따라 바깥으로 기운다
    lid_deg = 20.0                  # 위 눈꺼풀 사선 각도
    lid_drop = 0.16                 # 눈 높이의 몇 %를 잘라내는가

    def place(u, v, protrusion):
        x = center_x + u * math.cos(roll) - v * math.sin(roll)
        z = center_z + u * math.sin(roll) + v * math.cos(roll)
        return Vector((x, head_surface_y(head, x, z, protrusion), z))

    steps = 32
    lid_v = half_h * (1.0 - 2.0 * lid_drop)
    slope = math.tan(math.radians(lid_deg))

    def outline(i):
        """눈 윤곽선 위의 한 점입니다. 위쪽은 사선으로 잘라냅니다."""
        angle = 2.0 * math.pi * i / steps
        u = half_w * math.cos(angle)
        v = half_h * math.sin(angle)
        lid = lid_v - slope * u          # 안쪽이 높고 바깥이 낮은 뚱한 눈
        return u, min(v, lid)

    # 중심에서 윤곽까지 한 번에 삼각형으로 이으면, 그 삼각형이 <b>곡면을 가로질러</b>
    # 주둥이 융기가 흰자를 뚫고 올라옵니다. 동심원으로 여러 겹 나눠 곡면을 따라가게 합니다.
    rings = (0.34, 0.67, 1.0)
    verts = [place(0.0, 0.0, 0.016)]
    for scale in rings:
        for i in range(steps):
            u, v = outline(i)
            verts.append(place(u * scale, v * scale, 0.006 + 0.010 * (1.0 - scale)))

    faces = []
    first = 1
    for i in range(steps):                                  # 중심 ↔ 첫 링
        faces.append([0, first + i, first + (i + 1) % steps])
    for r in range(len(rings) - 1):                         # 링 ↔ 링
        inner = 1 + r * steps
        outer = inner + steps
        for i in range(steps):
            j = (i + 1) % steps
            faces.append([inner + i, outer + i, outer + j, inner + j])
    eye = new_mesh_object("Eye", [tuple(v) for v in verts], faces,
                          material=MATERIAL_EYE_WHITE, subsurf=False)
    for polygon in eye.data.polygons:
        polygon.use_smooth = True

    pupil = build_pupil(place, half_w, half_h)
    mirror_x(eye)
    mirror_x(pupil)
    return eye


def build_pupil(place, half_w, half_h):
    """세로로 긴 타원이며 <b>안쪽 위</b>에 치우쳐 있습니다(명세 §3.3).
    가운데 두면 표정이 멍해집니다. 흰자와 같은 곡면 위에 얹어야 파묻히지 않습니다."""
    pu, pv = -half_w * 0.34, half_h * 0.30      # 안쪽 위
    rw, rh = half_w * 0.30, half_h * 0.36

    steps = 16
    verts = [place(pu, pv, 0.026)]
    for i in range(steps):
        angle = 2.0 * math.pi * i / steps
        verts.append(place(pu + rw * math.cos(angle),
                           pv + rh * math.sin(angle), 0.022))
    faces = [[0, i + 1, (i + 1) % steps + 1] for i in range(steps)]

    pupil = new_mesh_object("Pupil", [tuple(v) for v in verts], faces, subsurf=False)
    for polygon in pupil.data.polygons:
        polygon.use_smooth = True
    return pupil


# ------------------------------------------------------------- 단계 7: 휘스커

def build_whiskers():
    """한쪽 3가닥, 뺨에서 바깥·아래로 완만하게 휩니다(명세 §3.4).
    메시로 만들면 폴리 낭비이므로 커브에 얇은 베벨을 줍니다."""
    strands = [
        [(0.236, -0.160, 0.532), (0.304, -0.158, 0.524), (0.368, -0.146, 0.508)],
        [(0.238, -0.164, 0.500), (0.310, -0.162, 0.486), (0.376, -0.149, 0.466)],
        [(0.232, -0.162, 0.468), (0.300, -0.160, 0.448), (0.362, -0.147, 0.422)],
    ]
    curve_data = bpy.data.curves.new("Whiskers", "CURVE")
    curve_data.dimensions = "3D"
    curve_data.bevel_depth = 0.0035
    curve_data.bevel_resolution = 1
    for strand in strands:
        spline = curve_data.splines.new("POLY")
        spline.points.add(len(strand) - 1)
        for i, point in enumerate(strand):
            spline.points[i].co = (*point, 1.0)
    obj = bpy.data.objects.new("Whiskers", curve_data)
    bpy.context.collection.objects.link(obj)
    assign(obj, MATERIAL_BODY)
    mirror_x(obj)
    return obj


# ------------------------------------------------------------------ 검증 렌더

def build_camera_and_light():
    light_data = bpy.data.lights.new("Key", "AREA")
    light_data.energy = 260
    light_data.size = 4.0
    light = bpy.data.objects.new("Key", light_data)
    light.location = (2.4, -3.2, 3.4)
    light.rotation_euler = (math.radians(48), 0, math.radians(38))
    bpy.context.collection.objects.link(light)

    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.22, 0.22, 0.22, 1.0)
    bpy.context.scene.world = world

    camera_data = bpy.data.cameras.new("Camera")
    camera_data.lens = 85
    camera = bpy.data.objects.new("Camera", camera_data)
    bpy.context.collection.objects.link(camera)
    bpy.context.scene.camera = camera
    return camera


def render_turnaround(camera, out_dir):
    """명세 §6: 형태 왜곡을 눈대중으로 판단하지 않습니다. 레퍼런스와 같은 각도로 렌더해
    실루엣을 수치로 비교하기 위한 이미지를 뽑습니다."""
    os.makedirs(out_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 900
    scene.render.resolution_y = 900
    scene.render.film_transparent = False

    target = Vector((0, 0, 0.5))
    distance = 3.2
    # 캐릭터는 −Y를 봅니다. 그러므로 정면 카메라는 −Y쪽(yaw 0)입니다 —
    # 처음에 180으로 뒀다가 "정면"이 뒷모습으로 렌더됐습니다.
    views = {"front": 0, "rightside": -70, "leftside": 70, "back": 180}
    for name, yaw in views.items():
        angle = math.radians(yaw)
        camera.location = (target.x + distance * math.sin(angle),
                           target.y - distance * math.cos(angle),
                           target.z + 0.42)
        direction = target - Vector(camera.location)
        camera.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(out_dir, f"render_{name}.png")
        bpy.ops.render.render(write_still=True)
        print(f"[BlackCat] 렌더: {scene.render.filepath}")


# ------------------------------------------------- 단계 11: 리깅

# 본은 build_body_skin()의 뼈대 좌표를 그대로 씁니다 — 형태를 만든 선과 움직이는 선이
# 어긋나면 관절이 살 밖에서 접힙니다. (이름, 머리, 꼬리, 부모)
BONES = [
    ("root",     (0.000, 0.000, 0.000), (0.000, 0.010, 0.150), None),
    ("hip",      (0.000, 0.010, 0.150), (0.000, 0.008, 0.215), "root"),
    ("belly",    (0.000, 0.008, 0.215), (0.000, 0.006, 0.283), "hip"),
    ("chest",    (0.000, 0.006, 0.283), (0.000, 0.000, 0.325), "belly"),
    ("neck",     (0.000, 0.000, 0.325), (0.000, 0.000, 0.362), "chest"),
    # 머리는 하나의 단단한 덩어리입니다(귀·눈·휘스커가 전부 여기 붙습니다).
    ("head",     (0.000, 0.000, 0.362), (0.000, 0.000, 0.700), "neck"),
]

for _side, _tag in ((1, "L"), (-1, "R")):
    BONES += [
        (f"arm_{_tag}",     (_side * 0.062,  0.000, 0.288), (_side * 0.094, -0.004, 0.232), "chest"),
        (f"forearm_{_tag}", (_side * 0.094, -0.004, 0.232), (_side * 0.104, -0.010, 0.172), f"arm_{_tag}"),
        (f"hand_{_tag}",    (_side * 0.104, -0.010, 0.172), (_side * 0.100, -0.013, 0.128), f"forearm_{_tag}"),
        (f"thigh_{_tag}",   (_side * 0.052,  0.000, 0.122), (_side * 0.055,  0.000, 0.086), "hip"),
        (f"shin_{_tag}",    (_side * 0.055,  0.000, 0.086), (_side * 0.057, -0.004, 0.050), f"thigh_{_tag}"),
        (f"foot_{_tag}",    (_side * 0.057, -0.004, 0.050), (_side * 0.058, -0.052, 0.030), f"shin_{_tag}"),
    ]

_TAIL_POINTS = [(0.038, 0.078, 0.146), (0.108, 0.132, 0.130), (0.182, 0.150, 0.138),
                (0.248, 0.134, 0.172), (0.292, 0.094, 0.228), (0.298, 0.048, 0.292),
                (0.268, 0.014, 0.346), (0.224, -0.006, 0.374)]
for _i in range(len(_TAIL_POINTS) - 1):
    BONES.append((f"tail_{_i + 1}", _TAIL_POINTS[_i], _TAIL_POINTS[_i + 1],
                  "hip" if _i == 0 else f"tail_{_i}"))


def build_armature():
    """본 뼈대를 만듭니다. Skin 모디파이어의 뼈대와 <b>같은 좌표</b>를 씁니다."""
    data = bpy.data.armatures.new("BlackCatRig")
    rig = bpy.data.objects.new("BlackCatRig", data)
    bpy.context.collection.objects.link(rig)

    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    created = {}
    for name, head, tail, parent in BONES:
        bone = data.edit_bones.new(name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        if parent is not None:
            bone.parent = created[parent]
            bone.use_connect = (Vector(head) - created[parent].tail).length < 1e-6
        # 본의 로컬 X가 월드 X를 향하도록 롤을 맞춥니다. 이렇게 해야 "X축 회전 = 앞뒤
        # 스윙"이 됩니다 — 기본 롤로 두면 다리에 준 스윙이 옆으로 벌어지는 회전이 됩니다.
        bone.align_roll(Vector((0.0, 1.0, 0.0)))
        created[name] = bone

    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


def _distance_to_bone(point, head, tail):
    """점에서 본(선분)까지의 거리입니다."""
    axis = tail - head
    length_squared = axis.length_squared
    if length_squared < 1e-12:
        return (point - head).length
    t = max(0.0, min(1.0, (point - head).dot(axis) / length_squared))
    return (point - (head + axis * t)).length


def bind_weights(mesh_obj, rig):
    """
    정점마다 가까운 본 몇 개에 가중치를 나눠 줍니다.

    Blender의 자동 웨이트(본 히트)를 쓰지 않는 이유: 눈·동공·휘스커가 <b>떨어진 섬</b>이라
    본 히트가 실패하기 쉽고, 실패하면 배경 실행에서는 조용히 넘어가 버립니다. 거리 기반은
    실패하지 않고 결과를 예측할 수 있습니다.

    머리 위쪽은 통째로 head 본에 묶습니다 — 머리는 단단한 덩어리라 변형되면 안 됩니다.
    귀·눈·휘스커가 걸을 때 출렁이면 그것만으로 망가져 보입니다.
    """
    segments = [(name, Vector(head), Vector(tail)) for name, head, tail, _ in BONES
                if name != "root"]

    groups = {name: mesh_obj.vertex_groups.new(name=name) for name, _, _ in segments}

    for vertex in mesh_obj.data.vertices:
        point = vertex.co

        # 머리(목 위)는 변형 없이 통째로 따라갑니다.
        if point.z >= NECK_Z + 0.020:
            groups["head"].add([vertex.index], 1.0, "REPLACE")
            continue

        ranked = sorted(
            ((_distance_to_bone(point, h, t), name) for name, h, t in segments),
            key=lambda item: item[0])[:3]

        # 거리의 네제곱 반비례 — 대부분 가장 가까운 본을 따르되 관절에서만 부드럽게 섞입니다.
        weights = [(name, 1.0 / max(distance, 1e-4) ** 4) for distance, name in ranked]
        total = sum(weight for _, weight in weights)
        for name, weight in weights:
            groups[name].add([vertex.index], weight / total, "REPLACE")

    mesh_obj.parent = rig
    mesh_obj.matrix_parent_inverse = rig.matrix_world.inverted()
    modifier = mesh_obj.modifiers.new("Armature", "ARMATURE")
    modifier.object = rig


# ------------------------------------------------- 단계 12: 애니메이션

def _key_pose(rig, frame, pose):
    """한 프레임에 포즈를 찍습니다. pose는 {본 이름: (x, y, z) 회전(도)}입니다."""
    for bone in rig.pose.bones:
        bone.rotation_mode = "XYZ"

    for name, angles in pose.items():
        bone = rig.pose.bones.get(name)
        if bone is None:
            continue
        bone.rotation_euler = tuple(math.radians(a) for a in angles)
        bone.keyframe_insert("rotation_euler", frame=frame)

    root = rig.pose.bones.get("root")
    if root is not None:
        root.keyframe_insert("location", frame=frame)


def _make_action(rig, name):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True          # 안 쓰면 저장/내보내기에서 사라집니다
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = action
    return action


def _clear_pose(rig):
    for bone in rig.pose.bones:
        bone.rotation_euler = (0, 0, 0)
        bone.location = (0, 0, 0)


def build_walk_action(rig):
    """
    사람 걸음의 네 단계로 만든 걷기입니다(24프레임 = 1주기 = 두 걸음).

    예전 버전은 허벅지만 앞뒤로 흔들었습니다. 무릎이 없으니 다리가 <b>통짜 막대</b>로
    움직였고, 발이 지면을 밀지 않아 미끄러지는 것처럼 보였습니다. 사람 걸음은 네 단계로
    이루어집니다:

      접지(contact)  두 발이 앞뒤로 벌어져 땅에 닿음. 몸이 가장 낮다.
      하강(down)     앞발에 체중이 실리며 무릎이 굽어 충격을 흡수.
      통과(passing)  뒷발이 올라와 앞발을 스침. 무릎을 접어 발끝을 든다. 몸이 가장 높다.
      상승(up)       디딘 발로 밀어내며 반대쪽이 앞으로 나간다.

    회전 방향: 본의 로컬 X가 월드 X를 향하므로(align_roll), <b>양수 X 회전이 뒤로</b>
    갑니다. 그래서 "앞으로"는 음수입니다.
    """
    _clear_pose(rig)
    action = _make_action(rig, "Walk")

    swing = 46.0       # 허벅지 앞뒤(도) — 보폭을 결정한다. 크게 잡아야 필요한
                       # 재생 배속이 내려가고, 그만큼 발이 지면에 붙어 보입니다.
    knee = 40.0        # 무릎 굽힘(도), 통과 단계에서 최대
    ankle = 14.0       # 발목 — 접지에서 발끝을 들고 밀 때 편다
    arm = 20.0         # 팔은 다리와 반대로
    bob = 0.016        # 몸 상하(m). 접지에서 낮고 통과에서 높다

    def leg(tag, thigh_deg, knee_deg, ankle_deg):
        return {f"thigh_{tag}": (-thigh_deg, 0, 0),
                f"shin_{tag}": (knee_deg, 0, 0),
                f"foot_{tag}": (ankle_deg, 0, 0)}

    def pose(front, back, phase, lead):
        """front/back은 각 다리의 (허벅지, 무릎, 발목) 각도입니다."""
        merged = {}
        merged.update(leg(front[0], *front[1]))
        merged.update(leg(back[0], *back[1]))
        merged.update({
            "arm_L": (arm * phase, 0, 0), "arm_R": (-arm * phase, 0, 0),
            "forearm_L": (-8, 0, 0), "forearm_R": (-8, 0, 0),
            "hip": (0, 0, 3 * lead), "chest": (0, 0, -2 * lead),
            "head": (1.5, 0, 1 * lead),
            "tail_1": (0, 0, 5 * lead), "tail_2": (0, 0, 4 * lead),
            "tail_3": (0, 0, 2 * lead), "tail_4": (0, 0, 1 * lead),
        })
        return merged

    # (프레임, 앞다리, 뒷다리, 팔 위상, 좌우 부호, 몸 높이)
    # 앞다리/뒷다리 = (태그, (허벅지, 무릎, 발목))
    steps = [
        (1,  ("L", (swing, 2, -ankle)),          ("R", (-swing, 12, ankle)),        -1,  1, 0.0),
        (4,  ("L", (swing * 0.6, knee * 0.35, -4)), ("R", (-swing * 0.8, 20, ankle)), -0.7, 1, -bob * 0.5),
        (7,  ("L", (0, knee * 0.15, 0)),          ("R", (0, knee, -6)),              0,   0, bob),
        (10, ("L", (-swing * 0.5, 16, ankle)),    ("R", (swing * 0.7, knee * 0.4, -8)), 0.7, -1, bob * 0.4),
        (13, ("R", (swing, 2, -ankle)),           ("L", (-swing, 12, ankle)),         1,  -1, 0.0),
        (16, ("R", (swing * 0.6, knee * 0.35, -4)), ("L", (-swing * 0.8, 20, ankle)),  0.7, -1, -bob * 0.5),
        (19, ("R", (0, knee * 0.15, 0)),          ("L", (0, knee, -6)),               0,   0, bob),
        (22, ("R", (-swing * 0.5, 16, ankle)),    ("L", (swing * 0.7, knee * 0.4, -8)), -0.7, 1, bob * 0.4),
        (25, ("L", (swing, 2, -ankle)),           ("R", (-swing, 12, ankle)),        -1,  1, 0.0),
    ]

    root = rig.pose.bones["root"]
    for frame, front, back, phase, lead, height in steps:
        root.location = (0, 0, height)
        _key_pose(rig, frame, pose(front, back, phase, lead))

    _report_stride(swing)
    return action


def _report_stride(swing_deg):
    """이 걷기가 <b>한 주기에 얼마나 나아가는지</b>를 계산해 출력합니다.

    이 값을 모르면 이동 속도와 재생 속도를 맞출 수 없고, 그러면 발이 미끄러집니다.
    Unity 쪽 LocomotionAnimatorSync가 이 수치를 기준 속도로 씁니다.
    """
    # 다리 늘리기까지 반영한 실제 다리 길이입니다. 늘리기 전 수치로 계산하면
    # LocomotionAnimatorSync에 틀린 기준 속도가 들어가 미끄러짐이 그대로 남습니다.
    hip_z, ground_z = 0.122, 0.030
    lifted = LEG_STRETCH_TOP * (LEG_STRETCH_FACTOR - 1.0)
    shrink = EXPORT_HEIGHT / (EXPORT_HEIGHT + lifted)

    def moved(z):
        scaled = z * EXPORT_HEIGHT
        stretched = (scaled * LEG_STRETCH_FACTOR if scaled <= LEG_STRETCH_TOP
                     else scaled + lifted)
        return stretched * shrink

    leg_length = moved(hip_z) - moved(ground_z)
    step = 2.0 * leg_length * math.sin(math.radians(swing_deg))
    stride = step * 2.0                                  # 한 주기 = 두 걸음
    print(f"[BlackCat] 걷기 보폭: 한 걸음 {step:.3f}m, 한 주기 {stride:.3f}m "
          f"(24프레임=1초 기준 {stride:.3f} m/s)")


def build_idle_action(rig):
    """대기입니다. 숨 쉬는 정도의 상하 움직임과 꼬리만 천천히 흔듭니다."""
    _clear_pose(rig)
    action = _make_action(rig, "Idle")

    root = rig.pose.bones["root"]
    for frame, height, tail in ((1, 0.000, 4), (30, 0.006, -4), (60, 0.000, 4)):
        root.location = (0, 0, height)
        _key_pose(rig, frame, {
            "head": (0, 0, 0),
            "tail_1": (0, 0, tail), "tail_2": (0, 0, tail * 0.7),
            "tail_3": (0, 0, tail * 0.5), "tail_4": (0, 0, tail * 0.3),
        })

    return action


# ------------------------------------------------- 단계 8~10: Unity 반입

def export_fbx(path, rigged=True):
    """명세 §8 규격으로 FBX를 내보냅니다.

    모델링 중에는 부위를 따로 둡니다(명세 §5 — 한 부위를 고칠 때 전체가 위험해지지
    않도록). 합치고 리깅하는 것은 <b>여기서 마지막에</b>만 합니다.
    """
    for obj in bpy.data.objects:
        obj.select_set(False)

    # 커브(휘스커)는 FBX로 못 나갑니다. 그리고 Skin/서브디비전/미러를 먼저 구워야
    # 웨이트를 실제 표면에 줄 수 있습니다 — 모디파이어가 만든 면에는 정점 그룹이 없습니다.
    exportable = [o for o in bpy.data.objects if o.type in {"MESH", "CURVE"}]
    for obj in exportable:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = exportable[0]
    bpy.ops.object.convert(target="MESH")

    bpy.ops.object.join()
    model = bpy.context.view_layer.objects.active
    model.name = "BlackCat"

    # 전체 높이를 정확히 1.0m로, 피벗을 발바닥 중앙으로 맞춥니다(명세 §8).
    # 서브디비전 수축 때문에 지금은 0.97 근처입니다.
    coords = [model.matrix_world @ v.co for v in model.data.vertices]
    scale = EXPORT_HEIGHT / (max(c.z for c in coords) - min(c.z for c in coords))
    model.data.transform(Matrix.Diagonal(Vector((scale, scale, scale, 1.0))))

    coords = [model.matrix_world @ v.co for v in model.data.vertices]
    model.data.transform(Matrix.Translation(Vector((0, 0, -min(c.z for c in coords)))))
    model.location = (0, 0, 0)
    model.rotation_euler = (0, 0, 0)
    model.scale = (1, 1, 1)

    # 다리 구간을 늘리고 전체를 균등 축소합니다(위 상수 주석 참고).
    lifted = LEG_STRETCH_TOP * (LEG_STRETCH_FACTOR - 1.0)
    for vertex in model.data.vertices:
        vertex.co.z = (vertex.co.z * LEG_STRETCH_FACTOR if vertex.co.z <= LEG_STRETCH_TOP
                       else vertex.co.z + lifted)
    coords = [model.matrix_world @ v.co for v in model.data.vertices]
    shrink = EXPORT_HEIGHT / (max(c.z for c in coords) - min(c.z for c in coords))
    model.data.transform(Matrix.Diagonal(Vector((shrink, shrink, shrink, 1.0))))
    coords = [model.matrix_world @ v.co for v in model.data.vertices]
    model.data.transform(Matrix.Translation(Vector((0, 0, -min(c.z for c in coords)))))
    print(f"[BlackCat] 다리 늘림 ×{LEG_STRETCH_FACTOR} → 균등 축소 {shrink:.4f}, "
          f"다리 길이 {LEG_STRETCH_TOP * LEG_STRETCH_FACTOR * shrink:.3f}m "
          f"(키의 {100 * LEG_STRETCH_TOP * LEG_STRETCH_FACTOR * shrink / EXPORT_HEIGHT:.0f}%)")

    rig = None
    if rigged:
        # 본 좌표도 <b>메시와 똑같이</b> 옮겨야 관절이 살 안에 남습니다 —
        # 크기 배율 → 다리 늘리기 → 균등 축소 순서가 메시와 같아야 합니다.
        def move_z(z):
            stretched = z * LEG_STRETCH_FACTOR if z <= LEG_STRETCH_TOP else z + lifted
            return stretched * shrink

        global BONES
        BONES = [(name,
                  (head[0] * scale * shrink, head[1] * scale * shrink, move_z(head[2] * scale)),
                  (tail[0] * scale * shrink, tail[1] * scale * shrink, move_z(tail[2] * scale)),
                  parent) for name, head, tail, parent in BONES]

        rig = build_armature()
        bind_weights(model, rig)
        build_walk_action(rig)
        build_idle_action(rig)
        # 상체 동작은 공용 모듈을 씁니다 — 본 이름이 같아 그대로 적용됩니다.
        # (BlackCat의 아머처·웨이트는 이미 검증돼 있어 건드리지 않습니다.)
        chibi_rig.build_carry(rig)
        chibi_rig.build_draw(rig)
        chibi_rig.build_hold_item(rig)
        chibi_rig.build_pick_up(rig)
        _clear_pose(rig)

        # 액션 연결을 끊어 <b>정지 포즈</b>가 바인드 포즈로 나가게 합니다. 액션 자체는
        # fake user로 남아 있어 bake_anim_use_all_actions가 그대로 내보냅니다.
        rig.animation_data.action = None
        bpy.context.scene.frame_set(1)

    bpy.ops.object.select_all(action="DESELECT")
    model.select_set(True)
    if rig is not None:
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig

    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH", "ARMATURE"},
        # Blender에서 캐릭터는 −Y를 봅니다. Unity는 +Z가 정면이라 이 조합으로 변환됩니다.
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",   # 배율을 FBX 전역 설정에 넣어 Unity가 1로 받게
        global_scale=1.0,
        bake_space_transform=False,     # 리깅이 있으면 켜면 본이 틀어집니다
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False,       # 아머처 모디파이어를 구우면 안 됩니다
        add_leaf_bones=False,
        bake_anim=rigged,
        bake_anim_use_all_actions=rigged,
        bake_anim_use_nla_strips=False,
    )

    triangles = sum(len(p.vertices) - 2 for p in model.data.polygons)
    coords = [v.co for v in model.data.vertices]
    print(f"[BlackCat] FBX: {path}")
    print(f"  삼각형 {triangles}  높이 {max(c.z for c in coords) - min(c.z for c in coords):.4f}m "
          f"(목표 {EXPORT_HEIGHT}m)  "
          f"바닥 z={min(c.z for c in coords):.4f}  머티리얼 {len(model.data.materials)}종")
    if rig is not None:
        print(f"  본 {len(rig.data.bones)}개  정점그룹 {len(model.vertex_groups)}개  "
              f"액션 {len([a for a in bpy.data.actions])}개")
    return model, rig


def render_animation(rig, camera, out_dir, action_name, frames):
    """애니메이션을 눈으로 확인하기 위한 프레임 렌더입니다.

    명세 §6의 실루엣 검증은 <b>정지 형태</b>에만 씁니다. 걷는 리듬은 수치로 판정할 방법이
    없어서 프레임을 뽑아 사람이 봅니다.
    """
    action = bpy.data.actions.get(action_name)
    if action is None or rig is None:
        return
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = action

    os.makedirs(out_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = 640
    scene.render.resolution_y = 640

    target = Vector((0, 0, 0.5))
    angle = math.radians(38)         # 다리 움직임이 보이는 3/4 앞옆
    camera.location = (target.x + 2.9 * math.sin(angle),
                       target.y - 2.9 * math.cos(angle),
                       target.z + 0.30)
    camera.rotation_euler = (target - Vector(camera.location)).to_track_quat("-Z", "Y").to_euler()

    for frame in frames:
        scene.frame_set(frame)
        scene.render.filepath = os.path.join(out_dir, f"{action_name.lower()}_{frame:02d}.png")
        bpy.ops.render.render(write_still=True)
        print(f"[BlackCat] {action_name} 프레임 {frame} → {scene.render.filepath}")


# ------------------------------------------------------------------ 실행

def parse_args():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    stage, render_dir = 9, None
    for i, token in enumerate(argv):
        if token == "--stage" and i + 1 < len(argv):
            stage = int(argv[i + 1])
        if token == "--render" and i + 1 < len(argv):
            render_dir = argv[i + 1]
    return stage, render_dir, "--export" in argv


def report(stage):
    """단계마다 무엇이 만들어졌는지 수치로 남깁니다 — 명세 §6은 눈대중을 금지합니다."""
    print(f"[BlackCat] 단계 {stage} 완료")
    total = 0
    for obj in sorted(bpy.data.objects, key=lambda o: o.name):
        if obj.type not in {"MESH", "CURVE"}:
            continue
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        tris = sum(len(p.vertices) - 2 for p in mesh.polygons)
        total += tris
        coords = [obj.matrix_world @ v.co for v in mesh.vertices]
        if coords:
            lo = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
            hi = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
            print(f"  {obj.name:9s} 삼각형 {tris:6d}  폭 {hi.x-lo.x:.3f} 깊이 {hi.y-lo.y:.3f} "
                  f"높이 {hi.z-lo.z:.3f}  z {lo.z:.3f}~{hi.z:.3f}")
        evaluated.to_mesh_clear()
    print(f"  ── 합계 삼각형 {total}  (명세 §5 상한 6000)")


def main():
    stage, render_dir, do_export = parse_args()
    clear_scene()
    build_materials()

    head = None
    if stage >= 1:
        head = build_head()
    if stage >= 2:
        build_ears()
    if stage >= 3:
        build_body_skin()          # 목·몸통·팔·다리·발·꼬리가 하나의 연속 메시
    if stage >= 6:
        build_eyes(head)
    if stage >= 7:
        build_whiskers()

    report(stage)

    if render_dir:
        camera = build_camera_and_light()
        render_turnaround(camera, render_dir)

    here = os.path.dirname(os.path.abspath(__file__))
    blend_path = os.path.normpath(os.path.join(
        here, "..", "..", "Art", "BlackCat", "blackcat.blend"))
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"[BlackCat] 저장: {blend_path}")

    if do_export:
        # .blend를 먼저 저장한 뒤에 내보냅니다 — 내보내기는 부위를 하나로 합쳐 버려서,
        # 이 순서가 아니면 부위별로 나뉜 작업본이 사라집니다.
        _, rig = export_fbx(os.path.normpath(os.path.join(
            here, "..", "..", "Assets", "Game", "Features", "Environment",
            "Models", "BlackCat.fbx")))
        if render_dir and rig is not None:
            camera = build_camera_and_light()
            render_animation(rig, camera, render_dir, "Walk", (1, 4, 7, 10, 13))


if __name__ == "__main__":
    main()
