# 그림 위치 동기화 — 설계

> 작성일: 2026-09-21 · 역할 B(Unity 호스트·클라이언트)
> 서버(역할 A) 변경 없음. 2002/2003 은 호스트→서버→게스트 **중계**라 서버는 그대로 나릅니다.

## 1. 지금 무엇이 잘못됐나

**그림의 위치는 네트워크로 흐르지 않습니다.**

```csharp
// HostAuthorityWorldBridge.OnSnapshotCaptured
new HostWorldSnapshotRequest(..., records, Array.Empty<HostBodyStateRecord>());
                                           ^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^
```

`HostBodyStateRecord` 를 **만드는 코드가 코덱(수신 파싱) 외에 없습니다.** 프로토콜에 채널이
있는데 아무도 채우지 않습니다.

그래서 그림은 이렇게 삽니다.

```
낮 종료 → 각 클라이언트가 자기 이젤에서 그림을 독립 생성
          (Painting.CreateFromCanvas — 각자 Rigidbody, 각자 BoxCollider)
            ↓
오가는 것    : 존재(2401) · 소지자/모드(2409) · 소유권(2415)
안 가는 것   : 위치 · 회전 · 속도
            ↓
각자 자기 물리로 떨어뜨리고 구름 → 화면마다 다름
```

캐릭터는 `CharacterStateRecord` 가 매 스냅샷에 실려 호스트 확정 좌표가 옵니다.
**그림만 이 대열에서 빠져 있습니다.**

### 증상 대응표

| 증상 | 이유 |
|---|---|
| 남의 화면에서 그림이 공중에 뜸 | 놓기 확정이 와도 위치가 안 오니 앵커 높이에 남음 |
| 호스트만 자연스러움 | 자기 물리 결과를 그대로 보기 때문 |
| 집에서 원래 자리로 안 돌아감 | 배치를 `House` 가 각자 계산 — 순서가 어긋나면 클라마다 다름 |
| 비호스트에서 그림이 서 있음 | `Painting.ToppleOver` 가 각 클라이언트에서 따로 판정 |

### 실패한 접근 (하지 말 것)

**놓는 순간에만 좌표를 맞추는 방식**을 시도했다가 회귀를 세 번 냈습니다.

- 집에 전시된 그림(`Placed`)까지 확정 좌표로 끌어가 그림이 마을 원점으로 사라짐
- `Rigidbody.Move` 를 동적 바디에 써서 중력이 안 먹고 공중에 정지
- 속도를 0으로 덮어써 던진 그림이 그 자리에 멈춤

**이벤트는 순간이고 발산은 연속입니다.** 한 지점에서 맞춰도 다음 프레임부터 다시 갈라집니다.
연속 동기화가 아니면 풀리지 않습니다.

## 2. 하려는 것

**A. 그림을 스냅샷에 태운다** — 호스트가 `HostBodyStateRecord` 를 그림으로 채웁니다.
**B. 게스트는 그림 물리를 끈다** — 호스트 확정 좌표만 따릅니다.

둘은 한 쌍입니다. A 없이 B 는 그림이 멈추고, B 없이 A 는 두 좌표가 싸웁니다.

### 이미 있는 것 (새로 만들 필요 없음)

| | 상태 |
|---|---|
| 와이어 `BodyStateRecord` (62B) | 있음 |
| 코덱 인코딩·디코딩 | 있음 |
| 게스트 수신 `WorldSnapshotService.ApplyBody` | **있음** — 스테일 tick 방어까지 |
| 조회 `TryGetBody(entityId, out record)` | **있음** |
| 서버 중계 | 있음 (2002 → 2003) |

**호스트가 채우는 쪽과 게스트가 그림에 적용하는 쪽만 없습니다.**

### 비용

그림 4개 × 62바이트 × 30Hz ≈ **7.4KB/s**. 무시할 수준입니다.
한 datagram 상한(`MaximumBodiesPerDatagram`)에도 한참 못 미칩니다.

## 3. 규칙 — 언제 보내고 언제 따르나

그림의 자리를 정하는 주체가 셋이라, **누가 임자인지**를 상태별로 못박습니다.

| 그림 상태 | 자리 임자 | 스냅샷에 싣나 | 게스트 물리 |
|---|---|---|---|
| 들려 있음 (`Carried`) | 운반자 소켓 (각자 계산) | **아니오** | 끔 (앵커에 부착) |
| 집에 전시 (`Placed`) | `House` 실내 이젤 (각자 계산) | **아니오** | 끔 (kinematic) |
| 바닥 (`WorldDynamic`) | **호스트 물리** | **예** | **끔 — 좌표만 따름** |
| 평가 동결 | 평가 연출 | 아니오 | 끔 |

**들려 있거나 걸려 있는 그림은 싣지 않습니다.** 그 자리는 부착 지점에서 결정론적으로
나오므로 좌표를 보내면 오히려 소켓과 싸웁니다. 이것이 지난 회귀의 원인이었습니다.

## 4. 바꾸는 곳

### A. 호스트 — 스냅샷에 싣기

`HostAuthorityWorldBridge.OnSnapshotCaptured` 의 `Array.Empty<HostBodyStateRecord>()` 를
그림 수집 결과로 바꿉니다.

- 대상: `PaintingNetworkBridge` 가 EntityId 로 물고 있는 그림 중 **바닥 상태인 것만**
- 위치·회전·선속도·각속도를 그대로 싣습니다
- 정지한 그림은 보내지 않습니다(속도가 0에 가깝고 직전과 같은 자리면 생략) — 대역보다
  **로그와 처리량을 줄이는 목적**입니다

### B. 게스트 — 좌표 따르기

`PaintingNetworkBridge` 가 매 프레임 `WorldSnapshotService.TryGetBody` 로 자기 그림의
확정 좌표를 받아 적용합니다.

- 게스트의 그림 `Rigidbody` 는 **kinematic** 으로 둡니다 — 자기 물리로 움직이지 않습니다
- 좌표는 바로 대입하지 않고 **짧게 보간**합니다(30Hz 수신 → 렌더 프레임). 튀는 것을 막습니다
- 호스트 자신은 이 경로를 타지 않습니다

### C. `Painting.ToppleOver` 를 게스트에서 끄기

쓰러뜨리기 판정은 물리 결과라 호스트에서만 돌아야 합니다. 게스트에서 돌면 호스트가 보낸
회전과 싸웁니다.

## 5. 확인 방법

| | 보는 법 |
|---|---|
| 놓은 그림이 양쪽에서 같은 자리에 떨어지는가 | 두 화면 비교 |
| 집에 걸린 그림이 제자리에 있는가 | 밤 시작 시 각 집 |
| 들고 있는 동안 소켓에서 안 떨리는가 | 운반 중 관찰 |
| 평가 때 그림이 심사대에 제대로 서는가 | 아침 |
| 대역 | `MaximumBodiesPerDatagram` 대비 실제 전송 수 |

## 6. 하지 않는 것

- **서버 변경 없음.** 2002/2003 은 중계라 그대로 나릅니다
- **다른 동적 물체(로켓 등)는 이번 범위 밖**입니다. 같은 채널로 확장할 수 있지만 그림부터
  안정시킵니다
- **재접속 복구는 범위 밖**입니다. 스냅샷은 현재 상태만 나르므로 늦게 들어온 사람은
  다음 스냅샷부터 맞습니다

## 7. 들고 있는 그림을 "따라가기"가 빼앗는다 (2026-09-21)

A·B 를 넣은 뒤에도 두 증상이 남았습니다. **하나의 원인입니다.**

| 증상 | 누가 보나 |
|---|---|
| 호스트가 떨어진 그림을 주워도 주운 자리에 그대로 있다 | 게스트 |
| 게스트가 던지면 날아가지 않고 자기 자리에 멈춘다 | 게스트 |

### 원인 — 자리의 임자를 로컬 깃발로 판단한다

`FollowConfirmedBodies` 는 "이 그림은 내가 건드리면 안 된다"를 **로컬 상태**로 봅니다.

```csharp
CarryableObject carryable = painting.GetComponent<CarryableObject>();
if (carryable != null && carryable.IsHeld) continue;   // ← 내 손에 있을 때만 true
if (painting.CurrentHouse != null) continue;
```

`CarryableObject.IsHeld` 는 `PlayerInteractor` 가 **자기 손에 들 때만** 세우는 평범한
bool 입니다(`public bool IsHeld { get; set; }`). **남이 들고 있는 그림은 false 입니다.**
그래서 호스트가 든 그림을 게스트가 보면 두 코드가 같은 그림을 두고 싸웁니다.

```
ApplyPlacement        : 확정(2409)을 받아 운반자 앵커에 AttachTo — 확정당 1회
FollowConfirmedBodies : 매 프레임 SetParent(null) 로 떼어내고
                        isKinematic=true 로 굳힌 뒤 스냅샷 좌표로 끌어간다
```

**매 프레임 도는 쪽이 이깁니다.** 붙자마자 떨어집니다.

### 왜 하필 "주운 자리"인가 — 스냅샷 레코드가 지워지지 않는다

호스트는 들린 그림을 스냅샷에서 뺍니다(`CollectFloorBodies` 가 `isKinematic` 이면
건너뜁니다). 그런데 받는 쪽 `WorldSnapshotService._bodies` 는 **한 번 들어온 레코드를
지우지 않습니다.**

```csharp
public bool TryGetBody(uint entityIdentifier, out HostBodyStateRecord body) =>
    _bodies.TryGetValue(entityIdentifier, out body);   // 마지막 값이 영원히 남는다
```

그래서 `TryGetBody` 는 **집기 직전의 바닥 좌표**를 계속 돌려주고, 게스트는 그림을 그
자리로 끌어갑니다. 운반자가 들고 뛰어도 그림은 주운 자리에 붙박입니다.

### 던진 그림이 멈추는 것도 같은 줄에서 나온다

`FollowConfirmedBodies` 는 따라가려고 `isKinematic = true` 로 만듭니다. 되돌리는 곳은
`Detach` 뿐이고 그마저도 확정이 와야 돕니다. 확정과 확정 사이에 이 루프가 한 번이라도
돌면 그림은 **kinematic 인 채로** 남고, 그 상태에서는 속도를 넣어도 움직이지 않습니다.
호스트가 실어 준 투척 임펄스가 버려지는 것이 이것입니다.

### 고치는 방법 — 임자를 서버 확정으로 판단한다

`_objects` 에 이미 권위 있는 답이 있습니다. `WorldObjectState.IsHeld`
(=`HolderEntityIdentifier != 0`)는 **누가 들었든** 참입니다.

- `FollowConfirmedBodies` 는 확정이 "들려 있다"고 하면 건너뜁니다. 로컬
  `CarryableObject.IsHeld` 는 보조로 남깁니다 — 확정이 오기 전 한두 프레임을 메웁니다.
- `CollectFloorBodies`(호스트)도 같은 기준을 씁니다. `isKinematic` 으로 판단하면 붙이기가
  한 번 어긋났을 때 들린 그림을 바닥 물체로 흘려보냅니다.

**`_bodies` 에서 레코드를 지우지는 않습니다.** 지우면 "잠깐 안 보내는 것"과 "사라진 것"을
구분할 수 없습니다. 임자를 제대로 판단하면 낡은 값을 읽을 일 자체가 없습니다.
