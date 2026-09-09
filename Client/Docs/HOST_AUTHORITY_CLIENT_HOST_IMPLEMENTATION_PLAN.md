# SSketch Unity 클라이언트 호스트 구현 계획

> **2026-09-07 구현 갱신:** 이 계획 초안의 `3200~3203` 입력/스냅샷 번호는 폐기됐다.
> 현재 합의·구현은 표준안 원본 `3101~3104`이며, 구형 좌표 `3003/3004` 실행 경로는
> 제거됐다. 공통 상호작용은 클라이언트/C++ 서버 모두 `7000~7002`다. 세부 현재 상태와
> 남은 무기/body 연결은 `Client/Docs/Project/Dev/CURRENT_STATE.md`를 우선한다.

## 1. 목적과 담당 범위

이 문서는 Unity 클라이언트 중 **현재 방장인 클라이언트 호스트(Role B)**가 게임 월드의
권위를 담당하도록 전환하는 전체 계획이다. 기준 자료는
`Server/SSketch_HostAuthority_Implementation_Package_v3`이며, 저장소의 실제 구현과
충돌하는 부분은 현재 코드 계약을 우선하여 다시 배치한다.

클라이언트 호스트가 최종 확정하는 범위는 다음과 같다.

- 모든 플레이어의 이동·점프·충돌·외력 결과
- 공통 상호작용 요청의 검증과 결과
- 네트워크 오브젝트 생성·삭제와 revision
- 기절·넉백·운반 제한 등 상태 효과의 적용·해제
- 아이템 습득·사용·드롭, 공격 판정, 투사체 수명
- 그림 운반·절도·귀속과 편집 lease
- 인게임 시작·단계 전환·종료·정리 생명 주기
- 위 결과를 담은 authoritative snapshot/transaction 생성

C++ 서버는 연결·세션·소유권·방·epoch를 검증하고 메시지를 중계·캐시한다. 최종 Unity
물리 판정이나 게임 원장을 직접 계산하지 않는다. 일반 클라이언트(Role C)의 prediction,
reconciliation, remote interpolation 구현은 이 문서의 직접 담당 범위가 아니다.

### 1.1 설계 우선순위

서로 다른 문서와 현재 코드가 충돌하면 다음 순서로 판단한다.

1. 서버·클라이언트가 합의한 최신 통신 설계 표준안과 golden byte 계약
2. 저장소 루트 `PACKET_SPEC.md`
3. 현재 TCP/UDP 네트워크 계층의 실제 구현과 테스트
4. `Client/Docs/Network`의 계층·스레딩·수명 규칙
5. `SSketch_HostAuthority_Implementation_Package_v3`의 host-authority 제안

패키지 설계는 표준 통신 계약에 없는 호스트 게임 규칙을 채울 때만 사용한다. 현재 합의는
기존 TCP 4바이트를 유지하되 v3 신규 패킷(`4101~4106`, `7011~7016`, `9101~9107`)만
`sequence u32`가 붙은 8바이트 TCP header를 사용하고, UDP는 항상 8바이트를 사용한다.
클라이언트 decoder는 packetId로 크기를 고르고 서버 framing은 공통 선두 4바이트를 읽는다.

### 1.2 반드시 읽고 따를 참고 자료

경로는 현재 저장소의 실제 위치를 기준으로 적었다.

- `PACKET_SPEC.md`: PacketId, payload, Little Endian, golden byte의 기본 계약. 다만 header
  바이트 수와 heartbeat 설명에 레거시 불일치가 있으므로 최신 합의와 실제 테스트를 함께
  확인한다.
- `Client/Docs/Network/TCPNetworks/TCPNetworkStructure.md`: TCP 계층, 누적 framing,
  main-thread pump, 요청/응답, 오류 및 수명 설계
- `Client/Docs/Network/TCPNetworks/HowToUseNetworkClasses.md`: DTO → codec → registry →
  Feature Service → 테스트 구현 규칙
- `Client/Docs/Network/UDPNetworks/UDPNetworkStructure.md`: datagram 경계, 유실·역순,
  1,200바이트 권장 상한, main-thread 전달 규칙
- `Client/Docs/Network/UDPNetworks/HowToUseUdpNetworkClasses.md`: UDP transport 등록,
  단방향 송신, sequence와 최신성 정책
- `Client/Docs/Network/GameEventWithNetwork.md`: wire DTO를 도메인 명령·상태·사건으로
  변환하는 Service 계층 설계
- `Client/Docs/Network/HowToUseGameEvent.md`: Service 구독/해제, 상태 선반영 후 typed event,
  고빈도 데이터 처리 가이드
- `Client/Assets/Game/Infrastructure/Network/Payloads/LobbyRoomMessages.cs`: 실제 wire DTO 작성 예
- `Client/Assets/Game/Infrastructure/Network/TCP/TcpNetworkClient.cs`: 실제 요청/응답,
  main-thread queue, dispatcher 흐름
- `Client/Assets/Game/Features/Lobby/Runtime/LobbyService.cs`: wire DTO를 게임 API로 숨기는 실제 예
- UDP 대응 실제 구현: `UdpNetworkClient`, `UdpPacketEncoder`, `UdpPacketDecoder`,
  `PlayerMovementMessages`, `PlayerMovementCodecs`, `PlayerMovementService`

### 1.3 기능별 의무 작업 순서

각 vertical slice는 아래 순서를 건너뛰지 않는다.

1. **네트워크 계층 개발**
   - 표준안에 PacketId, 방향, transport, payload offset/size, 중복·순서 정책을 기록한다.
   - Unity 타입이 없는 `INetworkMessage` DTO와 `IPayloadCodec<T>`를 만든다.
   - `MessageRegistry`에 허용 transport를 명시한다.
   - encode/decode, 정확한 길이, malformed payload, golden byte 테스트를 작성한다.
2. **NetworkEvent/Feature Service 계층 개발**
   - 패킷별 얇은 wrapper가 아니라 `IHostAuthorityService`, `IWorldInteractionService`,
     `IWorldLifecycleService`처럼 실제 기능 단위 API를 만든다.
   - 요청은 `Task<DomainResult>`, 서버/호스트가 확정한 사실은 불변 Snapshot과 typed event로
     제공한다.
   - wire의 PacketId, sequence, DTO와 `PacketResultCode`를 게임 로직에 노출하지 않는다.
   - 서비스가 등록한 dispatcher 구독은 서비스 수명 종료 때 해제한다.
3. **실제 게임 동작과 일치하는지 검사**
   - fake network client/relay로 성공, 거절, 중복, 역순, timeout, dispose를 먼저 검증한다.
   - interaction 결과가 실제 revision, actor 상태, 거리, phase 규칙과 일치하는지 검사한다.
   - Response와 자기 자신을 포함한 Notification이 함께 와도 상태가 두 번 바뀌지 않게 한다.
4. **실제 게임 로직에 연결**
   - `AppCompositionRoot`에서 앱 수명 서비스를 만들고 `AppServices`에 노출한다.
   - `InGameEntryPoint` 또는 별도 InGame coordinator가 실제 캐릭터/월드에 연결한다.
   - 네트워크 handler는 main-thread pump를 거친 도메인 명령만 runner의 tick queue에 넣는다.
   - UI나 게임 컴포넌트는 socket, codec, wire DTO를 직접 참조하지 않는다.
5. **필요할 때 표현 계층 보완**
   - 고빈도 snapshot에는 interpolation/jitter buffer를 사용한다.
   - 로컬 prediction이 필요하면 동일 모터와 input history로 reconciliation/replay를 추가한다.
   - 보간은 권위 상태를 바꾸지 않고 VisualRoot 표현에만 적용한다.

### 1.4 서버 미구현 상태의 연결 준비 기준

서버 handler가 아직 없더라도 클라이언트 작업을 보류하지 않는다. 다만 실제 서버 성공을
가정하거나 임시 패킷을 운영 경로에 활성화하지 않는다.

- PacketId/DTO/codec/registry와 C++에 전달할 golden byte fixture까지 완성한다.
- Feature Service는 `INetworkClient`/`IUdpNetworkClient` 인터페이스에만 의존하게 하여 fake로
  전 동작을 검증한다.
- fake relay는 클라이언트 codec을 재사용하지 않고 fixture를 직접 읽고 써서 자기복제 오류를
  막는다.
- 서버 미지원 상태의 기본 runtime mode는 기존 3003/3004 경로다. capability negotiation이
  host-authority를 승인한 경우에만 3200/7000 경로를 켠다.
- 서버가 새 패킷을 구현하면 composition root의 실제 client를 그대로 주입하는 것만으로
  Service가 연결되어야 하며 게임 로직 수정이 필요 없어야 한다.
- 실제 서버 전환 전 C#/C++ enum, payload size, endian, request/notification 대상, retry
  멱등성, epoch 검증을 상호 fixture로 확인한다.
- 서버 구현 전 테스트 결과에는 `fake relay 통과`와 `실제 C++ 미검증`을 구분해 기록한다.

## 2. 확정 원칙

1. 기존 3001~3004의 번호와 의미는 변경하지 않는다.
2. 기존 3003 좌표 업로드와 새 host-authority 입력 업로드를 한 세션에서 동시에 활성화하지
   않는다.
3. 호스트 자신의 입력도 로컬 입력 버퍼에 넣고 actor당 tick 한 번만 처리한다. 서버
   loopback snapshot으로 호스트 캐릭터를 다시 움직이지 않는다.
4. Unity API, Transform, Animator, Physics는 메인 스레드에서만 호출한다.
5. 입력 batch 크기와 입력 history, 원장, tombstone, request dedupe 저장소는 모두 bounded로
   유지한다.
6. 네트워크 패킷 수가 많아져도 물리 시간이 늘어나지 않는다. host tick T에는 actor마다
   입력 T 하나만 소비한다.
7. 누락 입력은 마지막 held 입력을 최대 2 tick 유지한 뒤 neutral로 전환한다. Jump/Fire
   edge와 shot ID는 절대 재사용하지 않는다.
8. snapshot은 물리 실행 뒤 캡처한다. Unity 자동 물리와 `Physics.Simulate`를 동시에
   사용하지 않는다.
9. 공통 상호작용·오브젝트 수명·상태 효과·인게임 생명 주기 패킷은 **7000번대**에
   배치한다.
10. 훈련용 더미 캐릭터를 기준으로 완료 판정을 하지 않는다. 실제 `InGameScene`, 실제
    Room 참가자, 실제 캐릭터 프리팹으로 통합 검증한다.

## 3. 저장소 사전 조사 결과

### 3.1 패킷 충돌

패키지의 이동 후보 3101/3102는 develop 기준 저장소에서 아래 상호작용 용도로 사용 중이었다.
이 브랜치에서는 요구사항에 맞춰 상호작용을 7000~7002로 이전한다.

| ID | 현재 의미 |
|---:|---|
| 7000 | `CharacterInteractionRequest` |
| 7001 | `CharacterInteractionResponse` |
| 7002 | `CharacterInteractionNotification` |
| 3100~3199 | 구형 Player Action / Emote 확장 예약 |

따라서 패키지의 3101~3104를 그대로 추가하지 않는다. 이동 권위 패킷은 3200번대 배치안을
양쪽 공통 enum에서 승인한 뒤 구현한다.

| 후보 ID | 방향 | 의미 | 전송 |
|---:|---|---|---|
| 3200 | Client → Relay | `PlayerInputBatchRequest` | UDP |
| 3201 | Relay → Host | `PlayerInputBatchNotification` | UDP |
| 3202 | Host → Relay | `HostWorldSnapshotRequest` | UDP |
| 3203 | Relay → Clients | `WorldSnapshotNotification` | UDP |
| 3204~3299 | - | 이동/보정 확장 예약 | - |

이 표의 번호는 **충돌 없는 1차 배치안**이다. 이 브랜치에는 C# DTO/codec/registry와
`HostAuthorityNetworkService`까지 선행 구현하되, 서버 capability와 authority context가
확정되기 전에는 서비스가 비활성 상태라 3200/3202 패킷을 송신하지 않는다. 서버의
`PacketIdentifier.h`와 fixture를 같은 계약 변경에서 고정한 뒤 `Activate` 경계를 연결한다.

### 3.2 현재 런타임과 전환 지점

- Unity는 6000.3.22f1, Input System 1.20.0을 사용한다.
- `TimeManager.asset`의 현재 Fixed Timestep은 0.02초(50Hz)이고 3D Physics는 자동
  시뮬레이션이다. 호스트 모드는 1/60초와 수동 simulation을 단일 runner가 소유해야 한다.
- 로컬 캐릭터는 `OfflinePlayerController.Update()`가 `CharacterMotor`를 직접 실행한다.
- 원격 캐릭터는 `NetworkCharacterSpawner`가 로컬 프리팹에서 `CharacterMotor`와
  `CharacterController`를 제거/비활성화한 뒤 snapshot을 보간한다.
- `InGameEntryPoint`는 현재 로컬 캐릭터만 만들고 인게임용 네트워크 actor 월드를 조립하지
  않는다.
- 3003/3004 이동 동기화는 `PlayerMovementService`와
  `LocalCharacterStateReporter`가 담당한다.
- develop의 `CombatSliceBootstrap`은 `WanderDummyAI` 훈련용 더미를 런타임에 세 개
  생성했다. 이 브랜치에서는 생성 구현과 자산은 유지하되 `InGameEntryPoint`의 호출만
  주석 처리해 실제 플레이어 actor를 기본 검증 대상으로 사용한다.
- 현재 TCP header는 4바이트, UDP header는 8바이트다. 패키지 제안의 공통 8바이트 header를
  TCP에 임의 적용하지 않는다. requestId/ingressOrder는 payload 계약에 둔다.

## 4. 7000번대 공통 권위 패킷 배치

7000~7099를 아래 네 영역으로 나눈다. 아직 서버에 구현되지 않은 계약이므로 이 브랜치에서
기존 상호작용 번호를 이중 유지하지 않고 7000~7002로 직접 이전한다. 서버가 구현될 때도
동일 번호와 golden vector를 사용하며, 구형 3100~3102는 재사용하지 않는다.

### 4.1 공통 상호작용: 7000~7019

| ID | 방향 | 이름 | 핵심 필드 |
|---:|---|---|---|
| 7000 | Client → Relay | `CharacterInteractionRequest` | target kind, target identifier, action |
| 7001 | Relay → Client | `CharacterInteractionResponse` | relay 수락/거절 결과, action |
| 7002 | Relay → Clients | `CharacterInteractionNotification` | 검증된 actor, target, action |
| 7003~7019 | - | host routed request/result와 typed interaction 확장 예약 | - |

7000~7002는 현재 게임의 단순 상호작용 경로를 그대로 옮긴 최소 계약이다. revision과
requestId가 필요한 경쟁형 상호작용은 7003 이후의 host routed 계약으로 확장하고, 그때는
Relay 수락과 Host 최종 확정을 분리한다.

### 4.2 오브젝트 생성·삭제: 7020~7039

| ID | 방향 | 이름 | 핵심 필드 |
|---:|---|---|---|
| 7020 | Host → Relay | `HostObjectSpawnRequest` | entityId, prefabId, spawnRevision, transform, owner |
| 7021 | Relay → Clients | `ObjectSpawnNotification` | 검증된 spawn record |
| 7022 | Host → Relay | `HostObjectDespawnRequest` | entityId, expectedRevision, reason, hostTick |
| 7023 | Relay → Clients | `ObjectDespawnNotification` | entityId, tombstoneRevision, reason |
| 7024 | Host → Relay | `HostObjectStateRequest` | entityId, expectedRevision, state payload |
| 7025 | Relay → Clients | `ObjectStateNotification` | entityId, newRevision, state payload |
| 7026~7039 | - | attach/detach/ownership 확장 예약 | - |

Spawn과 despawn은 Entity registry를 유일한 존재 기준으로 삼는다. despawn tombstone보다 늦은
snapshot 또는 spawn revision으로 삭제된 Entity를 되살리지 않는다.

### 4.3 상태 효과 적용·해제: 7040~7059

| ID | 방향 | 이름 | 핵심 필드 |
|---:|---|---|---|
| 7040 | Host → Relay | `HostStateEffectApplyRequest` | effectInstanceId, target, kind, startTick, duration, source |
| 7041 | Relay → Clients | `StateEffectAppliedNotification` | authoritative effect record |
| 7042 | Host → Relay | `HostStateEffectRemoveRequest` | effectInstanceId, target, endTick, reason |
| 7043 | Relay → Clients | `StateEffectRemovedNotification` | effectInstanceId, target, endTick, reason |
| 7044~7059 | - | stack/refresh/dispel 확장 예약 | - |

효과의 적용 결과는 snapshot의 모터 상태에도 반영한다. snapshot을 복원한 뒤 같은 과거
넉백/기절 이벤트를 다시 더하지 않도록 `effectInstanceId`와 적용 tick watermark를 둔다.

### 4.4 인게임 생명 주기: 7060~7079

기존 로비의 1016~1018 게임 시작 요청/알림은 그대로 유지한다. 7060번대는 씬 진입 후의
authoritative 월드 수명과 단계 전환에만 사용한다.

| ID | 방향 | 이름 | 핵심 필드 |
|---:|---|---|---|
| 7060 | Host → Relay | `HostGameLifecycleRequest` | lifecycleRevision, phase, effectiveTick, seed |
| 7061 | Relay → Clients | `GameLifecycleNotification` | 검증된 phase와 effectiveTick |
| 7062 | Client → Relay | `GameLifecycleReadyRequest` | lifecycleRevision, loaded baseline |
| 7063 | Relay → Host | `GameLifecycleReadyNotification` | actor, lifecycleRevision, 준비 상태 |
| 7064 | Host → Relay | `HostGameResultRequest` | finalRevision, result records |
| 7065 | Relay → Clients | `GameResultNotification` | 확정 결과와 teardown tick |
| 7066~7079 | - | phase/round/checkpoint 확장 예약 | - |

상태 전이는 `Loading → BaselineReady → Countdown → Playing → Result → Teardown` 순서로
제한한다. 같은 revision 재전송은 멱등이고, 이전 revision은 거절한다.

### 4.5 예약: 7080~7099

원자 transaction 분할, host 복구, 대용량 baseline 확장을 위해 비워 둔다. 임시 디버그
패킷에 사용하지 않는다.

### 4.6 현재 C# 선행 Wire 계약

패키지의 공통 8-byte header를 TCP에 복사하지 않는다. 아래 body는 기존 네트워크 계층이
붙이는 header와 분리되어 있으며 모든 정수/float는 Little Endian이다.

| 전송 | Header | 신규 패킷 |
|---|---:|---|
| UDP | 8 bytes: `u16 size, u16 id, u32 sequence` | 3200~3203 |
| TCP | 4 bytes: `u16 size, u16 id` | 7000~7002, 7020~7023, 7040~7043, 7060~7063 |

공통 `HostAuthorityWorldContext`는 body offset 0부터 `u64 roomId`, `u32 worldEpoch`,
`u32 authorityEpoch` 순서의 16 bytes다. 현재 저장소의 RoomId/EntityId 계약을 따라 패키지
초안의 `u32 roomId`, `u32 entityId`를 각각 `u64`, `u16`으로 조정했다.

#### 이동 body

| ID | Body bytes | 배치 |
|---:|---:|---|
| 3200/3201 | `19 + 22 × count` | context(0), actor `u16`(16), count `u8`(18), command[](19) |
| 3202/3203 | `27 + 51 × count` | context(0), snapshotId(16), hostTick(20), partIndex(24), partCount(25), count(26), character[](27) |

22-byte input command는 `inputTick u32`(0), `moveX i8`(4), `moveZ i8`(5),
`aimYaw u16`(6), `aimPitch i16`(8), `held u16`(10), `pressed u16`(12),
`shotId u32`(14), `viewTick u32`(18) 순서다. batch count는 1~8이다.

51-byte character record는 `entity u16`(0), `stateRevision u32`(2),
`lastResolvedInputTick u32`(6), position xyz(10), yaw(22), motor velocity xyz(26),
external velocity xyz(38), flags `u8`(50) 순서다. part당 record 수는 1,200-byte UDP
권장 상한으로 계산하며 현재 22개다.

#### 7000번대 body

| ID | Body bytes | 배치 |
|---:|---:|---|
| 7000 | 10 | targetKind `u8`, targetId `u64`, action `u8` |
| 7001 | 3 | result `u16`, action `u8` |
| 7002 | 12 | actor `u16`, targetKind `u8`, targetId `u64`, action `u8` |
| 7020/7021 | 56 | context, entity `u16`, prefab `u32`, revision `u32`, position xyz, quaternion xyzw, owner `u16` |
| 7022/7023 | 28 | context, entity `u16`, revision `u32`, reason `u16`, hostTick `u32` |
| 7040/7041 | 34 | context, effectId `u32`, target `u16`, definition `u16`, startTick `u32`, endTick `u32`, source `u16` |
| 7042/7043 | 28 | context, effectId `u32`, target `u16`, endTick `u32`, reason `u16` |
| 7060/7061 | 29 | context, lifecycleRevision `u32`, phase `u8`, effectiveTick `u32`, seed `u32` |
| 7062 | 25 | context, lifecycleRevision `u32`, baselineRevision `u32`, ready `u8` |
| 7063 | 27 | context, actor `u16`, lifecycleRevision `u32`, baselineRevision `u32`, ready `u8` |

고정 벡터는 `HostAuthorityMovementProtocolTests`, `HostAuthorityCommonProtocolTests`,
`InteractionProtocolTests`가 검증한다. 서버 구현 시 같은 body fixture에 서버 framing을 붙여
C++ encode/decode를 상호 검증한다.

## 5. 런타임 목표 구조

```text
PlayerInputReader / Relay input queue
                 │
                 ▼
          HostInputBuffer (actor별)
                 │  tick T 입력 하나
                 ▼
          HostWorldRunner (60Hz 단일 소유자)
                 │
       ┌─────────┼──────────┐
       ▼         ▼          ▼
 CharacterMotor  Ledgers  Effect timeline
       │         │          │
       └─────────┼──────────┘
                 ▼
        Physics.Simulate(1/60)
                 ▼
       물리 후 snapshot/transaction
                 ▼
             C++ Relay
```

`HostWorldRunner`의 tick 순서는 다음으로 고정한다.

1. 해당 tick에 유효한 lifecycle/월드 command를 `ingressOrder` 순서로 적용한다.
2. EntityId 오름차순으로 actor마다 입력 T를 하나 해결한다.
3. 모터, 상태 효과 타이머, 아이템/공격/그림 규칙을 실행한다.
4. 3D Physics를 정확히 한 번 실행한다.
5. 충돌 결과와 원장 transaction을 확정한다.
6. 모든 actor와 동적 오브젝트의 물리 후 상태를 캡처한다.
7. snapshot rate 경계라면 relay로 전송한다.

## 6. 전체 단계와 세부 하위 계획

### G0. 공통 계약 고정

#### G0-1. ID와 transport 승인

- 클라이언트 `PacketId`와 서버 `PacketIdentifier` 전체 정수 충돌 검사
- 이동 3200번대와 공통 권위 7000번대 표 승인
- 패킷별 TCP/UDP, 요청/응답/알림 방향 고정
- 구형 모드와 host-authority 모드의 negotiation 필드 고정
- protocolVersion, schemaVersion, manifest hash, authority epoch 고정

완료 기준: C#/C++ enum과 fixture가 일치하고, 버전/모드가 다른 세션은 게임 진입 전에
명시적으로 거절된다.

#### G0-2. DTO와 검증 규칙

- 공통 `WorldContext(roomId, epoch)`와 Entity 폭 확정
- requestId, ingressOrder, revision, tick wrap 규칙 확정
- count, 길이, float, enum, endpoint/session/소유권 검증표 작성
- 한 UDP datagram에 논리 패킷 하나, 권장 1200바이트 이내 분할 규칙 고정

완료 기준: malformed/truncated/trailing/unknown enum fixture가 양쪽에서 동일하게 거절된다.

### G1. 호스트 고정 tick 코어

#### G1-1. 입력 모델과 재정렬 버퍼

- 월드 XZ quantized 입력, aim, held, pressed, shot/view tick 모델
- actor별 최대 256개 입력 보관
- 역순 삽입, 동일 중복 허용, 같은 tick의 다른 내용 거절
- resolved 과거 입력 거절
- held 2 tick 후 neutral, edge/shot 재사용 금지
- 실제 입력 또는 fallback으로 확정한 `lastResolvedInputTick` 제공

완료 기준: 역순/중복/미래/장기 유실/tick wrap 테스트에서 jump/fire가 두 번 실행되지 않는다.

#### G1-2. HostWorldRunner

- 60Hz 고정 tick의 유일한 소유자
- actor를 EntityId 오름차순으로 실행
- actor별 한 입력, 월드 물리 한 번, 물리 후 capture
- runner 중복 생성 방지와 Physics simulation mode 복구
- 메인 스레드 큐 경계 제공

완료 기준: batch 입력 수와 무관하게 actor당 tick당 `Simulate`가 한 번만 호출된다.

#### G1-3. 공유 CharacterMotor 계약

- 기존 카메라 기준 로컬 API 유지
- 카메라 없는 월드 입력 API 추가
- 중립 입력에서도 중력/외력/착지 타이머 진행
- 위치, yaw, motor velocity, external velocity, grounded, carry 상태 Capture/Restore
- reconciliation은 PhysicsRoot 복원 후 VisualRoot offset만 감쇠하도록 경계 제공

완료 기준: 동일 초기 상태와 동일 입력 sequence가 host/prediction에서 같은 결과를 만든다.

### G2. 훈련용 더미 비활성 InGame 수직 통합

#### G2-1. 인게임 호스트 활성화

- `InGameEntryPoint`에서 `RoomSnapshot.HostPlayerId == UserSession.PlayerId` 판정
- host-authority negotiation이 완료된 경우에만 `InGameHostAuthorityBootstrap` 활성화
- 기존 `OfflinePlayerController`의 직접 이동을 중지하고 로컬 입력을 host buffer로 전달
- 로컬 actor snapshot loopback은 물리에 적용하지 않고 진단/ACK에만 사용
- 호스트 변경/scene unload 시 runner, static binding, Physics 설정을 원복

완료 기준: 호스트 로컬 캐릭터가 한 키 입력으로 한 tick에 한 번만 이동한다.

#### G2-2. 실제 참가자 authoritative actor 생성

- TCP Room 참가자/Entity registry만 spawn 근거로 사용
- 실제 선택 skin의 캐릭터 프리팹 사용
- 호스트에서는 원격 actor의 `CharacterController`와 `CharacterMotor`를 유지하고 카메라 없이
  `ConfigureAuthoritative` 호출
- 일반 클라이언트에서는 기존 보간 actor 경로 유지
- join/leave 중 tick 명단 변경은 tick 경계 command queue에서 처리
- unknown snapshot pending과 despawn tombstone을 bounded 보관

완료 기준: 실제 방 참가자 두 명이 InGameScene에서 서로 다른 입력으로 이동·점프한다.

#### G2-3. 훈련용 더미 자동 생성 비활성화

- `InGameEntryPoint`의 `CombatSliceBootstrap.SpawnDummyTargets` 호출만 주석 처리
- `MapLayoutConfig`의 더미 배치 값과 `DUMMY_TARGET` ID는 개발 도구 호환을 위해 유지
- `PF_DummyTarget`, `WanderDummyAI`, 전용 재질과 PrefabCatalog 항목 유지
- combat smoke test 대상을 실제 두 번째 참가자 actor로 교체

완료 기준: InGameScene에 `DummyTarget_*`/`WanderDummyAI`가 생성되지 않고 모든 통합 테스트가
실제 참가자 actor를 사용한다.

#### G2-4. 이동 snapshot 왕복

- 3200 input batch relay 입력을 main-thread queue로 전달
- 30Hz snapshot 생성과 3202 전송, relay 즉시 3203 fan-out
- actor별 `lastResolvedInputTick`, stateRevision 포함
- 호스트 자기 record는 재시뮬레이션하지 않음

완료 기준: 두 빌드 창에서 30~144 렌더 FPS와 60Hz simulation이 분리되고 짧은 점프가
누락되지 않는다.

### G3. 7000번대 공통 상호작용과 오브젝트 수명

#### G3-1. Typed command 수신

- 7000 payload를 interaction kind별 typed payload로 decode
- relay가 확정한 actor와 room/epoch만 신뢰
- host main-thread command queue에서 `ingressOrder`로 정렬
- actor 상태, 거리, target 존재, expectedRevision, phase 권한 검증
- `(actor, requestId)` 결과 cache로 중복 실행 방지

#### G3-2. 원자적 interaction transaction

- validation 중에는 월드를 변경하지 않음
- commit 단계에서 world/inventory/attachment revision을 한 transaction으로 변경
- 실패 시 부분 적용 없이 개인 결과만 반환
- 성공 시 모든 참가자에게 동일 transaction을 전파

#### G3-3. Spawn/despawn registry

- 호스트만 EntityId 할당 요청 또는 서버 할당 범위를 사용
- prefab allowlist, spawn revision, owner, position 검증
- despawn 이유와 tombstone revision 기록
- late snapshot/duplicate spawn/duplicate despawn 멱등 처리

완료 기준: 두 actor가 같은 아이템을 동시에 주우면 정확히 한 명만 성공하고, 삭제된
오브젝트가 늦은 패킷으로 되살아나지 않는다.

### G4. 상태 효과와 전투 권위

#### G4-1. 효과 timeline

- `effectInstanceId` 기준 Apply/Refresh/Remove 멱등성
- stun/knockback/carry restriction을 host tick으로 진행
- `StunnableActor.Update/Time.time` 의존 로직을 runner tick 계약으로 이동
- effect 시작/종료를 7040~7043으로 전파
- snapshot restore와 effect notification의 이중 적용 방지

#### G4-2. 공격 순차 통합

- Melee: host overlap/sweep와 cooldown 검증
- Hitscan: Fire edge + shotId, host raycast, bullet Entity 미생성
- Projectile: 7020 spawn, swept query/CCD, TTL, 7022 despawn
- 폭발: 대상별 한 번만 효과 적용, 자기 피격 규칙 명시
- replay 중 sound/fire/transaction 재발행 금지

완료 기준: 중복 Fire, 순서 역전, 공중 피격, 벽 충돌에서도 피해·기절·넉백이 한 번만
확정된다.

### G5. 아이템과 그림 원장

#### G5-1. ItemLedger

- offer/선택/inventory/world 상태와 revision
- pickup/use/drop/round cleanup 원자 transaction
- carry/stun/phase/cooldown 규칙을 호스트에서 검증

#### G5-2. PaintingLedger

- Painting EntityId, CanvasId, content revision 분리
- 절도 hold, 운반, stun drop, 집 배치, 밤 종료 귀속 처리
- chain theft와 동시 hold를 ingressOrder로 단일 확정

#### G5-3. Canvas edit lease

- canvas당 단일 writer lease
- stroke begin/points/end/own undo를 author와 point index로 검증
- phase 경계에서 freeze하고 baseline에 vector content 포함

완료 기준: 모든 참가자의 item/painting/canvas revision이 같고 타인의 stroke를 undo할 수
없다.

### G6. 게임 생명 주기와 복구

#### G6-1. InGame lifecycle

- 1018 수신 후 씬 로드는 유지
- InGame 로딩 완료/baseline 준비를 7062로 보고
- 호스트가 전원 준비 또는 timeout 뒤 effective tick을 지정
- countdown, phase, result, teardown을 revision 기반으로 전환
- phase 경계에서 입력/상호작용 허용표 적용

#### G6-2. late join/resync

- snapshot만으로 부족한 Entity/원장/canvas/effect baseline 요청
- baseline ID와 snapshot 기준 tick을 원자 적용
- 적용 중 들어온 미래 delta를 bounded queue에 보관 후 순서대로 적용

#### G6-3. host 장애와 epoch

- host disconnect 시 기존 epoch 메시지 거절
- relay가 새 host/epoch를 확정하기 전 월드 mutation 중지
- 캐시된 baseline과 transaction watermark로 새 host 부트스트랩
- migration 미지원 단계에서는 명시적 match abort로 처리하고 조용히 계속하지 않음

완료 기준: load 지연, 재접속, host 종료에서 잘못된 epoch의 명령이 적용되지 않고 결과가
명시적으로 복구 또는 종료된다.

## 7. 파일 단위 작업 예상

| 영역 | 주요 파일/신규 컴포넌트 |
|---|---|
| 호스트 코어 | `HostInputModels`, `HostInputBuffer`, `HostWorldSimulation`, `HostWorldRunner` |
| 공유 모터 | `CharacterMotor`, `CharacterMotorState`, `HostAuthoritativeCharacter` |
| 인게임 조립 | `InGameEntryPoint`, 신규 `InGameHostAuthorityBootstrap`, host actor spawner |
| 이동 Wire | `PacketModels`, `HostAuthorityMovementMessages`, `MessageSerialization` |
| NetworkEvent/Service | `HostAuthorityNetworkService`, `AppCompositionRoot`, `AppServices` |
| 7000 Wire | `HostAuthorityCommonMessages`, interaction codec, C++ 공통 enum/packet/handler |
| 월드 원장 | 신규 `HostObjectRegistry`, `ItemLedger`, `EffectLedger`, `PaintingLedger` |
| 기존 전환 | `PlayerMovementService`, `NetworkCharacterSpawner`, `StunnableActor` |
| 더미 비활성화 | `InGameEntryPoint` 호출부 주석, 기존 dummy prefab/code 유지 |
| 테스트 | Editor 단위 테스트, PlayMode InGame 테스트, 2-build 실제 relay smoke test |

공유 enum/codec 변경은 C#과 C++가 같은 계약 커밋에서 함께 바뀌어야 한다. 그 외 호스트
코어와 원장은 fake 입력/actor로 독립 개발한다.

## 8. 검증 계획

### 8.1 Editor 단위 테스트

- 입력 역순, 동일 중복, 충돌 중복, stale, capacity, wrap-around
- 2 tick held fallback과 edge 제거
- actor 실행 순서와 tick당 한 번 실행
- physics callback 전 Simulate, callback 후 Capture 순서
- requestId dedupe와 revision compare
- spawn/despawn tombstone
- effect apply/remove 중복과 snapshot watermark
- lifecycle의 허용/금지 전이

### 8.2 PlayMode InGame 테스트

- `InGameScene`을 실제 `InGameEntryPoint`로 진입
- Room 참가자 2명의 실제 캐릭터 프리팹 생성 확인
- `WanderDummyAI`가 0개인지 확인
- 호스트 로컬과 원격 actor 모두 CharacterController 충돌 확인
- 점프, 벽, 공중 넉백, 착지 기절, 아이템 동시 습득 확인
- scene unload 뒤 Physics mode와 fixedDeltaTime 복구 확인

### 8.3 실제 relay 2-build 테스트

1. 빌드 A가 방을 만들고 실제 GameStart로 InGame 진입한다.
2. 빌드 B가 참가하고 같은 scene/baseline revision을 확인한다.
3. A/B가 동시에 이동·점프하고 10초 뒤 위치와 resolved tick을 비교한다.
4. 5% loss, 100ms 지연, 역순 입력을 주입한다.
5. 같은 아이템 동시 습득, 상태 효과 적용/해제, projectile spawn/despawn을 확인한다.
6. phase 전환과 결과/teardown을 확인한다.
7. 호스트 종료 시 현재 지원 단계에 맞는 복구 또는 명시적 종료를 확인한다.

### 8.4 완료 지표

- actor당 host tick당 simulation 호출: 정확히 1회
- 월드 physics step: host tick당 정확히 1회
- duplicate jump/fire/interaction/효과: 0회
- bounded 저장소의 무제한 증가: 0개
- 실제 참가자 2인 위치·원장 revision 불일치: 0건
- InGame 자동 생성 훈련용 더미: 0개
- 구형 3003과 새 입력 경로 동시 활성화: 0회

## 9. 권장 변경 묶음

서로 검토 가능한 크기를 유지하기 위해 다음 순서로 분리한다.

1. G0 조사 문서와 공통 ID 계약
2. 입력 버퍼·월드 simulation 순수 코어와 단위 테스트
3. CharacterMotor Capture/Restore와 authoritative actor
4. HostWorldRunner의 Physics 단일 소유와 PlayMode 테스트
5. InGame host bootstrap과 실제 참가자 spawn, EntryPoint의 더미 호출 주석 처리
6. 3200번대 이동 Wire 수직 통합
7. 7000번대 공통 interaction/object/effect/lifecycle Wire
8. Item/Combat/Painting 원장
9. baseline/resync/host 장애 처리와 부하·loss 검증

각 변경에서 실행한 테스트와 아직 실행하지 못한 실제 멀티 빌드 검증을 구분하여 기록한다.

## 10. feature-client-host 현재 구현 상태

### 완료된 기반

- 7000~7002 공통 상호작용 ID 이전과 TCP codec/registry/golden vector
- 7020~7023 오브젝트 생성·삭제, 7040~7043 상태 효과 적용·해제,
  7060~7063 인게임 lifecycle/ready의 Unity 타입 없는 TCP DTO·codec·registry
- 3200~3203 입력 batch와 host snapshot의 UDP DTO·codec·MTU 분할 기준
- `HostAuthorityNetworkService`의 capability 이후 명시적 활성화 경계, context/역할 검증,
  host 자기 입력·snapshot loopback 차단, 앱 수명 구독/해제
- actor별 bounded 입력 버퍼, 역순/중복/stale 처리, 2 tick held fallback과 edge 제거
- 60Hz 단일 `HostWorldRunner`, actor당 tick당 한 번 실행, 물리 후 snapshot capture
- `CharacterMotor`의 카메라 없는 authoritative 입력과 내부 상태 Capture/Restore
- 실제 Room Entity/캐릭터 프리팹 기반 `InGameHostAuthorityBootstrap`
- 상호작용 이동 잠금 중에도 neutral host tick을 계속 제출하는 입력 경계
- 훈련용 DummyTarget 구현/자산은 유지하고 `InGameEntryPoint` 생성 호출만 주석 처리

### 서버 연결 전 남은 작업

- C++ `PacketIdentifier`/packet/handler와 C# golden fixture의 상호 검증
- capability/authority context 패킷을 실제 로그인·게임 시작 흐름에 연결
- 일반 클라이언트의 3200 입력 송신과 3203 prediction/reconciliation/interpolation
- host object registry, tombstone, effect/interaction/lifecycle ledger를 실제 게임 규칙에 연결
- join/leave를 tick 경계 command queue로 옮기고 baseline/resync 구현
- Unity PlayMode 실제 InGame 2인 테스트와 C++ relay 2-build 테스트

현재 서버가 host-authority를 승인하지 않으면 `HostAuthorityNetworkService`는 비활성이라
신규 패킷을 송신하지 않는다. InGame의 임시 호스트 preview는 실제 방장/Room 캐릭터로
60Hz 코어를 확인하되, 네트워크는 기존 경로 하나만 유지한다.
