# 오늘 계획 — Item/Object/Hitscan

기준 문서: [SSketch_Item_Object_Hitscan_Spec_v4_1.docx](SSketch_Item_Object_Hitscan_Spec_v4_1.docx).

상태 표기: `[o]` 완료, `[x]` 미완료. 이 문서는 오늘 작업의 계획과 확인 상태를 구분하며, 문서에 적힌 제안만으로 구현 완료로 간주하지 않는다.

패킷 명명 규칙: 클라이언트에서 Host로 향하는 패킷은 `C2H...` 접두사를 사용한다. 원본 명세의 `C2SHost...` 표기는 `C2H...`로 읽고 구현하며, 신규 `C2Host...` 또는 `C2SHost...` 이름은 추가하지 않는다.

공용 작업 기록: [Item/Object/Hitscan 계약 대조 기록](cHNAGElOGS/ITEM_OBJECT_HITSCAN_CONTRACT_AUDIT_2026-09-09.md). 다른 에이전트는 작업 전에 이 기록과 현재 worktree를 확인하고, 작업 후 실제 변경·검증·남은 일을 `docs/cHNAGElOGS/`에 남긴다.

장애 진단 사고 흐름: [Host 권위 아이템 줍기 장애 진단 사고 흐름](HOST_OBJECT_PICKUP_DIAGNOSTIC_FLOW_2026-09-09.md).

## 오늘의 목표

- [x] 월드에 놓인 아이템의 Host 권위 위치가 원격 클라이언트에 동기화되어 움직임이 보인다.
- [o] 플레이어가 아이템을 들면 월드 body 표시와 중복되지 않고, 플레이어가 이동할 때 장착 지점을 따라 움직인다.
- [x] 공격하면 공격 식별자와 연결된 권위 결과 응답을 받아 명중/빗나감 및 피격 대상을 판단할 수 있다.

## 1. 명세·기존 구현 대조

- [o] v4.1 명세의 범위와 핵심 계약을 확인한다.
  - 아이템 소유/장착/드롭, 동적 물체, Hitscan, 기절, 관찰자 VFX가 대상이다.
  - C++ 서버는 IOCP 중계와 세션·방·epoch 검증을 맡고, Unity Host가 물리와 게임 규칙을 확정한다.
- [o] 현재 `PacketIdentifier`, wire struct, packet dispatcher, codec의 실제 선언을 명세와 대조한다.
  - 기존 ID `2400~2403`, `2703~2706`의 payload를 먼저 확인한다.
  - 신규 후보 ID `2404~2413`, `2707~2708`은 충돌 및 capability gate를 확인한 뒤에만 반영한다.
  - Host 전달 방향의 기존 `C2SHost...` 식별자는 wire ID를 유지한 채 `C2H...`로 이름을 통일할 변경 범위를 확인한다.
- [x] `HostAuthorityPacket::ContentHash`를 실제 콘텐츠 manifest hash로 확정할 방법을 정한다.

## 2. 아이템·오브젝트 권한 경로

- [x] Object 상태 원장과 전이 규칙을 구현/대조한다.
  - `WorldDynamic`, `OwnedHidden`, `Equipped`, `Carried`, `Placed` 상태와 revision을 일관되게 처리한다.
  - 소유권과 물리 권한을 분리하고, 물리 확정은 계속 Host에 둔다.
- [x] 픽업·장착·드롭 요청/호스트 검증/commit/응답 경로를 연결한다.
  - 동시 픽업은 한 요청만 승인하고, Object·Equipment·Inventory 변경은 한 commit으로 처리한다.
- [x] 장착 상태와 UDP 스냅샷의 역전 도착 시 바닥 아이템이 되살아나지 않는지 검증한다.

## 3. Hitscan·기절·공유 연출

- [o] Host의 Hitscan 판정 경로를 구현/대조한다.
  - 입력 tick, 장착 상태, cooldown, 운반/기절 상태를 검증한 뒤 muzzle 기준 Raycast를 수행한다.
  - 실제 Bullet/Projectile Entity는 이 범위에 포함하지 않는다.
- [x] 적중 결과와 StunGauge, 강제 드롭을 원자 commit으로 연결한다.
  - 피격 대상에게만 상태효과를 적용하고, 이미 기절한 대상의 지속시간을 임의 연장하지 않는다.
- [o] 발사자·피격자·관찰자용 VFX 결과를 `shotId` 기준으로 중복 없이 재생하도록 연결한다.

## 4. 복구·회귀 검증

- [x] Object/Equipment 상태를 기존 baseline 복구 경로와 통합할 방식을 확정한다.
  - 부분 baseline이 전역 commit watermark를 건너뛰지 않도록 한다.
- [x] 2인 최소 경로를 검증한 뒤 4인 시나리오로 확장한다.
  - 동시 픽업, 장착↔드롭, 그림 운반 중 기절, Hitscan 명중/빗나감/벽, TCP·UDP 역전, Host 이탈을 포함한다.
- [x] RTT, jitter, 유실, 중복, 순서 역전 조건의 결과를 로그/영상과 함께 기록한다.

## 오늘 우선순위

1. [o] 실제 서버 enum·codec·dispatcher와 v4.1 명세를 대조해 변경 목록을 확정한다.
2. [x] `WorldDynamic` 아이템 위치를 Host snapshot의 body 상태로 동기화한다.
3. [o] 픽업/장착 상태를 확정하고 아이템 View가 플레이어 장착 지점을 따라가도록 수직 연결한다.
4. [o] Hitscan 공격을 Host가 판정하고 공격자에게 명중/빗나감 결과가 돌아오는 경로를 연결한다.
5. [x] 2인 환경에서 위치 동기화, 장착 추종, 공격 결과 왕복을 실제로 검증하고 `docs/cHNAGElOGS/`에 기록한다.

## 현재 상황 — 2026-09-09 17:23 KST

### Unity에서 확인된 증상

- [x] 아이템 상호작용을 시도해도 권총을 주울 수 없다.
- [x] 배치된 권총이 합의한 TEMP Sci-Fi 총 외형이 아니다.
- [x] 야구방망이가 월드에 배치되지 않는다.

### 확인된 원인

- [o] `PrefabCatalog`의 `PICKUP_PISTOL(605)`가 기존 `PF_PickupPistol`을 가리키고 있었다.
- [o] `PrefabCatalog`의 `PICKUP_CLUB(604)`가 기존 `PF_PickupClub`을 가리키고 있었다.
- [o] 테스트 무기 배치가 `WeaponCatalog` 내용에 의존하고, 기존 근접무기 또는 카탈로그 무기 하나만 있어도 전체 배치를 중단하고 있었다.
- [o] `HostAuthorityObjectReplica`는 `2401 ObjectSpawnNotification` 수신 후 무기에 추가되지만, `HitscanGun`과 `PickupStunWeapon`은 그보다 앞선 `Start()`에서 Replica를 한 번만 조회했다. 따라서 권위 시뮬레이션 중 `CanInteract()`가 계속 false가 되어 집기 요청을 보낼 수 없었다.

### 현재 반영한 코드

- [o] `PICKUP_PISTOL(605)`를 `PF_Temp_PickupPistol`에 연결했다. 이 프리팹의 Visual은 Sci-Fi Gun Light 모델을 사용한다.
- [o] `PICKUP_CLUB(604)`를 `PF_Temp_PickupClub`에 연결했다.
- [o] 제한 테스트 구성에서 WeaponCatalog와 무관하게 권총과 야구방망이를 각각 빠짐없이 생성하도록 변경했다.
- [o] 권총과 야구방망이가 상호작용 시점에도 Replica를 다시 찾아 `2404` 집기 요청을 보낼 수 있도록 지연 바인딩을 추가했다.
- [o] 권총은 장착 식별자 `1`로 오른손 `GunPoint`, 야구방망이는 장착 식별자 `2`로 원격 근접무기 소켓을 사용하도록 분리했다.
- [o] 원격 캐릭터가 늦게 생성되면 Replica가 이후 프레임에 장착 소켓을 다시 찾아 붙도록 보완했다.
- [o] 이미 다른 플레이어가 들고 있는 무기의 집기와 소유자가 아닌 플레이어의 드롭을 호스트가 거절하도록 보완했다.

### 아직 완료되지 않은 검증

- [x] Unity를 완전히 재시작하거나 Asset Database를 갱신한 뒤 TEMP 프리팹 두 개가 정상 import되는지 확인한다.
- [x] 호스트 화면에 Sci-Fi 권총과 야구방망이가 모두 배치되는지 확인한다.
- [x] 게스트 화면에도 같은 두 Entity가 같은 위치에 표시되는지 확인한다.
- [x] 양쪽 클라이언트에서 집기 요청 `2404`, 호스트 전달 `2405`, 결과 `2406/2407`, 상태 확정 `2408/2409` 로그를 확인한다.
- [o] 권총을 들면 바닥 표시가 사라지고, 플레이어가 이동할 때 장착 지점을 따라가는 것까지 확인했다.
- [x] 야구방망이를 들면 바닥 표시가 사라지고 양쪽 화면에서 근접무기 소켓을 따라가는지 확인한다.
- [x] 드롭 위치 동기화와 공격 피격 응답은 위 집기 경로 확인 후 계속 검증한다.

### 17:37 서버 로그 추가 진단

- [o] `tcp_packet_handling_failed packet_id=2400 packet_bytes=60`이 스폰 확정 실패의 직접 원인임을 확인했다.
- [o] 서버의 `ObjectSpawnRecord`는 `EntityIdentifier`와 `OwnerEntityIdentifier`를 각각 `uint16`으로 정의하지만, C# codec이 두 필드를 `uint32`로 기록해 총 4바이트가 초과됐다.
- [o] C# `2400/2401` spawn codec의 두 EntityId를 `uint16`으로 수정했다. 이제 payload 52바이트와 TCP 헤더 4바이트를 합쳐 서버가 요구하는 총 56바이트가 된다.
- [o] 서버가 승인된 `2401`을 요청자인 호스트까지 포함해 방 전체에 전파하도록 수정했다.
- [x] 수정된 클라이언트와 서버를 함께 재빌드·재실행한 뒤 `2400` 처리 실패 로그가 사라지고 양쪽에서 `2401`을 받는지 확인한다.
- [x] `host_snapshot_state_rejected packet_id=2002`는 캐릭터 snapshot 검증 경로의 별도 문제다. 오브젝트 `2400` 크기 실패와 직접적인 인과관계는 없으며 후속 진단이 필요하다.

### 17:42 줍기 요청 추가 진단

- [o] `tcp_packet_handling_failed packet_id=2404 packet_bytes=57`로 줍기 요청이 호스트 전달 전에 거절되는 것을 확인했다.
- [o] `2404` payload 53바이트는 맞았지만 C# TCP framing이 일반 4바이트 헤더를 사용했다. 서버의 `C2SObjectInteractionRequestPacket`은 8바이트 `HostTCPPacketHeader`를 사용하므로 총 61바이트가 필요하다.
- [o] C# 헤더 선택 규칙에 `2404~2409`를 8바이트 헤더 구간으로 추가했다.
- [x] 재실행 후 서버에서 `2404`의 총 크기가 61바이트로 처리되고 `tcp_packet_handling_failed`가 사라지는지 확인한다.
- [x] 이후 `2405 → 2406/2407 → 2408/2409` 승인 및 상태 확정 전체 왕복을 확인한다.

## 20:02 공격 확정 코드 반영

- [o] 구형 `WorldCommandRequest/Notification(2707/2708)` runtime 등록을 v4.1의 `C2HAttackResultRequest(2707)`와 `S2CAttackResultNotification(2708)`으로 교체했다.
- [o] 명세의 72바이트 `AttackResultRecord`와 44바이트 TCP commit prefix를 C++/C# 양쪽에 동일하게 구현했다.
- [o] C++ 서버가 현재 Host, `WorldContext`, actor/weapon/target 참조, `(actor, shotId)` 중복, audience를 검증한 뒤 방 참가자별로 필터링해 2708을 중계하도록 구현했다.
- [o] `InputCommand`를 30바이트로 확장하고 `equippedObjectEntityId`, `equipmentRevision`을 Fire와 함께 보내도록 구현했다.
- [o] 권총의 로컬 Raycast와 방망이의 로컬 OverlapSphere는 권위 세션에서 실행하지 않으며, 물리 Host만 판정하도록 변경했다.
- [o] Host가 확정한 권총/방망이 결과를 2708 수신 후 기존 무기 이펙트와 피격자 기절 표시에 연결했다.
- [o] Host 피격 결과의 넉백을 `CharacterMotor`에 적용하고 state revision/2003 snapshot으로 전파하도록 연결했다.
- [o] protocol capability를 v4/schema v2로 양쪽에서 맞췄다.
- [o] C++ `Release|x64` 서버 빌드 통과.
- [o] Unity `Assembly-CSharp.csproj` 빌드: 경고 0, 오류 0.
- [o] Unity `Assembly-CSharp-Editor.csproj` 빌드: 오류 0. 기존 obsolete 테스트 경고 9개만 존재한다.
- [x] Unity 2인 실행에서 권총 Miss/World/Entity와 방망이 Entity 결과를 실제 확인해야 한다.
- [x] 피격 시 강제 드롭과 StatusEffect/Equipment/Object companion record의 원자 commit은 아직 구현하지 않았다.
- [x] 월드 바닥 Dynamic Object의 지속 위치를 body snapshot으로 보내는 작업은 아직 남아 있다.
