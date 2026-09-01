"""Bunny 리깅 · 애니메이션 · Unity 반출.

앞 단계(bunny_prepare.py)가 원본을 정리해 둔 `Art/Bunny/bunny_prepared.blend`를 받아
본을 세우고 걷기/대기를 만들어 FBX로 내보냅니다.

    blender --background --python bunny_build.py -- [--render <폴더>]

본 좌표는 <b>실제 형태에서 측정</b>한 값입니다(bunny_limbs.py). 눈대중으로 잡으면
관절이 살 밖에서 접힙니다.
"""

import bpy
import math
import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import chibi_rig
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
PREPARED = os.path.normpath(os.path.join(HERE, "..", "..", "Art", "Bunny", "bunny_prepared.blend"))
FBX_OUT = os.path.normpath(os.path.join(
    HERE, "..", "..", "Assets", "Game", "Features", "Environment", "Models", "Bunny.fbx"))

# ------------------------------------------------------------ 측정된 해부 치수
#
# bunny_limbs.py 실측(키 1.65m 정규화 기준):
#   발      z 0.00~0.14, 좌우 중심 x ±0.14
#   몸통    z 0.14~0.50 (뒤로 꼬리 y +0.29까지)
#   목      z 0.51 부근이 가장 좁다 (폭 0.252)
#   머리    z 0.53~1.10, 가장 넓은 곳 z 0.82 (폭 0.75)
#   귀      z 1.10~1.65  ← 본을 따로 두지 않고 머리에 묶는다(걷기에 안 쓰임)
#   팔      z 0.30~0.46, 손 x ±0.19

HEAD_RIGID_Z = 0.545        # 이 위는 통째로 head 본에 묶는다(머리·귀·눈·휘스커)

# 실측: 다리가 좌우로 갈라지는 것은 z 0.14 아래뿐입니다. 그 위는 전부 몸통 한 덩어리라,
# 이 높이로 다리와 몸통의 웨이트 영역을 가릅니다(안 그러면 몸통이 다리에 끌려 뭉개집니다).
LEG_TOP_Z = 0.140

# 팔 본을 쓸 수 있는 영역 (최소 |x|, z 최소, z 최대). 몸통 중심 살은 제외해야
# 팔을 흔들어도 몸통이 안 끌려갑니다.
ARM_REGION = (0.098, 0.290, 0.480)
HIP_Z = 0.140
GROUND_Z = 0.030
# 다리가 0.11m뿐이라 크게 흔들면 발이 몸 밖으로 나갑니다. 사람 걸음(32도)보다 작게.
THIGH_SWING = 28.0

BONES = [
    ("root",  (0.000, 0.000, 0.000), (0.000, 0.010, 0.140), None),
    ("hip",   (0.000, 0.010, 0.140), (0.000, 0.010, 0.300), "root"),
    ("belly", (0.000, 0.010, 0.300), (0.000, 0.006, 0.400), "hip"),
    ("chest", (0.000, 0.006, 0.400), (0.000, 0.000, 0.480), "belly"),
    ("neck",  (0.000, 0.000, 0.480), (0.000, 0.000, 0.552), "chest"),
    # 머리는 하나의 단단한 덩어리입니다. 귀·눈·휘스커가 전부 여기 붙습니다.
    ("head",  (0.000, 0.000, 0.552), (0.000, 0.000, 1.100), "neck"),
]

for _side, _tag in ((1, "L"), (-1, "R")):
    BONES += [
        # 팔이 몸통과 붙어 있어(실측: z 0.42~0.46이 덩어리 1) 웨이트를 영역으로 가릅니다
        # (ARM_REGION). 안 그러면 팔을 흔들 때 몸통이 통째로 전단됩니다.
        (f"arm_{_tag}",     (_side * 0.105,  0.000, 0.455), (_side * 0.140, -0.006, 0.400), "chest"),
        (f"forearm_{_tag}", (_side * 0.140, -0.006, 0.400), (_side * 0.162, -0.012, 0.350), f"arm_{_tag}"),
        (f"hand_{_tag}",    (_side * 0.162, -0.012, 0.350), (_side * 0.172, -0.016, 0.305), f"forearm_{_tag}"),
        # 토끼 다리는 바닥 0.11m뿐이라 무릎을 나눌 여지가 없습니다(고양이와 다릅니다).
        (f"thigh_{_tag}",   (_side * 0.140,  0.000, 0.140), (_side * 0.142,  0.000, 0.080), "hip"),
        (f"foot_{_tag}",    (_side * 0.142,  0.000, 0.080), (_side * 0.145, -0.085, 0.030), f"thigh_{_tag}"),
    ]

# 토끼 꼬리는 짧고 둥근 혹이라 <b>본을 두지 않습니다</b>. 처음에는 뒀는데, 몸통 뒤쪽
# 살이 전부 그 짧은 본에 끌려가 등이 뭉개졌습니다. 몸통 본이 그대로 감쌉니다.
TAIL_BONES = ()


def leg_bones(mesh):
    """준비 단계가 만든 <b>실제</b> 다리 지오메트리에 맞춰 다리 본을 만듭니다.

    좌표를 여기서 다시 적지 않고 메시에 실려 온 값을 씁니다 — 두 파일에 같은 수치를
    적으면 한쪽만 고쳤을 때 관절이 살 밖으로 나갑니다.
    """
    hip_z = mesh["leg_hip_z"]
    knee_z = mesh["leg_knee_z"]
    ankle_z = mesh["leg_ankle_z"]
    toe_z = mesh["leg_toe_z"]
    toe_y = mesh["leg_toe_y"]
    side_x = mesh["leg_side_x"]

    # 앞뒤 위치도 메시가 알려준 값을 씁니다(두 파일에 적으면 어긋납니다).
    y_hip = mesh["leg_y_hip"]
    y_knee = mesh["leg_y_knee"]
    y_ankle = mesh["leg_y_ankle"]

    bones = []
    for sign, tag in ((1, "L"), (-1, "R")):
        x = sign * side_x
        bones += [
            (f"thigh_{tag}", (x, y_hip, hip_z),   (x, y_knee, knee_z),  "hip"),
            (f"shin_{tag}",  (x, y_knee, knee_z), (x, y_ankle, ankle_z), f"thigh_{tag}"),
            (f"foot_{tag}",  (x, y_ankle, ankle_z), (x, toe_y, toe_z),   f"shin_{tag}"),
        ]
    return bones, hip_z, toe_z


def parse_render_dir():
    argv = sys.argv
    argv = argv[argv.index("--") + 1:] if "--" in argv else []
    for i, token in enumerate(argv):
        if token == "--render" and i + 1 < len(argv):
            return argv[i + 1]
    return None


def render_frames(rig, out_dir, action_name, frames):
    """걷는 리듬은 수치로 판정할 방법이 없어 프레임을 뽑아 사람이 봅니다."""
    action = bpy.data.actions.get(action_name)
    if action is None:
        return
    if rig.animation_data is None:
        rig.animation_data_create()
    rig.animation_data.action = action

    light_data = bpy.data.lights.new("Key", "AREA")
    light_data.energy, light_data.size = 400, 4.0
    light = bpy.data.objects.new("Key", light_data)
    light.location = (2.4, -3.2, 3.4)
    light.rotation_euler = (math.radians(48), 0, math.radians(38))
    bpy.context.collection.objects.link(light)

    world = bpy.data.worlds.new("World")
    world.use_nodes = True
    next(n for n in world.node_tree.nodes
         if n.type == "BACKGROUND").inputs[0].default_value = (0.22, 0.22, 0.22, 1.0)
    bpy.context.scene.world = world

    camera_data = bpy.data.cameras.new("Camera")
    camera_data.lens = 70
    camera = bpy.data.objects.new("Camera", camera_data)
    bpy.context.collection.objects.link(camera)
    bpy.context.scene.camera = camera

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = scene.render.resolution_y = 640

    target = Vector((0, 0, 0.80))
    angle = math.radians(38)
    camera.location = (target.x + 3.6 * math.sin(angle),
                       target.y - 3.6 * math.cos(angle), target.z + 0.35)
    camera.rotation_euler = (target - Vector(camera.location)).to_track_quat("-Z", "Y").to_euler()

    os.makedirs(out_dir, exist_ok=True)
    for frame in frames:
        scene.frame_set(frame)
        scene.render.filepath = os.path.join(out_dir, f"bunny_walk_{frame:02d}.png")
        bpy.ops.render.render(write_still=True)
        print(f"[Bunny] 프레임 {frame} → {scene.render.filepath}")


def main():
    render_dir = parse_render_dir()
    bpy.ops.wm.open_mainfile(filepath=PREPARED)

    mesh = bpy.data.objects["Bunny"]

    # 몸통 본은 다리를 붙이며 전체가 축소·이동했으므로 같은 변환을 태웁니다.
    shrink = mesh["leg_shrink"]
    low_z = mesh["leg_low_z"]
    to_final = lambda z: (z - low_z) * shrink

    upper = [(name,
              (h[0] * shrink, h[1] * shrink, to_final(h[2])),
              (t[0] * shrink, t[1] * shrink, to_final(t[2])),
              parent)
             for name, h, t, parent in BONES
             if not name.startswith(("thigh_", "shin_", "foot_"))]

    legs, hip_z, toe_z = leg_bones(mesh)
    bones = upper + legs
    leg_top = hip_z                        # 이 아래가 다리 웨이트 영역
    head_rigid = to_final(HEAD_RIGID_Z)
    arm_region = (ARM_REGION[0] * shrink,
                  to_final(ARM_REGION[1]), to_final(ARM_REGION[2]))
    print(f"[Bunny] 새 다리 본: 엉덩이 z={hip_z:.3f} 발끝 z={toe_z:.3f} "
          f"(다리 길이 {hip_z - toe_z:.3f}m)")

    rig = chibi_rig.build_armature(bones, name="BunnyRig")
    chibi_rig.bind_weights(mesh, rig, bones, rigid_above_z=head_rigid,
                           leg_top_z=leg_top, arm_region=arm_region)

    # 발 경로를 먼저 정하고 관절을 역기구학으로 푸는 걷기입니다. 관절 각도만
    # 키프레임하면 디딘 발이 등속으로 안 움직여 스케이트처럼 보입니다.
    knee_z = mesh["leg_knee_z"]
    ankle_z = mesh["leg_ankle_z"]
    chibi_rig.build_walk_ik(rig, hip_z, knee_z, ankle_z,
                            step=(hip_z - ankle_z) * 0.62, lift=(hip_z - ankle_z) * 0.20,
                            arm=14.0, tail_bones=TAIL_BONES)
    chibi_rig.build_idle(rig, tail_bones=TAIL_BONES)
    # 상체 전용 레이어에 올릴 동작들 — 팔만 키프레임하므로 걸으면서도 겹쳐집니다.
    chibi_rig.build_carry(rig)
    chibi_rig.build_draw(rig)
    chibi_rig.build_hold_item(rig)
    chibi_rig.build_pick_up(rig)

    speed = chibi_rig.stride_speed(hip_z, toe_z, THIGH_SWING)
    print(f"[Bunny] 걷기 보폭: 재생속도 1.0에서 {speed:.3f} m/s "
          f"— LocomotionAnimatorSync의 기준 속도로 넣으세요")

    if render_dir:
        render_frames(rig, render_dir, "Walk", (1, 7, 13, 19))

    chibi_rig.export_fbx(FBX_OUT, mesh, rig)

    blend_path = os.path.normpath(os.path.join(HERE, "..", "..", "Art", "Bunny", "bunny_rigged.blend"))
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"[Bunny] 저장: {blend_path}")


if __name__ == "__main__":
    main()
