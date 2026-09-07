"""치비 캐릭터 공용 리깅·애니메이션·반출 모듈.

BlackCat을 만들면서 검증된 절차를 캐릭터마다 다시 쓰지 않으려고 뺐습니다. 캐릭터가
달라져도 바뀌는 것은 <b>본 좌표와 몇 개의 수치</b>뿐이고, 나머지(웨이트 계산, 걷기 구성,
FBX 규격)는 같습니다.

새 캐릭터 추가 절차:
    1. 메시를 정리한다 — 정면 −Y, 키 1.65m, 피벗 발바닥, 폴리곤 예산 안
    2. 형태에서 관절 위치를 <b>측정</b>해 BONES를 적는다 (눈대중 금지)
    3. build_armature → bind_weights → build_walk/idle → export_fbx

BlackCat(blackcat_build.py)은 아직 이 모듈을 쓰지 않습니다 — 이미 검증이 끝난 에셋이라
건드리지 않았습니다. 세 번째 캐릭터를 만들 때 같이 옮기는 편이 안전합니다.
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector, Matrix


# ------------------------------------------------------------------ 지오메트리

def tapered_tube(name, points, radii, segments=10):
    """중심선을 따라 굵기가 변하는 관입니다. 다리·팔처럼 <b>굵다가 가늘어지며 휘는</b>
    부위에 씁니다 — 상자를 늘리면 휘는 곳에서 단면이 찌그러집니다."""
    verts, faces = [], []
    count = len(points)
    for i in range(count):
        center = Vector(points[i])
        if i == 0:
            forward = Vector(points[1]) - center
        elif i == count - 1:
            forward = center - Vector(points[-2])
        else:
            forward = Vector(points[i + 1]) - Vector(points[i - 1])
        forward.normalize()
        helper = Vector((1, 0, 0)) if abs(forward.x) < 0.9 else Vector((0, 0, 1))
        right = forward.cross(helper).normalized()
        up = right.cross(forward).normalized()
        for sgm in range(segments):
            angle = 2.0 * math.pi * sgm / segments
            verts.append(center + (right * math.cos(angle) + up * math.sin(angle)) * radii[i])

    for i in range(count - 1):
        for sgm in range(segments):
            a = i * segments + sgm
            b = i * segments + (sgm + 1) % segments
            faces.append([a, b, b + segments, a + segments])
    faces.append(list(range(segments))[::-1])
    faces.append(list(range((count - 1) * segments, count * segments)))

    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([tuple(v) for v in verts], [], faces)
    mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def rounded_box(name, size, location, cuts=1, levels=1):
    """서브디비전으로 모서리가 죽는 상자입니다. 발처럼 뭉툭한 덩어리에 씁니다."""
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    obj = bpy.context.active_object
    obj.name = name
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    bmesh.ops.subdivide_edges(mesh, edges=mesh.edges[:], cuts=cuts, use_grid_fill=True)
    mesh.to_mesh(obj.data)
    mesh.free()
    obj.data.transform(Matrix.Diagonal(Vector(size)).to_4x4())
    modifier = obj.modifiers.new("Subdivision", "SUBSURF")
    modifier.levels = modifier.render_levels = levels
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    return obj


def cut_below(obj, z):
    """z 아래 지오메트리를 잘라냅니다. 원본의 뭉툭한 다리 덩어리를 걷어낼 때 씁니다."""
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    doomed = [v for v in mesh.verts if v.co.z < z]
    bmesh.ops.delete(mesh, geom=doomed, context="VERTS")
    mesh.to_mesh(obj.data)
    mesh.free()


def join_into(target, parts):
    """부품들을 대상 메시에 합칩니다."""
    bpy.ops.object.select_all(action="DESELECT")
    target.select_set(True)
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.join()
    return bpy.context.view_layer.objects.active


# ------------------------------------------------------------------ 아머처

def build_armature(bones, name="Rig"):
    """(이름, 머리, 꼬리, 부모) 목록으로 본을 세웁니다.

    본의 로컬 X가 월드 X를 향하도록 롤을 맞춥니다. 이렇게 해야 "X축 회전 = 앞뒤 스윙"이
    됩니다 — 기본 롤로 두면 다리에 준 스윙이 옆으로 벌어지는 회전이 되어, 걷기를 만들어도
    다리가 안 움직이는 것처럼 보입니다.
    """
    data = bpy.data.armatures.new(name)
    rig = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(rig)

    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")

    created = {}
    for bone_name, head, tail, parent in bones:
        bone = data.edit_bones.new(bone_name)
        bone.head = Vector(head)
        bone.tail = Vector(tail)
        if parent is not None:
            bone.parent = created[parent]
            bone.use_connect = (Vector(head) - created[parent].tail).length < 1e-6
        bone.align_roll(Vector((0.0, 1.0, 0.0)))
        created[bone_name] = bone

    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


# ------------------------------------------------------------------- 웨이트

def _distance_to_bone(point, head, tail):
    axis = tail - head
    length_squared = axis.length_squared
    if length_squared < 1e-12:
        return (point - head).length
    t = max(0.0, min(1.0, (point - head).dot(axis) / length_squared))
    return (point - (head + axis * t)).length


def bind_weights(mesh_obj, rig, bones, rigid_above_z, leg_top_z=None,
                 arm_region=None, rigid_bone="head", rigid_group=None):
    """
    정점마다 가까운 본 세 개에 가중치를 나눠 줍니다.

    Blender의 자동 웨이트(본 히트)를 쓰지 않는 이유: 눈·휘스커처럼 <b>떨어진 섬</b>이 있으면
    실패하기 쉽고, 배경 실행에서는 실패해도 조용히 넘어갑니다. 거리 기반은 실패하지 않고
    결과를 예측할 수 있습니다.

    <paramref name="rigid_above_z"/> 위쪽은 통째로 한 본에 묶습니다 — 머리는 단단한
    덩어리라 변형되면 안 됩니다. 걸을 때 눈이나 귀가 출렁이면 그것만으로 망가져 보입니다.

    <paramref name="leg_top_z"/>는 다리와 몸통을 <b>높이로</b> 가릅니다. 치비 캐릭터는
    몸통이 다리보다 훨씬 넓어서, 거리만으로 고르면 <b>몸통 옆구리 살이 다리 본에
    끌려갑니다</b> — 실제로 토끼 몸통이 통째로 뭉개졌습니다. 이 높이 위쪽 정점은 다리
    본을 후보에서 빼고, 아래쪽은 다리 본과 hip만 씁니다.

    <paramref name="arm_region"/> = (최소 |x|, z 최소, z 최대). 팔이 몸통에 <b>붙어 있는</b>
    캐릭터에서 같은 이유로 필요합니다 — 이 영역 밖 정점은 팔 본을 쓰지 않습니다. 없으면
    팔을 흔들 때 몸통이 통째로 전단됩니다(토끼에서 실제로 그랬습니다).

    <paramref name="rigid_group"/>는 rigid_above_z 아래로 내려오지만 <b>머리에 붙어 함께
    움직여야 하는</b> 정점들의 그룹 이름입니다. 늘어진 귀가 그렇습니다. Dog의 귀는 z 0.70까지
    내려와 기준(0.96) 아래라, 이 지정이 없으면 정점의 40% 정도가 목·가슴에 묶여 <b>머리를
    돌릴 때 귀 아래쪽만 뒤처집니다</b>.

    처음에는 (최소 |x|, z 범위) 박스로 골랐는데, 귀를 시트 길이만큼 늘이자 그 범위가 팔과
    겹쳐 <b>어떤 임계값으로도 둘을 가를 수 없게</b> 됐습니다. 어느 정점이 귀인지는 만들 때
    이미 알고 있으므로, 그때 표시해 두고 여기서 그대로 읽습니다.
    """
    segments = [(n, Vector(h), Vector(t)) for n, h, t, _ in bones if n != "root"]
    leg_names = {n for n, _, _ in segments
                 if n.startswith(("thigh_", "shin_", "foot_"))}
    arm_names = {n for n, _, _ in segments
                 if n.startswith(("arm_", "forearm_", "hand_"))}
    groups = {n: mesh_obj.vertex_groups.new(name=n) for n, _, _ in segments}
    marker = mesh_obj.vertex_groups.get(rigid_group) if rigid_group else None
    rigid_indices = set()
    if marker is not None:
        rigid_indices = {vertex.index for vertex in mesh_obj.data.vertices
                         if any(entry.group == marker.index for entry in vertex.groups)}

    for vertex in mesh_obj.data.vertices:
        point = vertex.co
        if point.z >= rigid_above_z:
            groups[rigid_bone].add([vertex.index], 1.0, "REPLACE")
            continue

        if vertex.index in rigid_indices:
            groups[rigid_bone].add([vertex.index], 1.0, "REPLACE")
            continue

        if leg_top_z is None:
            candidates = segments
        elif point.z >= leg_top_z:
            candidates = [s for s in segments if s[0] not in leg_names]
        else:
            candidates = [s for s in segments if s[0] in leg_names or s[0] == "hip"]

        if arm_region is not None and arm_names:
            min_abs_x, arm_z0, arm_z1 = arm_region
            in_arm = (abs(point.x) >= min_abs_x and arm_z0 <= point.z <= arm_z1)
            if not in_arm:
                candidates = [s for s in candidates if s[0] not in arm_names]
            if not candidates:
                candidates = [s for s in segments if s[0] not in arm_names and s[0] not in leg_names]

        ranked = sorted(((_distance_to_bone(point, h, t), n) for n, h, t in candidates),
                        key=lambda item: item[0])[:3]
        # 거리의 네제곱 반비례 — 대부분 가장 가까운 본을 따르되 관절에서만 섞입니다.
        weights = [(n, 1.0 / max(d, 1e-4) ** 4) for d, n in ranked]
        total = sum(w for _, w in weights)
        for n, w in weights:
            groups[n].add([vertex.index], w / total, "REPLACE")

    if marker is not None:
        mesh_obj.vertex_groups.remove(marker)

    mesh_obj.parent = rig
    mesh_obj.matrix_parent_inverse = rig.matrix_world.inverted()
    mesh_obj.modifiers.new("Armature", "ARMATURE").object = rig


# --------------------------------------------------------------- 애니메이션

def _key_pose(rig, frame, pose):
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
    action.use_fake_user = True          # 안 걸면 저장/내보내기에서 사라집니다
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = action
    return action


def clear_pose(rig):
    for bone in rig.pose.bones:
        bone.rotation_euler = (0, 0, 0)
        bone.location = (0, 0, 0)


def build_walk(rig, swing=32.0, knee=40.0, ankle=14.0, arm=20.0, bob=0.016,
               tail_bones=()):
    """
    사람 걸음의 네 단계로 만든 걷기입니다(24프레임 = 1주기 = 두 걸음).

      접지  두 발이 앞뒤로 벌어져 땅에 닿음. 몸이 가장 낮다.
      하강  앞발에 체중이 실리며 무릎이 굽어 충격을 흡수.
      통과  뒷발이 올라와 앞발을 스침. 무릎을 접어 발끝을 든다. 몸이 가장 높다.
      상승  디딘 발로 밀어내며 반대쪽이 앞으로 나간다.

    회전 방향: 로컬 X가 월드 X를 향하므로 <b>양수 X 회전이 뒤로</b> 갑니다. "앞으로"는 음수.
    """
    clear_pose(rig)
    action = _make_action(rig, "Walk")

    def leg(tag, thigh_deg, knee_deg, ankle_deg):
        return {f"thigh_{tag}": (-thigh_deg, 0, 0),
                f"shin_{tag}": (knee_deg, 0, 0),
                f"foot_{tag}": (ankle_deg, 0, 0)}

    def pose(front, back, phase, lead):
        merged = {}
        merged.update(leg(front[0], *front[1]))
        merged.update(leg(back[0], *back[1]))
        merged.update({
            "arm_L": (arm * phase, 0, 0), "arm_R": (-arm * phase, 0, 0),
            "forearm_L": (-8, 0, 0), "forearm_R": (-8, 0, 0),
            "hip": (0, 0, 3 * lead), "chest": (0, 0, -2 * lead),
            "head": (1.5, 0, 1 * lead),
        })
        # 꼬리는 마디마다 회전이 누적되므로 하나씩은 아주 작게 줍니다.
        for index, name in enumerate(tail_bones):
            merged[name] = (0, 0, (5 - index) * lead)
        return merged

    steps = [
        (1,  ("L", (swing, 2, -ankle)),               ("R", (-swing, 12, ankle)),            -1,   1,  0.0),
        (4,  ("L", (swing * 0.6, knee * 0.35, -4)),   ("R", (-swing * 0.8, 20, ankle)),      -0.7, 1, -bob * 0.5),
        (7,  ("L", (0, knee * 0.15, 0)),              ("R", (0, knee, -6)),                   0,   0,  bob),
        (10, ("L", (-swing * 0.5, 16, ankle)),        ("R", (swing * 0.7, knee * 0.4, -8)),   0.7, -1, bob * 0.4),
        (13, ("R", (swing, 2, -ankle)),               ("L", (-swing, 12, ankle)),             1,  -1,  0.0),
        (16, ("R", (swing * 0.6, knee * 0.35, -4)),   ("L", (-swing * 0.8, 20, ankle)),       0.7, -1, -bob * 0.5),
        (19, ("R", (0, knee * 0.15, 0)),              ("L", (0, knee, -6)),                   0,   0,  bob),
        (22, ("R", (-swing * 0.5, 16, ankle)),        ("L", (swing * 0.7, knee * 0.4, -8)),  -0.7, 1,  bob * 0.4),
        (25, ("L", (swing, 2, -ankle)),               ("R", (-swing, 12, ankle)),            -1,   1,  0.0),
    ]

    root = rig.pose.bones["root"]
    for frame, front, back, phase, lead, height in steps:
        root.location = (0, 0, height)
        _key_pose(rig, frame, pose(front, back, phase, lead))
    return action


def _solve_leg(back, down, thigh_length, shin_length):
    """무릎이 하나인 다리의 역기구학입니다.

    발을 어디에 둘지 먼저 정하고 <b>거기에 맞는 관절 각도를 계산</b>합니다. 반대로
    관절 각도를 키프레임하고 발 위치를 보간에 맡기면, 디딘 발이 등속으로 뒤로 가지 않고
    가속·감속해서 <b>스케이트처럼 미끄러져 보입니다</b>(실측 프레임당 이동량이 7배까지
    차이 났습니다).

    back  = 엉덩이 기준 뒤쪽 거리(+가 뒤)
    down  = 엉덩이 기준 아래 거리(양수)
    반환  = (허벅지 회전, 무릎 회전) 도 단위. 양수 X 회전이 뒤로 가는 규약입니다.
    """
    reach = math.hypot(back, down)
    limit_max = (thigh_length + shin_length) * 0.999
    limit_min = abs(thigh_length - shin_length) * 1.001 + 1e-5
    reach = min(max(reach, limit_min), limit_max)

    # 코사인 법칙으로 무릎의 내각을 구합니다.
    #   reach² = L1² + L2² − 2·L1·L2·cos(내각)   →   cos(내각) = (L1² + L2² − reach²) / (2·L1·L2)
    # 부호를 뒤집어 쓰면 무릎이 <b>반대로</b> 접혀 다리가 위로 올라갑니다(실제로 175도가 나왔습니다).
    cos_knee = (thigh_length * thigh_length + shin_length * shin_length - reach * reach)         / (2.0 * thigh_length * shin_length)
    knee_interior = math.acos(min(1.0, max(-1.0, cos_knee)))

    # 엉덩이-발 직선이 수직에서 얼마나 기울었는지, 그리고 허벅지가 그 직선에서 얼마나 벌어지는지.
    to_foot = math.atan2(back, down)
    cos_offset = (reach * reach + thigh_length * thigh_length - shin_length * shin_length)         / (2.0 * reach * thigh_length)
    offset = math.acos(min(1.0, max(-1.0, cos_offset)))

    thigh = to_foot - offset
    knee = math.pi - knee_interior          # 곧게 폈을 때 0
    return math.degrees(thigh), math.degrees(knee)


def build_walk_ik(rig, hip_z, knee_z, ankle_z, step=0.40, lift=0.07,
                  arm=18.0, bob=0.018, frames=24, tail_bones=()):
    """
    발 경로를 먼저 정하고 역기구학으로 관절을 푸는 걷기입니다.

    디딤(전반부): 발이 <b>일정한 속도로</b> 뒤로 갑니다. 몸이 그 속도로 앞으로 나가면
                  발은 지면에 붙어 보입니다 — 이게 미끄러짐을 없애는 유일한 조건입니다.
    흔듦(후반부): 발을 들어 앞으로 되돌립니다.

    두 다리는 반 주기 어긋나게 둡니다.
    """
    clear_pose(rig)
    action = _make_action(rig, "Walk")

    thigh_length = hip_z - knee_z
    shin_length = knee_z - ankle_z
    # 기본 높이를 다리 길이의 93%로 둡니다. 100%에 가깝게 세우면 발을 앞뒤로 뻗을 때
    # <b>다리가 닿지 않아</b> IK가 한계로 잘리고, 그 구간에서 발이 목표에서 벗어납니다.
    stand = (hip_z - ankle_z) * 0.93

    # 다리를 굽혀 세우면 발이 정지 자세보다 <b>위로</b> 올라갑니다. 그만큼 몸을 내리지
    # 않으면 캐릭터가 통째로 떠 보입니다(실측 2~3cm 떠 있었습니다).
    drop = (hip_z - ankle_z) - stand

    def leg_pose(tag, phase, rise):
        """phase 0~1. 0~0.5 디딤, 0.5~1 흔듦. rise는 이번 프레임의 몸 상승량."""
        if phase < 0.5:
            u = phase / 0.5
            back = -step * 0.5 + step * u     # 앞 → 뒤, 등속
            # 몸이 올라간 만큼 발을 더 아래로 뻗어야 디딘 발이 제자리에 남습니다.
            down = stand + rise
        else:
            u = (phase - 0.5) / 0.5
            back = step * 0.5 - step * u      # 뒤 → 앞
            down = stand + rise - lift * math.sin(math.pi * u)
        thigh, knee = _solve_leg(back, down, thigh_length, shin_length)
        # 발목은 종아리 기울기를 상쇄해 발바닥을 지면과 나란히 둡니다.
        return {f"thigh_{tag}": (thigh, 0, 0),
                f"shin_{tag}": (knee, 0, 0),
                f"foot_{tag}": (-(thigh + knee), 0, 0)}

    root = rig.pose.bones["root"]
    for index in range(frames + 1):
        phase = (index % frames) / float(frames)
        rise = bob * abs(math.sin(2.0 * math.pi * phase))
        pose = {}
        pose.update(leg_pose("L", phase, rise))
        pose.update(leg_pose("R", (phase + 0.5) % 1.0, rise))

        swing = math.sin(2.0 * math.pi * phase)
        pose.update({
            "arm_L": (-arm * swing, 0, 0), "arm_R": (arm * swing, 0, 0),
            "forearm_L": (-8, 0, 0), "forearm_R": (-8, 0, 0),
            "hip": (0, 0, 3 * swing), "chest": (0, 0, -2 * swing),
            "head": (1.5, 0, 1 * swing),
        })
        for i, name in enumerate(tail_bones):
            pose[name] = (0, 0, (5 - i) * swing)

        # 루트 본의 <b>세로축은 Y</b>입니다(본이 위를 향하므로 로컬 Y가 위). Z에 넣으면
        # 거의 안 움직입니다 — 실측으로 확인했습니다.
        # 굽힌 다리만큼 내리고(-drop), 한 주기에 두 번 오르내립니다.
        root.location = (0, -drop + rise, 0)
        _key_pose(rig, index + 1, pose)

    step_speed = step * 2.0 * (24.0 / frames)   # 한 주기(=두 걸음) 이동 거리 / 1초
    print(f"[리깅] IK 걷기: 한 걸음 {step:.3f}m, 한 주기 {step*2:.3f}m "
          f"→ 기준 보폭 {step_speed:.3f} m/s")
    return action


def build_idle(rig, tail_bones=(), breath=0.006, tail_sway=4.0):
    """대기입니다. 숨 쉬는 정도의 상하 움직임과 꼬리만 천천히 흔듭니다."""
    clear_pose(rig)
    action = _make_action(rig, "Idle")
    root = rig.pose.bones["root"]
    for frame, height, sway in ((1, 0.0, tail_sway), (30, breath, -tail_sway),
                                (60, 0.0, tail_sway)):
        root.location = (0, 0, height)
        pose = {"head": (0, 0, 0)}
        for index, name in enumerate(tail_bones):
            pose[name] = (0, 0, sway * (1.0 - 0.2 * index))
        _key_pose(rig, frame, pose)
    return action


def build_carry(rig, lift=70.0, elbow=38.0, bob=2.5):
    """두 손으로 무언가를 든 자세입니다(그림·아이템 운반).

    상체 전용 레이어에 올릴 것을 전제로 <b>팔만</b> 키프레임합니다 — 다리를 건드리면
    걸으면서 들 수가 없습니다. 완전히 정지해 있으면 죽은 것처럼 보여서 아주 작게 흔듭니다.
    """
    clear_pose(rig)
    action = _make_action(rig, "Carry")
    for frame, sway in ((1, 0.0), (40, bob), (80, 0.0)):
        _key_pose(rig, frame, {
            "arm_L": (-lift, 0, sway), "arm_R": (-lift, 0, -sway),
            "forearm_L": (-elbow, 0, 0), "forearm_R": (-elbow, 0, 0),
            "hand_L": (0, 0, 0), "hand_R": (0, 0, 0),
        })
    return action


def build_draw(rig, reach=78.0, elbow=26.0, stroke=13.0):
    """한 손을 앞으로 뻗어 붓질하는 자세입니다.

    오른팔만 움직이고 왼팔은 내려둡니다. 획을 긋는 느낌은 <b>팔꿈치와 손목의 작은
    왕복</b>에서 나옵니다 — 어깨를 크게 흔들면 붓질이 아니라 팔 휘두르기가 됩니다.
    """
    clear_pose(rig)
    action = _make_action(rig, "Draw")
    for frame, phase in ((1, 1.0), (12, -1.0), (24, 1.0), (36, -1.0), (48, 1.0)):
        _key_pose(rig, frame, {
            "arm_R": (-reach, 0, stroke * 0.35 * phase),
            "forearm_R": (-elbow + stroke * phase, 0, 0),
            "hand_R": (stroke * 0.5 * phase, 0, 0),
            "arm_L": (-8, 0, 0), "forearm_L": (-10, 0, 0), "hand_L": (0, 0, 0),
        })
    return action


def build_hold_item(rig, lift=48.0, elbow=52.0):
    """한 손에 아이템(무기)을 든 자세입니다. 팔을 앞으로 반쯤 들어 올립니다."""
    clear_pose(rig)
    action = _make_action(rig, "HoldItem")
    for frame, sway in ((1, 0.0), (45, 2.0), (90, 0.0)):
        _key_pose(rig, frame, {
            "arm_R": (-lift, 0, sway), "forearm_R": (-elbow, 0, 0), "hand_R": (0, 0, 0),
            "arm_L": (-6, 0, 0), "forearm_L": (-8, 0, 0), "hand_L": (0, 0, 0),
        })
    return action


def build_pick_up(rig, reach=62.0, elbow=30.0):
    """아이템을 집는 <b>순간</b>의 동작입니다(한 번만 재생).

    손을 아래·앞으로 뻗었다가 가슴 쪽으로 거둡니다. 12프레임(0.5초)로 짧게 두는 이유는,
    집는 순간에만 나오고 곧바로 "든 자세"로 넘어가야 하기 때문입니다 — 길면 이미 집은
    뒤에도 팔이 허공을 휘젓습니다.

    <b>이 클립만 루프가 아닙니다.</b> 반입할 때 루프를 끄지 않으면 계속 팔을 뻗습니다.
    """
    clear_pose(rig)
    action = _make_action(rig, "PickUp")
    poses = [
        (1,  {"arm_R": (-6, 0, 0),          "forearm_R": (-8, 0, 0)}),
        (5,  {"arm_R": (-reach, 0, 6),      "forearm_R": (-elbow * 0.4, 0, 0)}),   # 뻗음
        (9,  {"arm_R": (-reach * 0.55, 0, 3), "forearm_R": (-elbow, 0, 0)}),       # 쥐고 당김
        (13, {"arm_R": (-6, 0, 0),          "forearm_R": (-8, 0, 0)}),
    ]
    for frame, pose in poses:
        pose.update({"arm_L": (-6, 0, 0), "forearm_L": (-8, 0, 0),
                     "hand_L": (0, 0, 0), "hand_R": (0, 0, 0)})
        _key_pose(rig, frame, pose)
    return action


def stride_speed(hip_z, ground_z, swing_deg, cycle_seconds=1.0):
    """이 걷기가 재생속도 1.0에서 실제로 나아가는 속도(m/s)입니다.

    이 값을 모르면 이동 속도와 재생 속도를 맞출 수 없고, 그러면 발이 미끄러집니다.
    Unity의 LocomotionAnimatorSync가 이 수치를 기준 속도로 씁니다.
    """
    leg_length = hip_z - ground_z
    step = 2.0 * leg_length * math.sin(math.radians(swing_deg))
    return step * 2.0 / cycle_seconds


# ------------------------------------------------------------------- 반출

def export_fbx(path, mesh_obj, rig):
    """Unity 규격으로 내보냅니다. 여기 옵션 하나하나가 실패에서 나온 것입니다."""
    clear_pose(rig)
    # 액션이 걸린 채 내보내면 그 프레임의 포즈가 바인드 포즈가 됩니다.
    if rig.animation_data is not None:
        rig.animation_data.action = None
    bpy.context.scene.frame_set(1)

    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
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
        apply_scale_options="FBX_SCALE_ALL",  # 안 하면 Unity에서 스케일 100이 남습니다
        global_scale=1.0,
        bake_space_transform=False,           # 리깅이 있으면 켜면 본이 틀어집니다
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False,             # 아머처 모디파이어를 구우면 안 됩니다
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
    )
    print(f"[리깅] FBX: {path}")
    print(f"  본 {len(rig.data.bones)}개  정점그룹 {len(mesh_obj.vertex_groups)}개  "
          f"액션 {len(bpy.data.actions)}개")
