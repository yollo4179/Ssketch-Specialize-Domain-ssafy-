# 캐릭터 반입 파이프라인

외부에서 받은 치비 캐릭터 모델을 **조종 가능한 캐릭터**로 만드는 절차입니다.
Bunny로 실제로 끝까지 해보며 정리했고, 그 과정에서 밟은 함정을 전부 적었습니다.

새 모델을 받으면 이 문서 순서대로 진행합니다. §5(함정)를 먼저 읽으면 시간을 크게 아낍니다.

---

## 0. 필요한 것

- Blender (헤드리스 실행). 현재 `C:\Program Files\Blender Foundation\Blender 5.1\blender.exe`
- 원본 모델 (.blend 또는 .fbx)
- 공용 모듈 `Tools/Blender/chibi_rig.py` — 리깅·웨이트·애니메이션·반출이 전부 여기 있습니다

참고 구현: `Tools/Blender/bunny_prepare.py`, `bunny_build.py`
(BlackCat은 **손대지 않습니다** — 사용자 지시로 동결)

---

## 1. 먼저 재고, 그 다음에 만든다

**이 파이프라인의 핵심 규칙입니다.** 관절 위치·다리 길이·보폭을 눈대중으로 잡으면 반드시
틀립니다. 실제로 다리 위치를 세 번 틀렸고 매번 원인이 달랐습니다(§5.3).

모델을 열면 **가장 먼저 형태를 측정**합니다.

```python
# 높이별 가로폭 → 목(가장 좁은 곳), 머리 구간, 다리가 갈라지는 높이를 찾습니다
for z0 in range(...):
    band = [c for c in coords if z0 <= c.z < z0 + step]
    width = max(x) - min(x)
    depth = max(y) - min(y)
```

Bunny 실측 예 (키 1.65m 정규화 기준):

| 구간 | z | 특징 |
|---|---|---|
| 발 | 0.00~0.14 | 폭 0.43~0.50, **깊이 0.20**(앞으로 뻗음), y 중심 −0.14 |
| 몸통 | 0.14~0.50 | 깊이 0.58(꼬리 포함), **y 중심 0.00** |
| 목 | 0.51 | 가장 좁음(폭 0.252) |
| 머리 | 0.53~1.10 | 가장 넓은 곳 z 0.82 |
| 귀 | 1.10~1.65 | 얇음(깊이 0.13) |

**여기서 이미 중요한 걸 알 수 있습니다**: 몸은 가운데 있고 발만 앞으로 나와 있습니다.
다리와 발의 앞뒤 위치가 다릅니다.

---

## 2. 준비 단계 (`*_prepare.py`)

원본을 게임용으로 정리하고, **측정값을 메시에 실어** 다음 단계로 넘깁니다.

1. **가져오기 + 모디파이어 굽기** — Geometry Nodes 등이 걸려 있으면 실제 지오메트리로
   (`bpy.ops.object.convert(target="MESH")`)
2. **정면을 −Y로** 회전. Bunny 원본은 −X를 보고 있었습니다
3. **키 1.65m로 정규화** — 플레이어(`CharacterController height 1.65`)와 맞춥니다
4. **좌우·앞뒤 중심 맞추기** — 전체 bbox가 아니라 **몸통 구간**으로. 귀가 비대칭이면
   몸이 치우칩니다(실측 0.038m 치우쳐 있었음)
5. **폴리곤 예산까지 데시메이트** — 6,000 삼각형. Bunny는 90,380 → 5,998이고 얼굴·귀·
   휘스커가 잘 버팁니다
6. **다리 만들기** (필요한 경우, §3)
7. **커스텀 프로퍼티로 측정값 저장** — 다음 단계가 수치를 다시 적지 않도록

```python
obj["leg_hip_z"] = ...      # 최종 공간 좌표로 저장
obj["leg_knee_z"] = ...
obj["leg_ankle_z"] = ...
obj["leg_y_hip"] = ...      # 다리 앞뒤
obj["leg_toe_y"] = ...      # 발 앞뒤 (다리와 다름!)
obj["leg_side_x"] = ...
obj["leg_shrink"] = ...     # 리깅이 몸통 본에 적용할 배율
obj["leg_low_z"] = ...
```

> **수치를 두 파일에 적지 마세요.** 한쪽만 고치면 관절이 살 밖으로 나갑니다.

---

> **원본 모델이 없고 콘셉트 시트만 있다면** 이 문서 대신
> [`CONCEPT_SHEET_MODELING.md`](CONCEPT_SHEET_MODELING.md)에서 시작하세요.
> 턴어라운드 시트의 정면·측면 외곽선으로 메시를 절차적으로 만드는 방법을 다룹니다.
> 형태가 나온 뒤 아래 4절(리깅)부터 이 문서로 돌아오면 됩니다.

## 3. 다리가 짧은 모델 — 새로 만들기

치비 모델은 다리가 키의 10% 남짓인 경우가 많습니다. 그러면 **한 주기 보폭이 이동 속도를
절대 못 따라가** 발이 미끄러집니다.

**세로로 늘리지 마세요.** 뭉툭한 발 덩어리가 그대로 늘어나 다리도 발도 아닌 게 됩니다.
원본 다리를 **잘라내고** 새로 만듭니다.

```python
chibi_rig.cut_below(obj, LEG_CUT_Z)          # 원본 다리 덩어리 제거
chibi_rig.tapered_tube(...)                   # 허벅지 → 무릎 → 발목
chibi_rig.rounded_box(...)                    # 발 (앞으로)
chibi_rig.join_into(obj, parts)
```

- **다리 앞뒤 = 몸통 무게중심**(엉덩이 높이 구간에서), **발 앞뒤 = 원본 발 무게중심**
- 다리가 아래로 자란 만큼 키가 커지므로 **균등 축소**로 1.65m에 맞춥니다
  (세로로 압축하면 머리가 찌그러집니다)
- 새 지오메트리에 **몸통 재질을 물려주세요**(§5.5)

Bunny 결과: 다리 키의 10% → 25%, 보폭 0.150 → 0.436 m/s

---

## 4. 리깅 단계 (`*_build.py`)

`chibi_rig` 모듈을 씁니다. 캐릭터마다 다른 건 **본 좌표와 몇 개의 수치뿐**입니다.

```python
rig = chibi_rig.build_armature(bones, name="...")
chibi_rig.bind_weights(mesh, rig, bones,
                       rigid_above_z=...,    # 이 위는 통째로 head 본 (머리·귀·눈)
                       leg_top_z=...,        # 이 아래만 다리 본
                       arm_region=(min|x|, z0, z1))   # 팔이 몸통과 붙어 있으면 필수
chibi_rig.build_walk_ik(rig, hip_z, knee_z, ankle_z, step=..., lift=...)
chibi_rig.build_idle(rig)
chibi_rig.build_carry(rig)      # 두 손으로 들기
chibi_rig.build_draw(rig)       # 그리기
chibi_rig.build_hold_item(rig)  # 아이템 든 자세
chibi_rig.build_pick_up(rig)    # 집는 순간 (루프 아님!)
chibi_rig.export_fbx(path, mesh, rig)
```

### 본 이름 규약 (공용 모듈이 이 이름을 찾습니다)

```
root · hip · belly · chest · neck · head
arm_L/R · forearm_L/R · hand_L/R
thigh_L/R · shin_L/R · foot_L/R
tail_1..N (선택)
```

### 걷기는 반드시 IK로

관절 각도만 키프레임하면 **디딘 발이 등속으로 뒤로 가지 않아** 스케이트처럼 보입니다
(실측 프레임당 이동량이 7.3배까지 차이). 발 경로를 먼저 정하고 관절을 역기구학으로
풉니다 → 편차 1.5배.

---

## 5. 함정 (전부 실제로 밟았습니다)

### 5.1 캐릭터가 떠 있다 → CharacterController
`skinWidth`(기본 0.08)만큼 지면에서 뜬 채로 멈춥니다. **7.5cm 떠 있었습니다.**

```
멈추는 높이 = skinWidth − (center.y − height/2)
해결: skinWidth 0.03 (반지름의 10%), center.y = height/2 + skinWidth = 0.855
```

> 애니메이션을 아무리 고쳐도 안 됩니다. **지면까지 레이캐스트로 재야** 보입니다 —
> "정지 대비 걷는 중 변화"만 재면 둘 다 떠 있어서 정상으로 보입니다.

### 5.2 걸을 때만 뜬다 → 굽힌 다리
다리를 굽혀 세우면 발이 정지 자세보다 올라갑니다. 그만큼 **몸을 내려야** 합니다.
`root.location`의 **세로축은 Y**입니다(본이 위를 향하므로 로컬 Y가 위). Z에 넣으면
7%만 먹힙니다 — 반드시 측정해서 확인하세요.

### 5.3 다리가 몸통과 어긋난다 (세 번 틀림)
| 시도 | 결과 | 원인 |
|---|---|---|
| 몸통 bbox 중앙 | 5.3cm 뒤 | **꼬리가 bbox를 뒤로 늘림** |
| 원본 다리 위치 측정 | 3.3cm 앞 | 원본엔 다리가 없고 **앞으로 뻗은 발만** 있었음 |
| 자르는 높이 기준 무게중심 | 3.3cm 앞 | 재는 구간이 **최종 엉덩이 높이와 다름** |
| **새 엉덩이 높이의 몸통 무게중심** | **2.0cm** | ✔ |

### 5.4 팔·다리를 흔들면 몸통이 뭉개진다
치비는 팔·다리가 몸통과 **한 덩어리로 붙어** 있어서, 거리 기반 웨이트가 몸통 살을
사지 본에 줍니다. `leg_top_z` / `arm_region`으로 **영역을 갈라야** 합니다.

### 5.5 새로 만든 부위만 하얗다
재질이 없어서입니다. 원본이 재질을 여러 개 쓰므로(Bunny는 5개) **몸통 높이 구간에서
면적이 가장 넓은 재질**을 찾아 물려줍니다. 아무거나 고르면 귀 안쪽 분홍색이 칠해집니다.

### 5.6 Blender 5.x API
- `nodes["Principled BSDF"]` → KeyError. 타입(`BSDF_PRINCIPLED`)으로 찾기
- 렌더 엔진은 `BLENDER_EEVEE`
- 슬롯 기반 액션이라 **`action.fcurves`가 없습니다**
- 미러 모디파이어는 **오브젝트 원점 기준** — 원점이 x≠0이면 제자리에 겹칩니다

### 5.7 FBX 반출
```python
axis_forward="-Z", axis_up="Y"          # Blender −Y 정면 → Unity +Z 정면
apply_scale_options="FBX_SCALE_ALL"     # 없으면 Unity에서 스케일 100이 남음
bake_space_transform=False              # 리깅이 있으면 켜면 본이 틀어짐
use_mesh_modifiers=False                # 아머처 모디파이어를 구우면 안 됨
add_leaf_bones=False
```
**액션이 걸린 채 내보내면 그 프레임이 바인드 포즈가 됩니다** — 직전에
`rig.animation_data.action = None`.

---

## 6. Unity 반입

### 6.1 임포트 설정
```csharp
importer.animationType = Generic;
// 클립 이름에서 "RigName|" 접두사 제거, 루프 켜기
// PickUp만 루프 끄기 — 켜면 집는 동작을 무한 반복합니다
```

### 6.2 컨트롤러 (2 레이어)

**Base Layer (하체)** — `Idle` ↔ `Walk`, 조건 `Speed > 0.02`
**UpperBody (팔)** — 아바타 마스크로 **팔 본만** 켜서 걷기와 동시에 나오게

```
파라미터: Speed Horizontal Vertical OnDash OnJump OnGround OnBaseAttack
          IsCarrying IsDrawing HasItem OnPickUp WalkSpeedMultiplier
상태: None · Carry · Draw · HoldItem · PickUp(AnyState에서 진입, 시간 후 None)
```

> **상체 레이어의 기본 가중치는 0이어야 합니다.** 1로 두면 모션 없는 `None` 상태가
> 팔을 기본 자세로 덮어써서 **걷기의 팔 스윙이 통째로 지워집니다.**
> `PlayerUpperBodyAnimator`가 필요할 때만 1로 올립니다.

### 6.3 프리팹

`PF_<이름>Player` — 유니티짱과 **같은 부품 구성**:
```
CharacterController(height 1.65, radius 0.30, skinWidth 0.03, center.y 0.855)
PlayerInputReader · CharacterMotor · PlayerAnimatorDriver
OfflinePlayerController · LocalFirstPersonVisibility · PoolableObject
CharacterRig(_visualRoot, _animator, _head, _leftHand, _rightHand)
자식: <이름>Visual (Animator + LocomotionAnimatorSync) · CameraTarget(y 1.35)
```

FBX를 **언팩하지 말고** 그대로 저장해 Variant로 만드세요. 언팩하면 모델을 다시 구워도
프리팹이 옛 메시를 물고 있습니다.

### 6.4 등록
1. `ePrefabId`에 `LOCAL_PLAYER_<이름>` 추가
2. `PrefabCatalog.asset`에 프리팹 연결
3. `InGameEntryPoint`의 **"조종할 캐릭터"**에서 선택 (코드 수정 불필요)

> 프리팹 에셋을 다시 만들면 카탈로그 참조가 **끊깁니다.** 재생성 후 반드시 다시 연결.

### 6.5 발이 미끄러지지 않게
`LocomotionAnimatorSync`의 `_authoredSpeed`에 **클립에서 실측한 보폭**을 넣습니다.
기하학 추정은 5% 정도 틀립니다.

```
재생배속 = 이동속도 ÷ 한 주기 보폭
Match Movement Exactly = ON  → 미끄러짐 0
```

이름은 `LocalPlayer_UnityChan`을 **유지**하세요 — 무기 코드가
`GameObject.Find("LocalPlayer_UnityChan")`으로 플레이어를 찾습니다.

---

## 7. 검증 (눈대중 금지)

| 항목 | 재는 법 | 합격 |
|---|---|---|
| 떠 있음 | 메시 최저점 − 지면 레이캐스트 | 0 ± 1cm |
| 다리 정렬 | 다리 본 z − 엉덩이 높이 몸통 무게중심 z | ±2cm |
| 발 미끄러짐 | 디딤 구간 프레임당 이동량의 최대/최소 | 2배 이내 |
| 보폭 | 디딤 중 발이 뒤로 간 거리 × 2 ÷ 클립 길이 | 설정값과 ±3% |
| 폴리곤 | 삼각형 수 | 6,000 이하 |
| 스케일 | 프리팹 인스턴스의 `lossyScale` | (1,1,1) |

**렌더도 반드시 보세요.** 수치가 다 맞아도 형태가 어색할 수 있습니다 — 실제로 측면
렌더에서만 드러난 문제가 여러 번 있었습니다.

---

## 8. 알려진 한계

- 원본이 "몸이 발 위에 바로 앉은" 구조면 다리를 붙여도 **골반 전환부가 어색**합니다.
  매끄럽게 하려면 골반을 부풀려 잇는 작업이 따로 필요합니다.
- 점프·공격 클립이 없습니다. `OnJump`/`OnBaseAttack` 파라미터는 선언만 돼 있습니다.
- 손에 무기를 쥐는 처리는 없습니다. 무기는 `HeldItemUtility` 소켓(몸통/카메라 기준)에
  붙습니다.

---

*작성 2026-09-01, Bunny 반입 작업 기준. 참고: `Tools/Blender/{chibi_rig,bunny_prepare,bunny_build}.py`*
