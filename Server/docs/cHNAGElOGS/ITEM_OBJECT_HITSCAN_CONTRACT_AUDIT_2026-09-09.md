# Item/Object/Hitscan 계약 대조 기록 — 2026-09-09

대상 계획: [오늘 계획](../TODAY_PLAN_ITEM_OBJECT_HITSCAN_2026-09-09.md)의 오늘 우선순위 1번, "실제 서버 enum·codec·dispatcher와 v4.1 명세를 대조해 변경 목록을 확정".

## 확인한 자료

- 명세: [SSketch_Item_Object_Hitscan_Spec_v4_1.docx](../SSketch_Item_Object_Hitscan_Spec_v4_1.docx)
- enum: `Server/Packets/PacketIdentifier.h`
- wire 선언: `Server/Packets/HostAuthority/HostAuthorityPacket.h`
- TCP dispatcher: `Server/Handler/PacketHandler.cpp`
- UDP ingress/relay: `Server/Network/UDP/UdpService.cpp`
- Host relay handler: `Server/Handler/HostAuthority/HostAuthorityHandler.cpp`

## 현재 확인 결과

| 범위 | 명세 v4.1 | 현재 구현 | 판정 |
| --- | --- | --- | --- |
| 2400~2403 | Host Object Spawn/Despawn 및 S2C relay | enum, packed wire DTO, TCP registration, Host/epoch/revision 검증 handler가 존재 | 기존 계약 유지 가능 |
| 2703~2706 | Host StateEffect Apply/Remove 및 S2C relay | enum, packed wire DTO, TCP registration, Host/epoch/effect-id 멱등 검증 handler가 존재 | 기존 계약 유지 가능 |
| 2000~2003 | input UDP relay, Host snapshot UDP relay | enum 및 `UdpService` ingress switch/길이·문맥·순서 검증 경로가 존재 | 기존 계약 유지 가능 |
| 2404~2413 | Object interaction/commit/baseline 후보 10개 | `PacketIdentifier.h`에 선언 없음 | 신규 도입 전 codec·capability gate·기존 baseline 경로 대조 필요 |
| 2707~2708 | Host attack result/notification 후보 | `PacketIdentifier.h`에 선언 없음 | 신규 도입 전 codec·capability gate 필요 |

## 확인된 실제 payload 요약

- 2400: `HostObjectSpawnPacket` = 일반 TCP header + `WorldContext` + `ObjectSpawnRecord`.
- 2402: `HostObjectDespawnPacket` = 일반 TCP header + `WorldContext` + `ObjectDespawnRecord`.
- 2703: `HostStateEffectApplyPacket` = 일반 TCP header + `WorldContext` + `StateEffectRecord`.
- 2705: `HostStateEffectRemovePacket` = 일반 TCP header + `WorldContext` + `StateEffectRemovalRecord`.
- 2002/2003: `C2SHostWorldSnapshotPrefix` 뒤에 `CharacterStateRecord[]`, `BodyStateRecord[]`가 붙는 가변 UDP payload.

현재 2400~2403 및 2703~2706은 명세가 요구하는 새 Object/Equipment 원자 commit 또는 AttackResult payload를 담지 않는다. 기존 번호의 payload를 변경하면 이미 협상된 schema와 wire size가 깨지므로, 해당 기능은 기존 payload 확장이 아니라 capability gate 뒤 신규 ID로 도입해야 한다.

## 명명 정리 필요

계획 문서의 규칙은 Client→Host 논리 경로를 `C2H...`로 통일하되 wire ID는 유지하는 것이다. 현재 코드에는 Host가 서버로 보내는 실제 구간의 `C2SHost...` 이름이 남아 있다. 이 변경은 wire 숫자나 binary layout을 바꾸지 않는 source-level rename 범위로 별도 추적한다.

## codec·dispatcher 결론

- TCP `PacketHandler::Dispatch`는 4-byte `TCPPacketHeader`의 size/id를 먼저 확인한다.
- `RegisterFixed<T>`는 payload 전체 크기가 정확히 `sizeof(T)`여야만 통과한 뒤 raw `memcpy`로 DTO를 만든다. 2400, 2402, 2703, 2705가 이 경로에 등록되어 있다.
- 현재 송신 helper `PacketUtils::SendFixed`도 packed DTO 전체를 raw `memcpy`한다. 가변 payload는 `PacketUtils::Append`와 `SendBytes`를 이용하는 별도 codec이 필요하다.
- 2000/2002 UDP는 TCP dispatcher를 거치지 않고 `UdpService`의 packet-id switch에서 처리한다. 2002는 prefix/배열 길이, WorldContext, host binding, snapshot sequence를 검증한 뒤 2003으로 즉시 relay한다.
- `PacketHandler`에는 Object baseline 전용 TCP route가 없다. 현재 `BaselineRevision`은 lifecycle-ready payload의 필드일 뿐, v4.1의 2410~2413 복구 전송 구현은 없다.

## 충돌 및 capability gate 확인

- `PacketIdentifier.h`의 명시 ID에는 중복이 없다.
- 제안 ID 2404~2413 및 2707~2708은 모두 현재 미할당이다.
- 2500 capability는 protocol/schema version과 schema hash가 **정확히 일치할 때만** 지원으로 표시한다. 이후 schema hash 또는 version을 함께 갱신하면 기존 클라이언트는 자동으로 Host Authority 시작에서 제외된다.
- `ContentHash`는 현재 `0`인 개발 placeholder다. 방은 이 값을 AuthorityContext와 SimulationReady에서 대조하지만, 실제 콘텐츠 manifest 검증은 아직 활성화되지 않았다.

## 확정 변경 목록

| 우선순위 | 변경 | 근거 및 제약 |
| --- | --- | --- |
| 필수 | 2404~2413, 2707~2708을 신규 enum 값으로 추가 | 기존 2400~2403/2703~2706 payload는 명세의 Object commit/AttackResult를 담지 못하며, 현재 미할당 ID다. |
| 필수 | 신규 fixed/variable wire DTO와 정확한 `sizeof`/field-offset fixture를 추가 | 현재 codec이 raw packed DTO 기반이므로 호환성 검증이 binary layout에 의존한다. |
| 필수 | 신규 request의 `PacketHandler::RegisterFixed/RegisterVariable` 및 HostAuthority handler를 추가 | 현재 dispatcher에는 해당 ID와 baseline route가 없다. |
| 필수 | v4.1 variable commit/baseline용 encode/decode 및 `SendBytes` 송신 경로를 추가 | `SendFixed`는 tail payload를 지원하지 않는다. |
| 필수 | 신규 wire를 도입하는 배포에서 `SchemaVersion`/`SchemaHash`를 함께 갱신 | capability gate가 exact match 방식이므로 구 schema와 혼용할 수 없다. |
| 필수 | snapshot `EventWatermark`와 신규 reliable commit의 적용 경계를 연결 | 현재 2002 prefix에는 watermark가 있으나 Object/Equipment commit stream은 없다. |
| 후속 | `ContentHash = 0`을 실제 manifest hash 공급 경로로 교체 | 현재 Ready 대조는 작동하지만 같은 placeholder를 사용하는 클라이언트를 구분하지 못한다. |
| 정리 | enum 대역 주석의 7000/9000 설명을 실제 2400~2700/2500 대역과 일치시킨다 | 값은 옮기지 않는다. 주석만 실제 할당과 충돌한다. |
| 정리 | 계획의 명명 규칙에 맞춰 Host ingress의 source-level 명칭을 `C2H...`로 통일한다 | wire ID와 packet binary layout은 바꾸지 않는다. 실제 S relay 구간을 나타내는 기존 `C2SHost...` 참조의 일괄 범위를 먼저 확인한다. |

## 다음 작업 경계

다음 우선순위는 위 계약을 바탕으로 2404~2409의 pickup/equip/drop Host commit 수직 경로를 구현하는 것이다. 이 단계에서 기존 2400~2403과 2703~2706은 호환성 때문에 수정하지 않고 유지한다.

오늘의 최종 수용 목표는 다음 세 가지다.

1. Host 권위의 월드 아이템 위치가 원격 클라이언트에 동기화된다.
2. 플레이어가 든 아이템이 월드 body와 중복되지 않고 이동 중 장착 지점을 따라간다.
3. 공격자는 공격 식별자와 연결된 권위 응답으로 명중/빗나감과 피격 대상을 판단할 수 있다.

## 구현 진행 — pickup/equip/drop 수직 경로

2026-09-09에 다음 서버 측 경로를 구현했다.

- `PacketIdentifier`에 2404~2409를 append-only로 추가했다.
- `HostAuthorityPacket`에 2404~2408 wire DTO, Object/Equipment/Inventory record, commit change header를 추가했다.
- 신규 schema를 protocol v4/schema v2/hash `0x53534B4452370002`로 올려 기존 schema와 혼용되지 않게 했다.
- `PacketHandler`에 2404 request, 2406 Host result, 2408 variable commit 등록을 추가했다.
- `Room`이 `(actorEntityId, requestId)`별 요청 fingerprint·ingress 순서·commit sequence를 Host Authority lock 경계에서 보관하게 했다.
- 2408 commit은 Object/Equipment/Inventory 세 record가 모두 유효할 때만 하나의 Room mutation으로 수락한다. Equipped와 WorldDynamic(drop) 전환의 holder/attachment/equipment/inventory 교차 조건도 검증한다.
- 2409 전파 시 Object/Equipment record는 방 전체에, Inventory record는 actor에게만 포함하도록 recipient별 payload를 재구성한다.
- `HostAuthorityRoomTests`에 request retry 충돌, commit/result binding, altered replay rejection 회귀 항목을 추가했다.

현재 범위는 서버 relay·최소 mirror 검증이다. 거리/시야/슬롯/물리 pose의 게임 규칙은 설계대로 Unity Host가 2405를 받은 뒤 판정해야 한다.

## 남은 검증 및 연동

1. Unity Host와 Client에 같은 protocol v4/schema v2 DTO·codec을 반영한다.
2. Host가 2405 → 2408 → 2406 순서로 pickup/equip/drop commit을 보내도록 연결한다.
3. `HostAuthorityRoomTests` 및 전체 Server 빌드를 실행한다. 이 작업 환경에는 MSBuild/CMake/Clang을 찾지 못해 컴파일은 아직 실행하지 못했다.
4. 동일 물체 동시 pickup, commit 재전송, 2408/UDP snapshot 역전, drop 후 inventory 비공개 전송을 회귀 검증한다.

## DummyClient2 테스트 진입점

`DummyClient2`의 Main은 인자 없이 실행하면 interactive chat, room/chat E2E, object interaction packet test 중 하나를 고르게 했다. 선택된 테스트는 `Test/`의 클래스 `Execute()`만 호출한다. 자동 실행은 기존 `--once`를 유지하며, 신규 wire test는 `--test=object-interaction`으로 실행한다.

`DummyClient2/Test/ObjectInteractionPacketTest`는 2404 fixed request와 pickup 2408 Object+Equipment+Inventory atomic payload의 헤더·크기·ID·metadata를 검증한다. Unity Host의 거리/시야/물리 판정이 필요한 2405→2408→2406 전체 흐름은 이 packet test의 범위가 아니다.

수정: `ObjectStateRecord`의 packed wire 크기는 86 bytes다. 92 bytes assertion은 DummyClient2를 포함한 해당 header 의존 프로젝트의 컴파일 오류를 만들므로 86으로 교정했다.

## 21:31 원격 그림 운반 자세 연동

- 베이스 Animator에 이미 존재하는 `IsCarrying`, `OnPickUp`, `Carry` 상태를 재사용했다. 신규 애니메이션이나 별도 컨트롤러는 추가하지 않았다.
- 로컬 캐릭터는 기존 `PlayerInteractor.IsCarryingPainting`을 계속 사용하고, 호스트/게스트 화면의 원격 캐릭터는 서버가 확정한 `WorldObjectState.HolderEntityIdentifier`를 `PlayerUpperBodyAnimator.SetNetworkCarrying`으로 받도록 분리했다.
- 그림 상태보다 원격 캐릭터 생성이 늦는 경우를 위해 `PaintingNetworkBridge`가 현재 운반자 상태를 0.5초 재바인딩 주기에 다시 적용한다. 놓기·배치·방 이탈 시에는 이전 운반자의 상태를 해제한다.
- 실제 방에서 `NetworkedCarryArbiter`가 바인딩된 동안 네트워크 Entity가 없는 물건은 로컬 즉시 처리로 우회하지 않는다. 기존 로컬 들기는 방이 없는 샌드박스 디버깅 경로에서만 유지한다.
- `WorldSeedAndCarryTests`의 미등록 물건 기대값을 네트워크 모드 차단 기준으로 갱신했다.
- `git diff --check`는 통과했다. `dotnet build Client/Assembly-CSharp.csproj`는 현재 생성 프로젝트가 참조하는 `ChatChannelSample.Editor.csproj`의 `GetTargetFrameworks` 단계에서 오류 메시지 없이 실패하여 완료하지 못했다. Unity Editor가 프로젝트를 열고 있어 Play Mode 2인 검증은 후속 확인이 필요하다.

## 완성 그림 Host Object 운반 연결

- 범위는 완성된 `Painting`의 등록·들기·놓기와 원격 운반 자세다. 캔버스 편집 및 Draw `2100/2101` 권한은 변경하지 않았다.
- 낮 종료 때 각 참가자의 완성 캔버스를 씬 `Painting`으로 만들고, 호스트가 definition `646`, 동적 Entity base + 100부터 `2400`을 보낸다. 전 참가자는 `2401`의 최초 창작자와 생성 위치로 같은 그림에 EntityId를 연결한다.
- `WorldObjectService`는 `2401`의 revision을 보관해 `2404.ExpectedObjectRevision`에 넣고, request-id 상관관계를 지원하는 `HostAuthorityObjectService.RequestAsync`로 `2407`을 기다린다.
- `PaintingNetworkBridge`가 하나의 `HostAuthorityPaintingObjectController`를 소유한다. 컨트롤러는 그림 Entity에 대한 `2405`만 받아 `Carried`/`WorldDynamic` Object·Equipment·Inventory 3개 레코드를 원자적 `2408`로 보낸 뒤 `2406` 결과를 보낸다. 무기 컨트롤러는 자신이 모르는 그림 Entity를 거절하지 않는다.
- 서버 `ParseObjectCommit`은 그림의 `Carried` 상태를 attachment `3`, actor holder, `CarriedPaintingEntityIdentifier` 일치 조건으로 검증한다. `WorldDynamic` 드롭은 holder와 carried painting이 모두 0이어야 한다.
- 로컬 확정은 `NetworkedCarryArbiter`가 `PlayerInteractor.AttachFromArbiter`에 적용하며, 같은 그림 권한 요청을 다시 만들지 않는다. 원격 확정은 holder Entity의 `IsCarrying` 애니메이션과 손 anchor에 적용한다.
- `2401.OwnerEntityIdentifier`는 그림을 찾는 최초 창작자로 취급한다. 창작자는 도난 뒤에도 불변이고, 밤 도난 성공 뒤의 점수 귀속 소유자는 배치가 확정된 집(`LastSecuredHouseId`)으로 별도 관리한다. 이번 범위에는 도난 홀드 판정과 `PlacePainting` 확정이 포함되지 않는다.
- `Assembly-CSharp`은 경고 0/오류 0, `Assembly-CSharp-Editor`는 기존 deprecated/미사용 이벤트 경고 9/오류 0으로 빌드됐다. 실행 중인 `Binary/Release/Server.exe` 때문에 전체 링크는 할 수 없었지만, 서버 프로젝트 `ClCompile` target은 통과했다. `git diff --check`도 공백 오류 없이 통과했다.
- [x] Unity 호스트·게스트 2개로 `2400 → 2401 → 2404 → 2405 → 2408 → 2406/2407 → 2409`와 양쪽 화면의 들기·이동·놓기를 확인한다.

## 22:21 런타임 예외 및 컨텍스트 전환 확인

- 현재 서버에 등록되지 않은 구버전 `WorldCommandRequest`가 그림 편집 진입에서 호출되고 있었다. 그림 편집은 이번 권한 범위가 아니므로 `DrawingSliceBootstrap`에 네트워크 편집 서비스를 주입하지 않는다. 기존 로컬 그리기는 유지하고 완성 그림 운반만 2400~2409를 사용한다.
- 일부 캐릭터 Animator Controller에는 `IsDrawing`, `IsCarrying`, `HasItem`, `OnPickUp` 중 일부가 없다. `PlayerUpperBodyAnimator`가 실제 파라미터 목록을 Controller 교체 시 캐시하고 존재하는 Bool/Trigger만 기록하도록 변경했다. 따라서 없는 파라미터 예외가 매 프레임 반복되지 않는다.
- 22:21 서버 로그의 2000/2002 거절은 두 번째 참가 직후 WaitingRoom 참가 명단 변경으로 새 `WorldContext`를 발급하는 동안 이전 epoch의 UDP가 도착한 구간이다. 이후 2400 오브젝트 스폰이 수락된 것으로 보아 wire의 `8B UDP header + 12B WorldContext` 배치 불일치가 지속된 상황은 아니다.
- `Assembly-CSharp`을 다시 빌드했으며 경고 0개, 오류 0개다. Unity Play Mode를 완전히 재시작한 뒤 이동, 로컬 그림 편집 진입, 그림 운반을 다시 확인한다.

## 2026-09-10 그림 즉시 집기 테스트 규칙

- QTE는 집의 도어락에만 사용한다. 그림 집기에는 QTE나 1초 홀드를 적용하지 않고, 소유자와 관계없이 E 입력 한 번으로 `PickupDroppedPainting`을 요청한다.
- 네트워크 방에서는 입력 즉시 화면에 붙이지 않는다. 호스트가 `2405`를 판정하고 `Carried` 상태를 `2408`로 확정한 뒤, 전 참가자가 받은 `2409`를 기준으로 손에 붙인다.
- 테스트용으로 호스트가 그림을 `2400`에 등록할 때 현재 방 참가자의 실제 EntityId 중 하나를 무작위 `OwnerEntityIdentifier`로 넣는다. PlayerId를 임의 숫자로 생성하지 않으며, 서버가 발급한 PlayerId↔EntityId 표에 존재하는 값만 쓴다.
- 비호스트 클라이언트는 임의 소유자를 다시 뽑지 않는다. `2401.OwnerEntityIdentifier`를 그대로 적용하며, 등록 전 로컬 라벨이 다를 수 있으므로 생성 위치를 보조 키로 사용해 같은 그림을 연결한다.
- 로컬 샌드박스 원장도 같은 UX를 따르도록 타인 소유 그림의 선행 홀드 조건을 제거했다. 이미 다른 참가자가 들고 있는 그림을 거절하는 경쟁 규칙은 유지한다.
- 검증: `Assembly-CSharp` 경고 0/오류 0, `Assembly-CSharp-Editor` 기존 경고 9/오류 0.
