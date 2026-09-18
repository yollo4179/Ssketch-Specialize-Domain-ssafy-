# 그림 소유권 — 클라이언트 구현 계획

> 작성일: 2026-09-18 · 역할 B(Unity 호스트·클라이언트) 작업
> 서버(역할 A)는 **이미 완성**이며 이 문서는 서버를 바꾸지 않습니다.

## 1. 무엇을 만드는가

| # | 요구 | 한 줄 |
|---|---|---|
| 1 | 남의 그림을 들고 **자기 집에 들어가면 자기 것이 된다** | 집 트리거 → 2414 → 서버가 소유자 교체 → 2415 |
| 2 | **밖에 떨어져 있는 그림에 빛기둥** | 2415의 `Carrier`/`CurrentHouseOwner` 를 보고 클라이언트가 연출 |

> **요구 2는 중간에 바뀌었습니다.** 처음 지시는 "남이 내 그림을 들고 도망가면 빛기둥"
> 이었고 그렇게 구현했지만, 사용자가 **"들고 도망칠 때는 꺼지고 밖에 떨어졌을 때만
> 켜진다"** 로 확정했습니다(2026-09-18). 지금 코드가 그 규칙입니다.
>
> 그래서 기둥은 **주인이 아니라 전원에게** 보입니다 — 도난 경보가 아니라 "주인 없이
> 굴러다니는 그림이 저기 있다"는 표시이기 때문입니다. `StolenArtworkBeacon` 이라는
> 이름은 처음 규칙에서 온 것이라 지금 뜻과 어긋납니다.

## 2. 지금 있는 것 / 없는 것

### 서버 (역할 A — 건드리지 않음)

전부 구현되어 있습니다.

| 위치 | 내용 |
|---|---|
| `PacketIdentifier.h` | `C2SArtworkHouseEntryRequest = 2414`, `S2CArtworkOwnershipNotification = 2415` |
| `HostAuthorityPacket.h` | `C2SArtworkHouseEntryPacket`(35B), `S2CArtworkOwnershipPrefix`(10B), `ArtworkOwnershipRecord`(40B) |
| `HostAuthorityHandler.cpp` | `HandleArtworkHouseEntry` — 방 작업큐로 넘김 |
| `Room.cpp :598` | `AcceptArtworkHouseEntry` — 검증 후 `PublishArtworkOwnership()` |
| `DrawingState.cpp :160` | `EnterArtworkHouse` — **들어간 집의 주인을 새 소유자로 만든다** |
| `HostAuthorityBroadcaster.cpp` | `BroadcastArtworkOwnership` — 방 전원에게 2415 |

**요구 1의 규칙 자체는 서버에 이미 있습니다.** 우리가 할 일은 "그림이 어느 집에
들어갔다"를 서버에 알려 주는 것뿐입니다.

서버가 2414를 받아들이는 조건(`Room::AcceptArtworkHouseEntry`) — **하나라도 어긋나면
조용히 버려집니다**:

- 보낸 사람이 **현재 호스트**여야 한다 (`HostAuthoritySourceRequirement::CurrentHost`)
- `GameLoopStatus::Running` 이고 **`GameLoopPhase::Night`** 여야 한다
- `GameLoopId` / `Round` 가 서버의 현재 값과 같아야 한다
- `Sequence != 0` 이고 **그 그림에 대해 직전보다 커야 한다** (per-object 단조 증가)
- `houseOwner` 가 0(집 밖)이거나 방에 있는 플레이어여야 한다

### 클라이언트 (역할 B — 우리 몫)

| | 상태 |
|---|---|
| 패킷 2414/2415 | **없음.** `ePacketId` 가 2409에서 끊긴다 |
| 소유권 권위 | **로컬뿐.** `IPaintingAuthority` 구현체는 `LocalPaintingAuthority` 하나 |
| 집 트리거 | `House` 가 `SphereCollider` 배달 존을 갖고 있으나 **들려 있는 그림은 무시**한다 (`OnTriggerStay`) |
| EntityId ↔ PlayerId | `EntityIdRegistry.TryGetPlayerIdentifier` 있음 ✔ |
| ArtworkId(u64) | 평가 경로에서만 안다. **그림 오브젝트와의 대응표가 없다** ← 가장 큰 구멍 |
| 빛기둥 VFX | 없음. 쓸 만한 서드파티 프리팹도 없어 **절차적으로 만든다**(`House.BuildFlag` 선례) |

## 3. 와이어 (서버 구조체에서 유도)

바이트 배치는 서버 `HostAuthorityPacket.h` 의 `#pragma pack(1)` 구조체와
`static_assert` 크기에서 그대로 나옵니다. 헤더는 `TCPPacketHeader`(4B: `uint16 size`,
`uint16 packetId`)이며 **8B `HostTCPPacketHeader` 가 아닙니다.**

### 2414 `C2SArtworkHouseEntryRequest` — payload 31 B

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 4 | `uint32` | `RoomIdentifier` |
| 4 | 4 | `uint32` | `WorldEpoch` |
| 8 | 4 | `uint32` | `AuthorityEpoch` |
| 12 | 4 | `uint32` | `GameLoopId` |
| 16 | 1 | `uint8` | `Round` |
| 17 | 2 | `uint16` | `ObjectEntityIdentifier` (그림 오브젝트) |
| 19 | 8 | `uint64` | `HouseOwnerPlayerIdentifier` (**0 = 집 밖으로 나감**) |
| 27 | 4 | `uint32` | `Sequence` |

### 2415 `S2CArtworkOwnershipNotification` — payload 6 + 40 × N B

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 4 | `uint32` | `GameLoopId` |
| 4 | 1 | `uint8` | `Round` |
| 5 | 1 | `uint8` | `ArtworkCount` (≤ 4) |

record 40 B

| offset | 크기 | 타입 | 필드 |
|---:|---:|---|---|
| 0 | 8 | `uint64` | `ArtworkIdentifier` |
| 8 | 8 | `uint64` | `OriginalOwner` — 그린 사람. 안 바뀐다 |
| 16 | 8 | `uint64` | `CurrentOwner` — 점수가 가는 사람. **집에 들어가면 바뀐다** |
| 24 | 8 | `uint64` | `Carrier` — 지금 들고 있는 사람. 0이면 없음 |
| 32 | 8 | `uint64` | `CurrentHouseOwner` — 지금 있는 집의 주인. 0이면 집 밖 |

> **`PACKET_SPEC.md` 에 2414/2415 가 없습니다.** 저장소 루트 `PACKET_SPEC.md` 는
> 와이어 규격의 원본이고 `PacketIdentifier` 는 역할 A 소유이므로, 위 표를 그쪽에
> 옮기는 것은 **역할 A 확인을 받은 뒤** 합니다. 이 문서는 그때까지의 유도 근거입니다.
> (참고: `PACKET_SPEC.md` 의 2404~2407은 서버 권위 모델로 적혀 있는데 실제 서버는
> 호스트 권위 중계입니다 — 그 불일치도 같이 정리되어야 합니다.)

## 4. 설계

### 4.1 누가 2414를 보내는가 — 호스트만

서버가 **현재 호스트가 보낸 것만** 받습니다. 호스트의 씬에는 모든 참가자의 캐릭터와
그들이 든 그림이 다 있으므로, 호스트의 집 트리거 하나로 전원분을 관측할 수 있습니다.
게스트는 보내지 않습니다 — 보내 봐야 버려지고 로그만 더럽힙니다.

### 4.2 들어감과 나감을 모두 보낸다

`houseOwner = 0` 이 "집 밖으로 나감"입니다(`ExitArtworkHouse`). 들어감만 보내면
훔쳐 온 그림을 다시 들고 나가도 서버는 계속 그 집에 있다고 믿습니다.

`Sequence` 는 **그림마다** 따로 셉니다. 하나의 전역 카운터를 쓰면 A그림이 5를 쓴 뒤
B그림이 3을 보낼 때 서버가 B를 버립니다 — 서버 비교가 `sequence <= binding->HouseSequence`
로 **오브젝트별**이기 때문입니다.

### 4.3 ArtworkId 구멍

2415는 `ArtworkIdentifier`(u64)로 오는데 2414는 `ObjectEntityIdentifier`(u16)로 보냅니다.
**클라이언트에 이 둘을 잇는 표가 없습니다.**

**대신 `OriginalOwner` 를 열쇠로 씁니다.** 그린 사람은 훔쳐 가도 바뀌지 않고, 이 게임은
라운드마다 사람당 한 점이라 창작자가 곧 그림의 이름 노릇을 합니다. 씬의 그림은
`PaintingRecord.CreatorActorId`(=EntityId) 를 갖고 있고 `EntityIdRegistry` 가 그것을
PlayerId 로 풀어 주므로, ArtworkId 없이 2415의 레코드와 이어집니다.

**`CurrentOwner` 로 찾으면 안 됩니다** — 그 값은 그림이 남의 집에 들어갈 때마다
바뀝니다. 열쇠로 쓰면 소유권이 넘어가는 순간 씬의 그림과 이어지지 않습니다.
(`ArtworkOwnershipRuleTests.창작자는_도난당해도_그대로다` 가 이것을 못박아 둡니다.)

진짜 ArtworkId 대응표는 필요해질 때(라운드별 점수 표시 등) 따로 세웁니다.

### 4.4 로컬 원장과의 관계

`PaintingLedger` 는 그대로 둡니다. 2415는 **서버가 확정한 소유권**이고, 원장은 운반·
배치 같은 화면 상태를 다룹니다. 원장을 서버 값으로 덮어쓰는 것은 이 작업 범위 밖입니다
— `IPaintingAuthority` 를 네트워크 구현으로 갈아 끼우는 별도 작업입니다.

## 5. 작업 순서

| 단계 | 내용 | 파일 | 상태 |
|---|---|---|---|
| 1 | `PacketId` 에 2414/2415 추가 | `Protocol/PacketModels.cs` | **[O]** 컴파일 |
| 2 | DTO 2개 + 코덱 2개, 레지스트리 등록 | `Payloads/ArtworkOwnershipMessages.cs` | **[O]** `ArtworkOwnershipProtocolTests` 11개 통과 |
| 3 | 2415 수신·보관, 2414 송신(호스트 게이트) | `WorldObject/Runtime/ArtworkOwnershipService.cs` | **[O]** `ArtworkOwnershipRuleTests` 10개 통과 |
| 4 | 집 출입 트리거 → 2414 보고 | `House.cs`, `WorldObject/Runtime/ArtworkHouseReporter.cs` | **[O]** 컴파일 — **Play Mode 미검증** |
| 5 | 빛기둥 절차 생성 + 3의 이벤트로 점멸 | `StolenArtworkBeacon.cs`, `StolenArtworkBeaconDirector.cs` | **[O]** 컴파일 — **Play Mode 미검증** |

조립: `AppCompositionRoot` → `AppServices.ArtworkOwnership`,
`InGameEntryPoint` 가 `StolenArtworkBeaconDirector` 를 붙입니다.

### 아직 눈으로 보지 못한 것

4·5는 **컴파일과 단위 테스트까지만** 끝났습니다. 다음은 4인 접속 Play Mode 에서
확인해야 합니다 — `AGENTS.md` 규칙 5(컴파일된 것을 완료로 보고하지 않는다).

1. 밤에 남의 그림을 들고 내 집 존에 들어갔을 때 서버가 2415를 쏘는가
   (`[Artwork][2414 전송]` → `[Artwork][2415 수신]` 로그 쌍)
2. 그때 소유자가 나로 바뀌어 아침 평가 점수가 나에게 붙는가
3. 다시 들고 나갔을 때 `houseOwner=0` 이 나가는가
4. 그림을 **바닥에 떨어뜨리면** 기둥이 서고, 누가 **집어 들면 꺼지는가**
   (들고 도망치는 동안에는 꺼져 있어야 합니다)
5. 기둥이 그림·캐릭터 이동을 막지 않는가

## 6. 빛기둥이 물리를 건드리지 않게 하는 법

처음 구현은 `GameObject.CreatePrimitive(Cylinder)` 로 만들고 콜라이더를 지웠는데,
**`Destroy` 는 프레임 끝에야 실행됩니다.** 그 사이에 14m 캡슐이 그림 `Rigidbody` 의
자식으로 붙어 **복합 콜라이더**가 되고, 땅과 집을 관통한 채 물리가 풀리며 그림이 통째로
튕겨 날아갔습니다("빛기둥이 분리돼서 날아간다"는 증상).

지금은 두 가지로 막습니다.

- **콜라이더를 한 번도 만들지 않습니다.** 실린더 메시만 빌려 오고(임시 오브젝트는
  만들자마자 비활성화 후 폐기, 그림 계층에 붙지 않음) 기둥은 `MeshFilter` +
  `MeshRenderer` 만 가집니다.
- **자리·각도를 월드 기준으로 잡습니다.** 로컬 오프셋만 주면 그림이 누워 구르는 동안
  밑동이 부모 회전에 휘둘려 기둥이 떨어져 나가 보입니다. 떨어뜨린 그림은 물리로
  구르므로 이 경우가 기본값입니다.

한 번 만들고 **켜고 끄기만** 합니다 — 매번 만들고 부수면 위 문제가 매번 재발합니다.

## 7. 결정하지 않은 것

- **밤이 아닐 때.** 서버가 `Night` 에서만 받으므로 낮에는 보고하지 않습니다.
- **클래스 이름.** `StolenArtworkBeacon*` 은 "도난" 규칙에서 온 이름이라 지금 뜻과
  어긋납니다. 이름을 바꾸면 브랜치 diff 가 커져 그대로 두었습니다.
