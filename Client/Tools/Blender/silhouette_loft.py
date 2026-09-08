"""정면·측면 두 외곽선으로 메시를 만드는 로프트 모듈.

왜 필요한가
-----------
타원체와 박스를 쌓아 캐릭터를 만들면 정면은 맞출 수 있어도 측면이 계속 어긋난다.
부위마다 깊이(Y)를 따로 정할 방법이 없어서, 앞치마는 뜬 판이 되고 몸통은 공이 된다.

이 모듈은 콘셉트 시트에서 읽어낸 **정면 외곽선**과 **측면 외곽선**을 동시에 만족하는
메시를 만든다. 높이 z마다 단면을 하나씩 놓고, 그 단면의 가로 반지름은 정면 외곽선에서,
앞뒤 깊이는 측면 외곽선에서 가져온다. 두 실루엣이 설계상 항상 맞는다.

좌표 규약 (concept_characters_build.py와 동일)
---------------------------------------------
* 발바닥 z = 0, 위가 +Z
* 정면은 -Y. 즉 얼굴은 -Y를 본다
* 좌우는 X. 캐릭터 기준 왼쪽이 +X

외곽선 표 읽는 법
-----------------
front = [(z, half_x), ...]        z에서의 가로 반지름
side  = [(z, front_y, back_y), ...]  z에서 앞쪽(-Y) 거리와 뒤쪽(+Y) 거리. 둘 다 양수
offset= [(z, y_shift), ...]        선택. 단면 전체를 앞뒤로 민다(머리를 앞으로 빼는 등)

z는 오름차순으로 적는다. 표에 없는 z는 이웃한 두 점 사이를 선형 보간한다.
표의 z 범위 바깥은 가장 가까운 끝값을 그대로 쓴다.

단면 모양
---------
exponent 로 조절한다.
* 2.0 : 타원. 머리·팔다리처럼 둥근 부위
* 3.0 : 모서리가 살짝 선다. 몸통
* 4.0 이상 : 거의 사각. 앞치마·상자형 의상

앞뒤 깊이를 다르게 줄 수 있으므로 "앞은 평평하고 뒤는 둥근" 앞치마도 표현된다.
"""

import math

import bpy


def _sample(table, z, count):
    """z 위치에서 표를 선형 보간한다. table 은 (z, v1, v2, ...) 튜플의 오름차순 목록."""
    if not table:
        raise ValueError("빈 외곽선 표입니다.")
    if z <= table[0][0]:
        return table[0][1:1 + count]
    if z >= table[-1][0]:
        return table[-1][1:1 + count]
    for i in range(len(table) - 1):
        z0, z1 = table[i][0], table[i + 1][0]
        if z0 <= z <= z1:
            span = z1 - z0
            t = 0.0 if span <= 1e-9 else (z - z0) / span
            lo, hi = table[i], table[i + 1]
            return tuple(lo[1 + k] + (hi[1 + k] - lo[1 + k]) * t for k in range(count))
    return table[-1][1:1 + count]


def _ring(half_x, front_y, back_y, x_shift, y_shift, z, segments, exponent):
    """한 높이의 단면 정점을 만든다. exponent 가 클수록 각진다."""
    power = 2.0 / max(exponent, 0.2)
    points = []
    for i in range(segments):
        angle = 2.0 * math.pi * i / segments
        cos_a, sin_a = math.cos(angle), math.sin(angle)
        x = half_x * math.copysign(abs(cos_a) ** power, cos_a) + x_shift
        depth = back_y if sin_a >= 0.0 else front_y
        y = depth * math.copysign(abs(sin_a) ** power, sin_a) + y_shift
        points.append((x, y, z))
    return points


def loft(name, front, side, center=None, rings=16, segments=16, exponent=2.0,
         cap_bottom=True, cap_top=True, smooth=False):
    """정면·측면 외곽선으로 닫힌 메시를 만들고 오브젝트를 돌려준다.

    center 는 단면 중심이 지나는 길이다. [(z, x이동, y이동), ...] 로 적는다.
    수직선이 아니라 휘어진 부위(늘어지며 안으로 말리는 귀, 굽은 꼬리)를 만들 때 쓴다.
    생략하면 중심이 (0, 0) 수직선이다.

    smooth=True 면 부드럽게 셰이딩한다. 시트의 로우폴리 각짐을 살리려면 False 로 둔다.

    재질은 붙이지 않는다. 호출한 쪽에서 finish(obj, key) 로 칠한다.
    """
    z_min, z_max = front[0][0], front[-1][0]
    if z_max <= z_min:
        raise ValueError(f"{name}: 정면 외곽선의 z 범위가 0입니다.")

    verts, faces = [], []
    ring_start = []
    for r in range(rings):
        z = z_min + (z_max - z_min) * r / (rings - 1)
        (half_x,) = _sample(front, z, 1)
        front_y, back_y = _sample(side, z, 2)
        x_shift, y_shift = _sample(center, z, 2) if center else (0.0, 0.0)
        ring_start.append(len(verts))
        verts.extend(_ring(half_x, front_y, back_y, x_shift, y_shift, z, segments, exponent))

    for r in range(rings - 1):
        a, b = ring_start[r], ring_start[r + 1]
        for i in range(segments):
            j = (i + 1) % segments
            faces.append((a + i, a + j, b + j, b + i))

    if cap_bottom:
        faces.append(tuple(range(ring_start[0] + segments - 1, ring_start[0] - 1, -1)))
    if cap_top:
        last = ring_start[-1]
        faces.append(tuple(range(last, last + segments)))

    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(verts, [], faces)
    mesh.validate()
    if smooth:
        for polygon in mesh.polygons:
            polygon.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def mirrored(name, front, side, x_offset, center=None, **kwargs):
    """좌우 한 쌍을 만든다. front 의 half_x 는 부위 자체의 반지름이고,
    x_offset 만큼 좌우로 민 두 개를 돌려준다. 귀·팔처럼 몸 바깥에 붙는 부위용.

    center 의 x 이동은 오른쪽에서 부호가 뒤집힌다. 그래야 양쪽이 대칭으로 휜다.
    """
    made = []
    for side_sign, tag in ((1, "L"), (-1, "R")):
        local_center = center
        if center and side_sign < 0:
            local_center = [(row[0], -row[1], row[2]) for row in center]
        obj = loft(f"{name}_{tag}", front, side, center=local_center, **kwargs)
        obj.location.x = side_sign * x_offset
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
        obj.select_set(False)
        made.append(obj)
    return made


def outline_extent(front, side):
    """외곽선이 실제로 차지하는 (x, y, z) 범위. 배치 검산용."""
    half_x = max(row[1] for row in front)
    front_y = max(row[1] for row in side)
    back_y = max(row[2] for row in side)
    return (half_x, front_y, back_y, front[0][0], front[-1][0])
