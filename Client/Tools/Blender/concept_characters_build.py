"""Build five original low-poly characters from image (10)..(14) concept sheets.

The reference sheets are used only as visual design guides. No geometry is copied from
the existing Bunny or BlackCat source files. Run with Blender in background mode.
"""

import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
CLIENT = os.path.normpath(os.path.join(HERE, "..", ".."))
ART = os.path.join(CLIENT, "Art", "ConceptCharacters")
UNITY = os.path.join(CLIENT, "Assets", "Game", "Features", "Player", "Models", "ConceptCharacters")
sys.path.append(HERE)
import chibi_rig
from silhouette_loft import _sample as sample_outline, loft, mirrored


PALETTE = {
    "cream": (0.93, 0.70, 0.38, 1), "cream2": (0.98, 0.86, 0.65, 1),
    "orange": (0.86, 0.20, 0.012, 1), "orange2": (0.60, 0.16, 0.015, 1),
    "yellow": (1.00, 0.64, 0.08, 1), "pink": (0.99, 0.53, 0.44, 1),
    "pink2": (0.82, 0.23, 0.27, 1), "beige": (0.67, 0.57, 0.49, 1),
    "white": (0.94, 0.89, 0.81, 1), "black": (0.015, 0.012, 0.012, 1),
    "brown": (0.30, 0.13, 0.045, 1), "brown2": (0.39, 0.25, 0.15, 1),
    "red": (0.63, 0.025, 0.035, 1), "teal": (0.045, 0.17, 0.17, 1),
    "navy": (0.015, 0.08, 0.20, 1), "gray": (0.22, 0.20, 0.19, 1),
    "olive": (0.34, 0.29, 0.035, 1), "burgundy": (0.19, 0.035, 0.048, 1),
    "inner": (1.00, 0.55, 0.57, 1), "gold": (0.85, 0.48, 0.04, 1),
    "tan": (0.43, 0.32, 0.23, 1), "collar": (0.98, 0.91, 0.80, 1),
}


def reset_scene():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.meshes, bpy.data.curves, bpy.data.materials,
                       bpy.data.armatures, bpy.data.actions, bpy.data.cameras,
                       bpy.data.lights, bpy.data.images):
        for block in list(datablocks):
            datablocks.remove(block)


# 색마다 머티리얼을 만들면 캐릭터 하나가 서브메시 7~12개가 되고, 그만큼 드로우콜이 늘어난다
# (기존 BlackCat은 2개인데 이 방식으로 만든 5종은 7~12개였다).
# 그래서 색을 팔레트 텍스처의 한 칸으로 굽고 UV로 가리킨다. 머티리얼은 전 캐릭터 공용 1개다.
#
# 텍스처는 가로 줄무늬 한 장이다. 세로로는 전부 같은 색이라 FBX 왕복에서 V축이 뒤집혀도
# 엉뚱한 칸을 집지 않는다. 칸 하나가 8px이고 중앙을 샘플하므로 이웃 색이 새지 않는다.
PALETTE_ORDER = list(PALETTE.keys())
PALETTE_CELL = 8                                   # 칸 하나의 가로 픽셀
PALETTE_WIDTH = 256                                # 32칸
PALETTE_HEIGHT = 4
SHARED_MATERIAL = "M_ConceptPalette"


def palette_uv(key):
    """key 색이 놓인 칸의 중앙 UV."""
    index = PALETTE_ORDER.index(key)
    return ((index * PALETTE_CELL + PALETTE_CELL * .5) / PALETTE_WIDTH, 0.5)


def _linear_to_srgb(value):
    """PALETTE 는 linear 값이다. PNG 로 저장할 때 Blender 가 변환해 주지 않으므로
    여기서 직접 sRGB 로 인코딩한다.

    이걸 빼먹으면 Unity 가 sRGB 텍스처로 읽으면서 한 번 더 linear 로 되돌려,
    모든 색이 눈에 띄게 어두워진다. 실제로 그렇게 나갔다 —
    gray(0.22,0.20,0.19) 가 (0.04,0.03,0.03) 이 되어 고양이 캡이 거의 검정이었다.
    """
    if value <= 0.0031308:
        return value * 12.92
    return 1.055 * (value ** (1.0 / 2.4)) - 0.055


def palette_image():
    """팔레트 이미지를 만들거나 가져온다. 칸 하나가 세로로 꽉 찬 줄무늬다."""
    found = bpy.data.images.get("ConceptPalette")
    if found:
        return found
    image = bpy.data.images.new("ConceptPalette", PALETTE_WIDTH, PALETTE_HEIGHT, alpha=False)
    image.colorspace_settings.name = "sRGB"
    pixels = [0.0] * (PALETTE_WIDTH * PALETTE_HEIGHT * 4)
    for x in range(PALETTE_WIDTH):
        index = min(x // PALETTE_CELL, len(PALETTE_ORDER) - 1)
        r, g, b, _ = PALETTE[PALETTE_ORDER[index]]
        r, g, b = _linear_to_srgb(r), _linear_to_srgb(g), _linear_to_srgb(b)
        for y in range(PALETTE_HEIGHT):
            offset = (y * PALETTE_WIDTH + x) * 4
            pixels[offset:offset + 4] = [r, g, b, 1.0]
    image.pixels = pixels
    return image


def write_palette_texture(path):
    image = palette_image()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    image.filepath_raw = path
    image.file_format = "PNG"
    image.save()


def material(_key=None):
    """전 부위가 공유하는 단 하나의 머티리얼. 색은 팔레트 텍스처가 결정한다."""
    found = bpy.data.materials.get(SHARED_MATERIAL)
    if found:
        return found
    mat = bpy.data.materials.new(SHARED_MATERIAL)
    mat.roughness = 0.82
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    principled = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    principled.inputs["Roughness"].default_value = 0.82
    for name in ("Specular IOR Level", "Specular"):
        if name in principled.inputs:
            principled.inputs[name].default_value = 0.10
            break
    # 미리보기 렌더도 팔레트 색으로 나와야 하므로 Blender 쪽에도 텍스처를 물린다.
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = palette_image()
    tex.interpolation = "Closest"          # 이웃 칸 색이 새지 않게
    tex.location = (-320, 220)
    links.new(tex.outputs["Color"], principled.inputs["Base Color"])
    return mat


UV_LAYER_NAME = "UVMap"


def finish(obj, key):
    obj.data.materials.append(material())
    mesh = obj.data
    # bpy.ops.mesh.primitive_*_add 가 만드는 UV 레이어 이름은 **Blender UI 언어를 따라간다**.
    # 한국어 환경에서는 "UV 맵"이 되고, from_pydata 로 만든 메시에 우리가 붙인 "UVMap"과
    # 이름이 달라진다. join 은 UV 레이어를 이름으로 합치므로, 이름이 다르면 한쪽 UV가
    # 통째로 버려져 전부 (0,0) = 팔레트 0번 칸으로 칠해진다. 실제로 그렇게 깨졌다.
    # 그래서 이름을 여기서 강제로 통일한다.
    uv_layer = mesh.uv_layers.active
    if uv_layer is None:
        uv_layer = mesh.uv_layers.new(name=UV_LAYER_NAME)
    elif uv_layer.name != UV_LAYER_NAME:
        uv_layer.name = UV_LAYER_NAME
    u, v = palette_uv(key)
    for loop_index in range(len(mesh.loops)):
        uv_layer.data[loop_index].uv = (u, v)
    for face in mesh.polygons:
        face.use_smooth = False
    return obj


def ellipsoid(name, loc, scale, key, subdivisions=2, rotation=None, smooth=True):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if rotation:
        obj.rotation_euler = rotation
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    finish(obj, key)
    for face in obj.data.polygons:
        face.use_smooth = smooth
    return obj


def box(name, loc, scale, key, bevel=0.04, rotation=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if rotation:
        obj.rotation_euler = rotation
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    if bevel:
        mod = obj.modifiers.new("LowPolyBevel", "BEVEL")
        mod.width = bevel
        mod.segments = 1
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return finish(obj, key)


def tube(name, a, b, radius, key, vertices=8, radius2=None):
    a, b = Vector(a), Vector(b)
    direction = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius,
                                    radius2=radius if radius2 is None else radius2,
                                    depth=direction.length, location=(a + b) * 0.5)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(direction.normalized())
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, key)


def cone(name, loc, radius, depth, key, direction=(0, -1, 0), vertices=6):
    direction = Vector(direction).normalized()
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius, radius2=0,
                                    depth=depth, location=Vector(loc) + direction * depth * 0.5)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(direction)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, key)


def torus(name, loc, major, minor, key, rotation=(0, 0, 0)):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor,
                                    major_segments=12, minor_segments=4,
                                    location=loc, rotation=rotation)
    obj = bpy.context.object
    obj.name = name
    return finish(obj, key)


def extruded_polygon(name, points, depth, y, key):
    """Create a flat low-poly silhouette from front-view x/z points."""
    front_y, back_y = y - depth * .5, y + depth * .5
    verts = [(x, front_y, z) for x, z in points] + [(x, back_y, z) for x, z in points]
    count = len(points)
    faces = [list(range(count - 1, -1, -1)), list(range(count, count * 2))]
    for i in range(count):
        j = (i + 1) % count
        faces.append((i, j, count + j, count + i))
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, key)


# ── 얼굴 배치. 콘셉트 시트 정면도에서 잴 비율이다.
#    chin      : 목도리에 가려지지 않고 실제로 보이는 머리 아랫끝 z
#    eye_drop  : 머리 꼭대기에서 아래로, 보이는 머리 높이 대비 눈 중심 위치
#    eye_span  : 그 높이의 머리 반폭 대비 눈 중심의 좌우 거리
#    nose_drop : 같은 기준의 코(부리·주둥이) 중심 위치
# 시트는 이마가 넓고 눈이 낮으며 눈 사이가 멀다. 5종이 같은 값을 쓰면 안 된다.
FACE_LAYOUT = {
    "dog":   {"chin": 1.02, "eye_drop": .660, "eye_span": .59, "nose_drop": .760},
    "cat":   {"chin": 1.03, "eye_drop": .575, "eye_span": .49, "nose_drop": .725},
    "chick": {"chin": 1.02, "eye_drop": .620, "eye_span": .55, "nose_drop": .800},
    "bunny": {"chin": 1.03, "eye_drop": .500, "eye_span": .63, "nose_drop": .710},
    "pig":   {"chin": 1.03, "eye_drop": .610, "eye_span": .49, "nose_drop": .800},
}


def face_anchors(species, front):
    """머리 외곽선과 시트 비율로 (눈 z, 눈 x, 코 z) 를 낸다.

    머리 표를 고치면 얼굴도 같이 따라온다. 숫자를 두 곳에 적지 않기 위해서다.
    """
    layout = FACE_LAYOUT[species]
    top = front[-1][0]
    height = top - layout["chin"]
    eye_z = top - height * layout["eye_drop"]
    (half_x,) = sample_outline(front, eye_z, 1)
    return eye_z, half_x * layout["eye_span"], top - height * layout["nose_drop"]


# 단면 각진 정도. 2.0=타원, 클수록 사각형에 가깝다.
# 시트의 두상은 종마다 다르다 — Cat은 광대가 각진 사각, Pig는 낮고 박스형,
# Chick은 구형, Dog·Bunny는 달걀형이다.
HEAD_EXPONENT = {"dog": 2.05, "cat": 2.45, "chick": 2.00, "bunny": 2.10, "pig": 2.60}

# 시트와 같은 키로 놓고 재어본 머리 크기 보정.
#   uniform — 목(neck)을 기준으로 머리군 전체에 곱하는 배율
#   width   — 좌우·앞뒤에만 더 곱하는 배율(머리가 높이에 비해 너무 넓었다)
# 같은 높이로 맞춰 재면 Chick만 머리가 작고 나머지 네 종은 크다.
HEAD_SCALE = {
    "dog":   {"uniform": .90, "width": .88, "neck": 1.02},
    "cat":   {"uniform": .87, "width": .82, "neck": 1.03},
    "chick": {"uniform": 1.07, "width": 1.00, "neck": 1.02},
    "bunny": {"uniform": .92, "width": .87, "neck": 1.03},
    "pig":   {"uniform": 1.00, "width": .94, "neck": 1.03},
}

# 머리에 붙어 같이 움직여야 하는 부위들. 목도리·몸·팔다리는 빠진다.
HEAD_GROUP = ("Head", "Ear", "Eye", "Brow", "Muzzle", "Nose", "Mouth", "Snout",
              "Nostril", "Beak", "Crest", "Beret", "Cap", "Fedora", "Monocle",
              "InnerEar",
              "Whisker", "Stripe")

# 머리군 정점에 붙이는 표식. join 해도 이름이 같은 정점 그룹은 합쳐지므로,
# 스키닝에서 "이 정점은 머리다"를 좌표로 추측하지 않고 그대로 읽을 수 있다.
HEAD_RIGID_GROUP = "__head_rigid"

# 머리군을 뺀 나머지(몸통·의상·팔다리·꼬리·날개)의 좌우·앞뒤 배율.
# 시트와 같은 높이로 놓고 목 아래 실루엣 폭을 재면 대부분 몸이 굵다.
# 세로는 건드리지 않는다 — 다리 길이와 관절 높이는 리그가 쓰는 값이라 그대로 둔다.
BODY_SCALE = {"dog": .74, "cat": .78, "chick": 1.02, "bunny": .74, "pig": 1.00}


def scale_body_group(parts, species):
    """머리군을 뺀 부위를 좌우·앞뒤로만 줄인다(또는 늘린다).

    본 좌표도 같은 배율로 줄여야 한다(build 의 scaled_bones lateral 인자).
    안 그러면 팔 정점이 팔 본에서 멀어져 웨이트가 몸통으로 샌다.
    """
    factor = BODY_SCALE[species]
    if abs(factor - 1.0) < 1e-6:
        return
    for obj in parts:
        if obj.name.startswith(HEAD_GROUP):
            continue
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        obj.select_set(False)
        for vertex in obj.data.vertices:
            vertex.co.x *= factor
            vertex.co.y *= factor


def mark_head_group(parts):
    """머리군 정점에 표식 그룹을 붙인다. 늘어진 귀가 목 아래로 내려와도 머리에 묶인다."""
    for obj in parts:
        if not obj.name.startswith(HEAD_GROUP):
            continue
        group = obj.vertex_groups.new(name=HEAD_RIGID_GROUP)
        group.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")


def scale_head_group(parts, species):
    """머리군만 목을 기준으로 키우거나 줄인다.

    머리 표를 직접 고치면 귀·모자·수염 좌표를 전부 따라 고쳐야 한다. 붙어 있는
    부위를 통째로 움직이면 관계가 그대로 유지된다. 정점을 직접 건드리므로
    먼저 트랜스폼을 적용해 월드 좌표로 만든다.
    """
    config = HEAD_SCALE[species]
    lateral = config["uniform"] * config["width"]
    vertical = config["uniform"]
    neck = config["neck"]
    if abs(lateral - 1.0) < 1e-6 and abs(vertical - 1.0) < 1e-6:
        return
    for obj in parts:
        if not obj.name.startswith(HEAD_GROUP):
            continue
        bpy.ops.object.select_all(action="DESELECT")
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        obj.select_set(False)
        for vertex in obj.data.vertices:
            vertex.co.x *= lateral
            vertex.co.y *= lateral
            vertex.co.z = neck + (vertex.co.z - neck) * vertical


def head_surface(species, front, side):
    """그 종의 머리 표면을 돌려주는 함수를 만든다. 호출부가 표를 매번 넘기지 않아도 된다."""
    exponent = HEAD_EXPONENT[species]

    def point(z, x, sink=0.0):
        return head_point(front, side, z, x, sink, exponent)

    return point


def head_point(front, side, z, x, sink=0.0, exponent=2.05):
    """머리 앞면 위의 (x, z) 지점 좌표와 그 지점 법선의 Z축 회전각.

    눈을 시트처럼 멀리 벌리면 그 자리에서 머리가 뒤로 휘므로, y 를 같이 옮기고
    눈알을 그 면에 눕혀야 묻히거나 뜨지 않는다. 로프트와 똑같은 초타원을 풀므로
    exponent 가 커져 단면이 각져도 어긋나지 않는다 — 반드시 같은 값을 넘길 것.
    sink 만큼 법선 반대로 밀어 넣는다. 음수면 바깥으로 띄운다.
    """
    (half_x,) = sample_outline(front, z, 1)
    front_y, _back_y = sample_outline(side, z, 2)
    power = 2.0 / max(exponent, 0.2)
    ratio = min(abs(x) / half_x, 0.985)
    # x=0(코 중앙)이면 cos_t 가 0이 되는데 power < 1 이라 0**음수가 된다. 아래로 막는다.
    cos_t = min(max(ratio ** (1.0 / power), 1e-6), 1.0 - 1e-6)
    sin_t = math.sqrt(max(1e-12, 1.0 - cos_t * cos_t))
    y = -front_y * (sin_t ** power)
    # 접선 (dx, dy) 에 직교하는 바깥 법선.
    nx = front_y * (sin_t ** (power - 1.0)) * cos_t
    ny = -half_x * (cos_t ** (power - 1.0)) * sin_t
    if x < 0:
        nx = -nx
    length = math.hypot(nx, ny) or 1.0
    nx, ny = nx / length, ny / length
    return (x - nx * sink, y - ny * sink, z), math.atan2(nx, -ny)


def build_geometry(species):
    if species == "dog":
        # image (10) 기준. 큰 형태는 전부 silhouette_loft 로 만든다.
        # 정면 외곽선(front)과 측면 외곽선(side)을 같이 주므로 두 실루엣이 함께 맞는다.
        # 표 읽는 법과 좌표 규약은 Docs/CONCEPT_SHEET_MODELING.md 참고.
        parts = []

        # ── 앞치마 원피스(청록). 시트의 몸통 실루엣은 아래로 퍼지는 사다리꼴이다.
        #    exponent 3.2 로 앞면을 평평하게 만들어 "천을 두른" 느낌을 낸다.
        apron = loft("Apron",
                     front=[(.38, .300), (.52, .295), (.68, .275), (.82, .245), (.88, .222)],
                     side=[(.38, .215, .215), (.68, .205, .210), (.88, .175, .185)],
                     rings=14, segments=18, exponent=3.2)
        parts.append(finish(apron, "teal"))

        # ── 크림 셔츠. 앞치마보다 작아 위쪽(가슴·깃)에서만 드러난다.
        shirt = loft("Shirt",
                     front=[(.42, .240), (.60, .265), (.80, .250), (.95, .215), (.97, .190)],
                     side=[(.42, .185, .195), (.70, .185, .200), (.97, .150, .165)],
                     rings=12, segments=16, exponent=2.6)
        parts.append(finish(shirt, "cream2"))

        for side in (-1, 1):
            parts.append(box("ApronStrap", (side*.115, -.212, .905), (.036, .020, .075), "teal", .012))
        for x, z, key in ((-.125, .74, "orange"), (.02, .68, "cream2"), (.115, .61, "olive")):
            parts.append(ellipsoid("PaintPatch", (x, -.222, z), (.045, .020, .045), key, 1))

        # ── 다리·신발·반바지.
        for s in (-1, 1):
            parts.append(ellipsoid("Shoe", (s*.15, -.055, .075), (.145, .185, .075), "brown", 2))
            parts.append(tube("Leg", (s*.15, 0, .09), (s*.15, 0, .44), .078, "cream", 10, .088))
        parts.append(ellipsoid("Shorts", (0, -.005, .385), (.268, .195, .095), "black", 2))

        # ── 팔. bones() 의 arm/forearm/hand 좌표를 그대로 따른다.
        for s, tag in ((-1, "R"), (1, "L")):
            parts.append(tube("Sleeve_"+tag, (s*.265, 0, .845), (s*.375, -.02, .69), .082, "cream2", 10, .070))
            parts.append(tube("Arm_"+tag, (s*.375, -.02, .69), (s*.455, -.06, .53), .060, "cream", 10, .049))
            parts.append(ellipsoid("Paw_"+tag, (s*.465, -.065, .495), (.067, .057, .080), "cream", 2))

        # ── 목도리.
        parts.append(torus("Scarf", (0, -.01, .955), .205, .060, "red"))
        parts.append(box("ScarfTail", (.075, -.205, .845), (.052, .028, .102), "red", .015))

        # ── 머리. 눈높이에서 가장 넓고 위아래로 좁아진다.
        head_front = [(.92, .150), (1.00, .278), (1.10, .344), (1.22, .390),
                      (1.34, .396), (1.46, .362), (1.56, .268), (1.62, .150),
                      (1.645, .055)]
        head_side = [(.92, .155, .175), (1.00, .236, .254), (1.10, .286, .306),
                     (1.22, .314, .332), (1.34, .318, .336), (1.46, .290, .310),
                     (1.56, .216, .238), (1.62, .120, .140), (1.645, .048, .058)]
        head = loft("Head", front=head_front, side=head_side, rings=18,
                    segments=20, exponent=HEAD_EXPONENT["dog"])
        parts.append(finish(head, "cream"))
        eye_z, eye_x, nose_z = face_anchors("dog", head_front)
        surface = head_surface("dog", head_front, head_side)

        # ── 귀. 머리 바깥(x .44)에 붙고 중심이 머리보다 뒤(offset +Y)라
        #    측면에서 주둥이가 귀 앞으로 나온다. 시트의 늘어진 귀 실루엣.
        # Y 깊이를 머리(.32)의 절반 아래로 낮춰야 측면에서 머리가 가려지지 않는다.
        # 아래로 갈수록 좁아지는 물방울 형태이고, segments 를 올려 각짐을 줄인다.
        ear_front = [(.66, .034), (.80, .092), (.94, .132), (1.06, .152),
                     (1.18, .155), (1.32, .148), (1.45, .118), (1.53, .074),
                     (1.57, .030)]
        ear_side = [(.66, .048, .054), (.90, .098, .108), (1.10, .122, .132),
                    (1.28, .124, .134), (1.45, .108, .118), (1.57, .062, .070)]
        # 중심선: 위는 머리에 붙고 아래로 갈수록 살짝 바깥·뒤로 흐른다.
        ear_center = [(.66, .158, .144), (.90, .120, .126), (1.06, .072, .108),
                      (1.32, .008, .092), (1.57, -.130, .074)]
        for ear in mirrored("Ear", ear_front, ear_side, x_offset=.400, center=ear_center,
                            rings=18, segments=22, exponent=2.0, smooth=True):
            parts.append(finish(ear, "orange2"))
            for polygon in ear.data.polygons:
                polygon.use_smooth = True

        # ── 얼굴. 시트는 눈이 머리 높이의 66% 지점에, 반폭의 59% 만큼 벌어져 있다.
        #    그 자리는 머리가 뒤로 휘어서, head_point 가 준 y와 기울기를 그대로 쓴다.
        for s in (-1, 1):
            eye_loc, eye_tilt = surface(eye_z, s*eye_x, .006)
            parts.append(ellipsoid("Eye", eye_loc, (.074, .045, .094), "black", 3, (0, 0, eye_tilt)))
            brow_loc, brow_tilt = surface(eye_z + .152, s*eye_x, .004)
            parts.append(box("Brow", brow_loc, (.086, .016, .026), "brown", .006, (0, 0, brow_tilt)))
        # 주둥이는 공이 아니라 압늬 패치다. 머리와 같은 각진 셰이딩으로 맞춘다.
        parts.append(ellipsoid("Muzzle", (0, -.293, nose_z - .030), (.215, .082, .098),
                               "cream2", 2, smooth=False))
        # 코는 아랫변이 넓은 사다리꼴. 밑동이가 빾족하면 입 줄기와 이어져 잔처럼 보인다.
        # 점은 정면에서 시계방향으로 적는다. depth 를 두껍게 줘야 곱은 주둥이에 묻힌다.
        parts.append(extruded_polygon("Nose", [(-.062, nose_z + .026), (.062, nose_z + .026),
                                               (.050, nose_z - .006), (.022, nose_z - .026),
                                               (-.022, nose_z - .026), (-.050, nose_z - .006)],
                                      .040, -.362, "brown"))
        parts.append(tube("MouthStem", (0, -.378, nose_z - .030), (0, -.374, nose_z - .062), .008, "brown", 6))
        parts.append(tube("MouthL", (0, -.374, nose_z - .062), (-.034, -.363, nose_z - .086), .008, "brown", 6))
        parts.append(tube("MouthR", (0, -.374, nose_z - .062), (.034, -.363, nose_z - .086), .008, "brown", 6))

        # ── 베레모. 시트처럼 뒤로 기운다.
        beret = ellipsoid("Beret", (-.045, .025, 1.605), (.320, .272, .078), "red", 2, smooth=False)
        beret.rotation_euler[1] = math.radians(-9)
        parts.append(beret)
        parts.append(tube("BeretStem", (-.05, .025, 1.660), (-.07, .025, 1.728), .022, "red", 6, .014))

        parts.append(ellipsoid("Tail", (0, .215, .45), (.068, .082, .082), "cream", 2))
    elif species == "cat":
        # image (11): 주황 줄무늬, 뉴스보이 캡, 노란 목도리, 청록 조끼, 회색 반바지, 꼬리.
        parts = []
        # 겉/속 이중 로프트: 조끼(겉) > 셔츠(속) > 반바지.
        vest = loft("Vest",
                    front=[(.50, .252), (.64, .284), (.78, .286), (.88, .260), (.905, .232)],
                    side=[(.50, .195, .205), (.78, .200, .215), (.905, .165, .185)],
                    rings=12, segments=18, exponent=3.0)
        parts.append(finish(vest, "teal"))
        shirt = loft("Shirt",
                     front=[(.46, .238), (.64, .266), (.85, .254), (.97, .198)],
                     side=[(.46, .182, .192), (.85, .182, .198), (.97, .148, .162)],
                     rings=12, segments=16, exponent=2.6)
        parts.append(finish(shirt, "white"))
        shorts = loft("Shorts",
                      front=[(.30, .262), (.42, .282), (.56, .268)],
                      side=[(.30, .190, .200), (.56, .186, .198)],
                      rings=8, segments=16, exponent=3.0)
        parts.append(finish(shorts, "gray"))
        for z in (.74, .64):
            parts.append(ellipsoid("VestButton", (0, -.212, z), (.024, .016, .024), "gold", 2))

        for s in (-1, 1):
            parts.append(ellipsoid("Shoe", (s*.15, -.05, .075), (.142, .182, .075), "brown", 2))
            parts.append(tube("Leg", (s*.15, 0, .09), (s*.15, 0, .40), .076, "orange", 10, .086))
        for s, tag in ((-1, "R"), (1, "L")):
            parts.append(tube("Sleeve_"+tag, (s*.265, 0, .845), (s*.372, -.02, .69), .082, "white", 10, .070))
            parts.append(tube("Arm_"+tag, (s*.372, -.02, .69), (s*.455, -.06, .53), .060, "orange", 10, .049))
            parts.append(ellipsoid("Paw_"+tag, (s*.465, -.065, .495), (.066, .056, .080), "orange", 2))

        head_front = [(.94, .145), (1.02, .286), (1.12, .356), (1.22, .385),
                      (1.32, .383), (1.44, .358), (1.53, .290), (1.59, .170),
                      (1.62, .055)]
        head_side = [(.94, .150, .170), (1.02, .238, .258), (1.12, .288, .308),
                     (1.22, .310, .328), (1.32, .308, .326), (1.44, .284, .304),
                     (1.53, .230, .250), (1.59, .135, .155), (1.62, .045, .055)]
        head = loft("Head", front=head_front, side=head_side, rings=18,
                    segments=20, exponent=HEAD_EXPONENT["cat"])
        parts.append(finish(head, "orange"))
        eye_z, eye_x, nose_z = face_anchors("cat", head_front)
        surface = head_surface("cat", head_front, head_side)
        # 삼각 귀. 위로 갈수록 좁아지고 바깥으로 살짝 눕는다.
        ear_front = [(1.40, .135), (1.55, .112), (1.72, .078), (1.87, .040),
                     (1.945, .010)]
        ear_side = [(1.40, .092, .102), (1.60, .072, .082), (1.80, .048, .058),
                    (1.945, .016, .022)]
        # 귀를 뒤(+Y)로 물리고 좌우 간격을 넓혀야 캡을 뚫지 않는다. 시트도 캡이 앞,
        # 귀가 그 뒤로 솟는 배치다.
        ear_center = [(1.40, .000, .115), (1.945, .070, .115)]
        for ear in mirrored("Ear", ear_front, ear_side, x_offset=.235, center=ear_center,
                            rings=10, segments=14, exponent=2.0):
            parts.append(finish(ear, "orange"))
        # 귀 안쪽은 평평한 판으로 붙이면 안 된다 — 귀가 위로 갈수록 얇어져
        # 판이 앞으로 튀어나와 측면에서 실이 한 줄 보인다.
        # 같은 side 표를 쓰되 front 를 줄이고 front_y 를 살짝 키우면
        # 귀 앞면을 그대로 따라가는 안거움이 된다.
        inner_front = [(1.40, .092), (1.55, .076), (1.72, .050), (1.87, .020),
                       (1.945, .006)]
        inner_side = [(1.40, .098, .020), (1.60, .078, .020), (1.80, .054, .020),
                      (1.945, .022, .014)]
        for inner in mirrored("InnerEar", inner_front, inner_side, x_offset=.235,
                              center=ear_center, rings=8, segments=12, exponent=2.0):
            parts.append(finish(inner, "inner"))
        for s in (-1, 1):
            eye_loc, eye_tilt = surface(eye_z, s*eye_x, .006)
            parts.append(ellipsoid("Eye", eye_loc, (.072, .044, .092), "black", 3, (0, 0, eye_tilt)))
            brow_loc, brow_tilt = surface(eye_z + .133, s*eye_x, .004)
            parts.append(box("Brow", brow_loc, (.080, .016, .024), "brown", .006, (0, 0, brow_tilt)))
            for dz in (-.070, 0.0, .066):
                parts.append(tube("Whisker", (s*.20, -.32, nose_z + dz),
                                  (s*.58, -.34, nose_z + dz - .030), .008, "brown", 6))
            for z in (1.20, 1.32, 1.43):
                parts.append(extruded_polygon("Stripe", [(s*.255, z+.018), (s*.35, z-.012),
                                                         (s*.35, z-.042), (s*.255, z-.012)],
                                              .018, -.300, "orange2"))
        parts.append(ellipsoid("Muzzle", (0, -.280, nose_z - .030), (.215, .070, .090),
                               "white", 2, smooth=False))
        parts.append(extruded_polygon("Nose", [(-.056, nose_z + .024), (.056, nose_z + .024),
                                               (.044, nose_z - .006), (.020, nose_z - .024),
                                               (-.020, nose_z - .024), (-.044, nose_z - .006)],
                                      .040, -.338, "brown"))
        parts.append(tube("MouthStem", (0, -.353, nose_z - .028), (0, -.350, nose_z - .058), .008, "brown", 6))
        parts.append(tube("MouthL", (0, -.350, nose_z - .058), (-.032, -.340, nose_z - .082), .008, "brown", 6))
        parts.append(tube("MouthR", (0, -.350, nose_z - .058), (.032, -.340, nose_z - .082), .008, "brown", 6))
        parts.append(torus("Scarf", (0, -.01, .955), .205, .058, "gold"))
        parts.append(box("ScarfTail", (.072, -.200, .850), (.050, .026, .098), "gold", .014))
        # 챙은 캡 앞면(-.307)보다 확실히 앞으로 빼야 뉴스보이 캡으로 읽힌다.
        parts.append(ellipsoid("Cap", (0, -.050, 1.572), (.402, .332, .104),
                               "gray", 2, smooth=False))
        parts.append(box("CapBrim", (0, -.372, 1.508), (.366, .196, .026), "gray", .014))
        parts.append(tube("Tail", (.235, .16, .44), (.47, .20, .31), .072, "orange", 10, .058))
        parts.append(tube("TailTip", (.47, .20, .31), (.56, .00, .44), .058, "orange", 10, .038))

    elif species == "chick":
        # image (12): 노란 몸, 빨간 베레모, 남색 목도리, 청록 멜빵바지, 주황 물갈퀴 발.
        parts = []
        overalls = loft("Overalls",
                        front=[(.34, .296), (.50, .300), (.66, .286), (.80, .256), (.87, .224)],
                        side=[(.34, .212, .218), (.66, .206, .215), (.87, .176, .190)],
                        rings=14, segments=18, exponent=3.1)
        parts.append(finish(overalls, "teal"))
        shirt = loft("Shirt",
                     front=[(.52, .250), (.68, .272), (.86, .262), (.97, .205)],
                     side=[(.52, .188, .196), (.86, .188, .202), (.97, .152, .166)],
                     rings=12, segments=16, exponent=2.6)
        parts.append(finish(shirt, "white"))
        for s in (-1, 1):
            parts.append(box("OverallStrap", (s*.115, -.205, .905), (.036, .020, .078), "teal", .012))
            parts.append(ellipsoid("OverallButton", (s*.115, -.222, .845), (.024, .014, .024), "teal", 2))
            parts.append(ellipsoid("Foot", (s*.14, -.075, .062), (.135, .185, .062), "orange", 2))
            parts.append(tube("Leg", (s*.14, 0, .08), (s*.14, 0, .38), .064, "orange", 10, .072))
            for toe_x in (-.045, 0, .045):
                parts.append(cone("Toe", (s*.14+toe_x, -.185, .072), .024, .10, "orange", (toe_x*.8, -1, 0), 6))
        # 팔 대신 날개. 납작하게 눕힌 로프트.
        wing_front = [(.42, .062), (.54, .108), (.68, .122), (.82, .086)]
        wing_side = [(.42, .098, .106), (.62, .132, .142), (.82, .100, .110)]
        wing_center = [(.42, .080, -.005), (.82, .000, -.005)]
        for wing in mirrored("Wing", wing_front, wing_side, x_offset=.315, center=wing_center,
                             rings=10, segments=14, exponent=2.1, smooth=True):
            parts.append(finish(wing, "yellow"))
            for polygon in wing.data.polygons:
                polygon.use_smooth = True
        # 날개 끝은 둥근 덩어리가 아니라 뾰족한 깃털 세 갈래다.
        for s in (-1, 1):
            for dx in (-.058, 0.0, .058):
                parts.append(cone("Feather", (s*(.392 + dx*.85), -.005, .448), .042, .092,
                                  "yellow", (s*dx*2.4, 0, -1), 4))

        head_front = [(.92, .160), (1.02, .296), (1.13, .368), (1.26, .396),
                      (1.39, .386), (1.50, .330), (1.58, .226), (1.63, .110),
                      (1.645, .050)]
        head_side = [(.92, .160, .180), (1.02, .248, .268), (1.13, .302, .322),
                     (1.26, .328, .344), (1.39, .320, .338), (1.50, .278, .298),
                     (1.58, .192, .212), (1.63, .096, .116), (1.645, .044, .054)]
        head = loft("Head", front=head_front, side=head_side, rings=18,
                    segments=20, exponent=HEAD_EXPONENT["chick"])
        parts.append(finish(head, "yellow"))
        eye_z, eye_x, nose_z = face_anchors("chick", head_front)
        surface = head_surface("chick", head_front, head_side)
        for s in (-1, 1):
            eye_loc, eye_tilt = surface(eye_z, s*eye_x, .006)
            parts.append(ellipsoid("Eye", eye_loc, (.070, .042, .092), "black", 3, (0, 0, eye_tilt)))
        beak_loc, _beak_tilt = surface(nose_z, 0.0, .012)
        parts.append(cone("Beak", beak_loc, .066, .082, "orange", (0, -1, -.35), 4))
        for x, h in ((-.085, .155), (0, .215), (.085, .175)):
            parts.append(cone("Crest", (x, -.115, 1.575), .050, h, "yellow", (x*.5, 0, 1), 6))
        parts.append(torus("Scarf", (0, -.01, .955), .205, .060, "navy"))
        parts.append(box("ScarfTail", (.072, -.205, .848), (.052, .027, .100), "navy", .014))
        beret = ellipsoid("Beret", (-.040, .080, 1.575), (.318, .270, .100), "red", 2, smooth=False)
        beret.rotation_euler[1] = math.radians(-7)
        parts.append(beret)
        parts.append(tube("BeretStem", (-.045, .080, 1.637), (-.062, .080, 1.703), .021, "red", 6, .013))
        parts.append(ellipsoid("Tail", (0, .218, .46), (.066, .080, .072), "yellow", 2))

    elif species == "bunny":
        # image (13): 긴 귀(끝은 짙은색), 갈색 사냥모, 빨간 목도리, 베이지 조끼, 청록 반바지.
        parts = []
        vest = loft("Vest",
                    front=[(.50, .250), (.64, .282), (.78, .284), (.88, .258), (.905, .230)],
                    side=[(.50, .194, .204), (.78, .198, .212), (.905, .164, .182)],
                    rings=12, segments=18, exponent=3.0)
        parts.append(finish(vest, "tan"))
        shirt = loft("Shirt",
                     front=[(.46, .236), (.64, .264), (.85, .252), (.97, .196)],
                     side=[(.46, .180, .190), (.85, .180, .196), (.97, .146, .160)],
                     rings=12, segments=16, exponent=2.6)
        parts.append(finish(shirt, "white"))
        shorts = loft("Shorts",
                      front=[(.30, .262), (.42, .282), (.56, .266)],
                      side=[(.30, .190, .200), (.56, .186, .196)],
                      rings=8, segments=16, exponent=3.0)
        parts.append(finish(shorts, "teal"))
        parts.append(extruded_polygon("CollarL", [(-.19, .900), (-.02, .900), (-.075, .755)], .022, -.212, "collar"))
        parts.append(extruded_polygon("CollarR", [(.19, .900), (.02, .900), (.075, .755)], .022, -.212, "collar"))
        for z in (.79, .71, .63):
            parts.append(ellipsoid("Button", (0, -.210, z), (.023, .015, .023), "brown", 2))

        for s in (-1, 1):
            parts.append(ellipsoid("Shoe", (s*.15, -.05, .075), (.145, .182, .075), "brown2", 2))
            parts.append(tube("Leg", (s*.15, 0, .09), (s*.15, 0, .40), .078, "beige", 10, .088))
        for s, tag in ((-1, "R"), (1, "L")):
            parts.append(tube("Sleeve_"+tag, (s*.265, 0, .845), (s*.372, -.02, .69), .082, "white", 10, .070))
            parts.append(tube("Arm_"+tag, (s*.372, -.02, .69), (s*.455, -.06, .53), .060, "beige", 10, .049))
            parts.append(ellipsoid("Paw_"+tag, (s*.465, -.065, .495), (.066, .056, .080), "beige", 2))

        head_front = [(.94, .150), (1.02, .290), (1.11, .358), (1.21, .388),
                      (1.31, .384), (1.43, .344), (1.52, .262), (1.58, .150),
                      (1.62, .052)]
        head_side = [(.94, .152, .172), (1.02, .240, .260), (1.11, .292, .310),
                     (1.21, .312, .330), (1.31, .310, .328), (1.43, .276, .296),
                     (1.52, .208, .228), (1.58, .122, .142), (1.62, .044, .054)]
        head = loft("Head", front=head_front, side=head_side, rings=18,
                    segments=20, exponent=HEAD_EXPONENT["bunny"])
        parts.append(finish(head, "beige"))
        eye_z, eye_x, nose_z = face_anchors("bunny", head_front)
        surface = head_surface("bunny", head_front, head_side)
        # 긴 귀. 세로로 길고 위로 갈수록 좁아지며 바깥으로 살짝 벌어진다.
        ear_front = [(1.44, .062), (1.56, .098), (1.75, .105), (1.92, .095), (2.03, .058), (2.09, .020)]
        ear_side = [(1.44, .062, .072), (1.75, .082, .092), (1.98, .062, .072), (2.09, .022, .028)]
        ear_center = [(1.44, .000, .105), (2.09, .048, .085)]
        for ear in mirrored("Ear", ear_front, ear_side, x_offset=.190, center=ear_center,
                            rings=16, segments=18, exponent=2.0, smooth=True):
            parts.append(finish(ear, "beige"))
            for polygon in ear.data.polygons:
                polygon.use_smooth = True
        for s in (-1, 1):
            # 귀 끝의 짙은 색과 분홍 안쪽. 시트의 인지 포인트다.
            parts.append(ellipsoid("EarTip", (s*.232, .090, 2.025), (.082, .062, .075),
                                   "gray", 2, smooth=False))
            parts.append(ellipsoid("InnerEar", (s*.205, .020, 1.735), (.052, .014, .235), "inner", 2))
            eye_loc, eye_tilt = surface(eye_z, s*eye_x, .006)
            parts.append(ellipsoid("Eye", eye_loc, (.072, .043, .093), "black", 3, (0, 0, eye_tilt)))
        parts.append(ellipsoid("Muzzle", (0, -.277, nose_z - .030), (.190, .062, .092),
                               "white", 2, smooth=False))
        parts.append(extruded_polygon("Nose", [(-.038, nose_z + .016), (.038, nose_z + .016),
                                               (.020, nose_z - .012), (0, nose_z - .022),
                                               (-.020, nose_z - .012)], .015, -.341, "pink2"))
        parts.append(tube("MouthStem", (0, -.344, nose_z - .025), (0, -.332, nose_z - .080), .008, "brown", 6))
        parts.append(tube("MouthL", (0, -.332, nose_z - .080), (-.045, -.308, nose_z - .110), .008, "brown", 6))
        parts.append(tube("MouthR", (0, -.332, nose_z - .080), (.045, -.308, nose_z - .110), .008, "brown", 6))
        parts.append(torus("Scarf", (0, -.01, .955), .205, .060, "red"))
        parts.append(box("ScarfTail", (.072, -.202, .848), (.050, .026, .098), "red", .014))
        parts.append(ellipsoid("Cap", (0, -.030, 1.548), (.352, .308, .140),
                               "brown2", 2, smooth=False))
        parts.append(torus("CapBrim", (0, -.030, 1.492), .326, .032, "brown2"))
        parts.append(ellipsoid("CapButton", (0, -.030, 1.690), (.044, .044, .036),
                               "brown2", 2, smooth=False))
        parts.append(ellipsoid("Tail", (0, .238, .52), (.098, .092, .098), "white", 3))

    else:  # pig
        # image (14): 자주색 자켓, 검정 중절모, 올리브 목도리, 모노클, 늘어진 귀, 말린 꼬리.
        parts = []
        jacket = loft("Jacket",
                      front=[(.40, .318), (.56, .330), (.72, .322), (.86, .296), (.905, .262)],
                      side=[(.40, .228, .236), (.72, .228, .240), (.905, .192, .208)],
                      rings=14, segments=18, exponent=3.0)
        parts.append(finish(jacket, "burgundy"))
        parts.append(extruded_polygon("ShirtInsert", [(-.115, .900), (.115, .900), (0, .700)],
                                      .022, -.222, "collar"))
        parts.append(extruded_polygon("LapelL", [(-.275, .900), (-.115, .900), (-.02, .700), (-.16, .760)],
                                      .022, -.236, "burgundy"))
        parts.append(extruded_polygon("LapelR", [(.275, .900), (.115, .900), (.02, .700), (.16, .760)],
                                      .022, -.236, "burgundy"))
        for z in (.63, .52):
            parts.append(ellipsoid("JacketButton", (0, -.242, z), (.025, .016, .025), "brown", 2))
        trousers = loft("Trousers",
                        front=[(.24, .268), (.34, .292), (.46, .282)],
                        side=[(.24, .198, .208), (.46, .200, .212)],
                        rings=8, segments=16, exponent=3.0)
        parts.append(finish(trousers, "brown"))

        for s in (-1, 1):
            parts.append(ellipsoid("Hoof", (s*.15, -.05, .068), (.140, .180, .068), "brown", 2))
            parts.append(tube("Leg", (s*.15, 0, .085), (s*.15, 0, .32), .082, "pink", 10, .090))
        for s, tag in ((-1, "R"), (1, "L")):
            parts.append(tube("Sleeve_"+tag, (s*.285, 0, .845), (s*.385, -.02, .68), .090, "burgundy", 10, .078))
            parts.append(tube("Arm_"+tag, (s*.385, -.02, .68), (s*.455, -.06, .52), .064, "pink", 10, .052))
            parts.append(ellipsoid("HoofHand_"+tag, (s*.468, -.068, .490), (.068, .056, .080), "brown", 2))

        head_front = [(.94, .170), (1.02, .312), (1.12, .378), (1.22, .404),
                      (1.34, .400), (1.46, .362), (1.55, .276), (1.61, .150),
                      (1.64, .052)]
        head_side = [(.94, .158, .178), (1.02, .250, .270), (1.12, .300, .320),
                     (1.22, .322, .340), (1.34, .318, .336), (1.46, .288, .308),
                     (1.55, .216, .236), (1.61, .118, .138), (1.64, .044, .054)]
        head = loft("Head", front=head_front, side=head_side, rings=18,
                    segments=20, exponent=HEAD_EXPONENT["pig"])
        parts.append(finish(head, "pink"))
        eye_z, eye_x, nose_z = face_anchors("pig", head_front)
        surface = head_surface("pig", head_front, head_side)
        # 늘어진 귀. Dog보다 짧고 옆으로 더 눕는다.
        ear_front = [(1.28, .050), (1.36, .092), (1.44, .112), (1.50, .100), (1.55, .055)]
        ear_side = [(1.28, .052, .058), (1.40, .078, .086), (1.55, .056, .064)]
        # 아래로 갈수록 바깥으로 흘러 끝이 머리 실루엣 밖으로 빠진다.
        ear_center = [(1.28, .175, .010), (1.40, .062, .034), (1.55, -.035, .056)]
        for ear in mirrored("Ear", ear_front, ear_side, x_offset=.300, center=ear_center,
                            rings=12, segments=16, exponent=2.0, smooth=True):
            parts.append(finish(ear, "pink"))
            for polygon in ear.data.polygons:
                polygon.use_smooth = True
        for s in (-1, 1):
            eye_loc, eye_tilt = surface(eye_z, s*eye_x, .006)
            parts.append(ellipsoid("Eye", eye_loc, (.072, .043, .093), "black", 3, (0, 0, eye_tilt)))
        # 시트의 코는 앞면이 평평하게 잘린 원통이다. 타원체로 두면 붙인 공이 된다.
        snout_base, _snout_tilt = surface(nose_z, 0.0, .045)
        snout_tip = (0, snout_base[1] - .140, nose_z)
        parts.append(tube("Snout", snout_base, snout_tip, .118, "pink2", 10, .105))
        for s in (-1, 1):
            parts.append(ellipsoid("Nostril", (s*.046, snout_tip[1] - .006, nose_z + .004),
                                   (.022, .012, .031), "black", 2, smooth=False))
        parts.append(torus("Scarf", (0, -.01, .955), .210, .060, "olive"))
        parts.append(box("ScarfTail", (.072, -.208, .848), (.050, .026, .098), "olive", .014))
        parts.append(torus("FedoraBrim", (0, .015, 1.606), .335, .040, "black"))
        # 시트의 크라운은 윗면 가운데가 눌린 형태다. 로프트 단면은 좌우대칭이라
        # 하나로는 못 만든다. 좌우 두 덩이로 나누면 그 사이 골이 눌린 자국이 된다.
        crown_front = [(1.600, .152), (1.70, .150), (1.790, .136), (1.838, .090)]
        crown_side = [(1.600, .218, .218), (1.70, .215, .215),
                      (1.790, .194, .194), (1.838, .124, .124)]
        for lobe in mirrored("FedoraCrown", crown_front, crown_side, x_offset=.100,
                             center=[(1.600, 0, .015), (1.838, 0, .015)],
                             rings=8, segments=12, exponent=2.4):
            parts.append(finish(lobe, "black"))
        # 단알안경은 왼눈 바로 앞에, 눈과 같은 기울기로 붙는다.
        mono_face, mono_tilt = surface(eye_z, -eye_x)
        mono_loc = (mono_face[0], mono_face[1] - .042, mono_face[2])
        parts.append(torus("Monocle", mono_loc, .085, .012, "gold", (math.pi/2, 0, mono_tilt)))
        parts.append(tube("MonocleChain", (mono_loc[0] - .068, mono_loc[1] - .006, mono_loc[2] - .070),
                          (-.245, -.262, .965), .008, "gold", 6))
        parts.append(torus("CurlyTail", (0, .250, .50), .072, .021, "pink2", (math.pi/2, 0, 0)))
    return parts


def bones():
    result = [
        ("root", (0, 0, 0), (0, 0, .38), None),
        ("hip", (0, 0, .38), (0, 0, .55), "root"),
        ("belly", (0, 0, .55), (0, 0, .72), "hip"),
        ("chest", (0, 0, .72), (0, 0, .90), "belly"),
        ("neck", (0, 0, .90), (0, 0, .98), "chest"),
        ("head", (0, 0, .98), (0, 0, 1.53), "neck"),
    ]
    for side, tag in ((1, "L"), (-1, "R")):
        result += [
            ("arm_"+tag, (side*.27, 0, .84), (side*.405, -.025, .67), "chest"),
            ("forearm_"+tag, (side*.405, -.025, .67), (side*.455, -.06, .53), "arm_"+tag),
            ("hand_"+tag, (side*.455, -.06, .53), (side*.47, -.065, .46), "forearm_"+tag),
            ("thigh_"+tag, (side*.15, 0, .38), (side*.15, 0, .23), "hip"),
            ("shin_"+tag, (side*.15, 0, .23), (side*.15, 0, .10), "thigh_"+tag),
            ("foot_"+tag, (side*.15, 0, .10), (side*.15, -.14, .06), "shin_"+tag),
        ]
    return result


def join_meshes(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    mesh = bpy.context.object
    mesh.name = name
    mesh.data.name = name + "Mesh"
    return mesh


def normalize_mesh(mesh, target_height=1.65):
    """Uniformly normalize the full silhouette (including ears/hats) to project height."""
    z_min = min(vertex.co.z for vertex in mesh.data.vertices)
    z_max = max(vertex.co.z for vertex in mesh.data.vertices)
    factor = target_height / (z_max - z_min)
    mesh.scale = (factor, factor, factor)
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    mesh.location.z = -z_min * factor
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    mesh["source_z_min"] = z_min
    mesh["normalization_scale"] = factor
    mesh["target_height"] = target_height
    return factor, z_min


def scaled_bones(source, factor, z_min, lateral=1.0):
    def point(value):
        return (value[0] * factor * lateral, value[1] * factor * lateral,
                (value[2] - z_min) * factor)
    return [(name, point(head), point(tail), parent) for name, head, tail, parent in source]


def render_preview(mesh, rig, path):
    if rig.animation_data:
        rig.animation_data.action = None
    bpy.context.scene.frame_set(1)
    world = bpy.data.worlds.new("PreviewWorld")
    world.color = (.055, .055, .055)
    bpy.context.scene.world = world
    bpy.ops.object.light_add(type="AREA", location=(2.8, -3.8, 4.0))
    bpy.context.object.data.energy = 560
    bpy.context.object.data.shape = "DISK"
    bpy.context.object.data.size = 4
    bpy.ops.object.light_add(type="AREA", location=(-2.4, 3.2, 3.0))
    bpy.context.object.data.energy = 280
    bpy.context.object.data.shape = "DISK"
    bpy.context.object.data.size = 3
    z_min = min(vertex.co.z for vertex in mesh.data.vertices)
    z_max = max(vertex.co.z for vertex in mesh.data.vertices)
    target_z = (z_min + z_max) * .5
    bpy.ops.object.camera_add(location=(0, -5.4, target_z))
    camera = bpy.context.object
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = max(2.05, (z_max - z_min) * 1.15)
    camera.rotation_euler = (Vector((0, 0, target_z)) - camera.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.camera = camera
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    # Blender 4 부터 기본 뷰 트랜스폼이 AgX 라 채도 높은 색이 크게 죽는다.
    # 병아리 노랑이 옅은 카키로 나와 "팔레트가 떴다"고 오진했다. 팔레트는 멀쩡했다.
    scene.view_settings.view_transform = "Standard"
    scene.view_settings.look = "None"
    scene.render.resolution_x, scene.render.resolution_y = 640, 720
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.film_transparent = False
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for suffix, location in (("_front.png", (0,-5.4,target_z)),
                             ("_side.png", (5.4,0,target_z)),
                             ("_back.png", (0,5.4,target_z))):
        camera.location = location
        camera.rotation_euler = (Vector((0,0,target_z)) - camera.location).to_track_quat("-Z","Y").to_euler()
        scene.render.filepath = path.replace("_front.png", suffix)
        bpy.ops.render.render(write_still=True)
    walk = bpy.data.actions.get("Walk")
    if walk is not None:
        rig.animation_data.action = walk
        scene.frame_set(7)
        camera.location = (0,-5.4,target_z)
        camera.rotation_euler = (Vector((0,0,target_z)) - camera.location).to_track_quat("-Z","Y").to_euler()
        scene.render.filepath = path.replace("_front.png", "_walk.png")
        bpy.ops.render.render(write_still=True)
        rig.animation_data.action = None
        scene.frame_set(1)


def build(species):
    reset_scene()
    write_palette_texture(os.path.join(UNITY, "ConceptPalette.png"))
    pretty = species.capitalize()
    pieces = build_geometry(species)
    scale_body_group(pieces, species)
    scale_head_group(pieces, species)
    mark_head_group(pieces)
    mesh = join_meshes(pieces, pretty)
    scale, source_z_min = normalize_mesh(mesh)
    lateral = BODY_SCALE[species]
    rig_bones = scaled_bones(bones(), scale, source_z_min, lateral)
    rig = chibi_rig.build_armature(rig_bones, pretty + "Rig")
    tz = lambda value: (value - source_z_min) * scale
    # 늘어진 귀는 rigid_above_z(.96) 아래까지 내려온다. 그대로 두면 아래쪽이 목·가슴에
    # 묶여 머리를 돌릴 때만 뒤처진다. 해당 종만 머리에 고정할 영역을 지정한다.
    # (최소 |x|, z 최소, z 최대) — 몸통(|x| < .28)은 걸리지 않도록 x 하한을 둔다.
    chibi_rig.bind_weights(mesh, rig, rig_bones, rigid_above_z=tz(.96),
                           leg_top_z=tz(.40),
                           arm_region=(.25*scale*lateral, tz(.45), tz(.90)),
                           rigid_group=HEAD_RIGID_GROUP)
    chibi_rig.build_walk_ik(rig, tz(.38), tz(.23), tz(.10),
                            step=.18*scale, lift=.045*scale, arm=16)
    chibi_rig.build_idle(rig)
    chibi_rig.build_carry(rig)
    chibi_rig.build_draw(rig)
    chibi_rig.build_hold_item(rig)
    chibi_rig.build_pick_up(rig)
    art_dir = os.path.join(ART, pretty)
    os.makedirs(art_dir, exist_ok=True)
    render_preview(mesh, rig, os.path.join(art_dir, pretty + "_v3_front.png"))
    chibi_rig.export_fbx(os.path.join(UNITY, pretty + ".fbx"), mesh, rig)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(art_dir, pretty + "_rigged.blend"))
    print("[ConceptCharacters] built", pretty)


if __name__ == "__main__":
    requested = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    characters = requested or ("dog", "cat", "chick", "bunny", "pig")
    for character in characters:
        build(character)
