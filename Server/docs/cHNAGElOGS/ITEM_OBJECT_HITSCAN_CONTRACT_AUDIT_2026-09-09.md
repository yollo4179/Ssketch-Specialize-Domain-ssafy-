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
