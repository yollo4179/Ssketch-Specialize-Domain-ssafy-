# 호스트 권위 이동·점프 동기화 트러블슈팅

- 작성일: 2026-09-08
- 대상 브랜치: `test/host-authority-intergration`
- 관련 커밋: `5b618c5` (이동·점프), `0d0f192` (로컬 Animator·reconcile),
  이 문서를 포함한 최신 UDP 시계 relay 보정
- 대상 환경: Unity 6000.3.22f1, 호스트 권위 이동 프로토콜 `3101~3104`, 시계 `9111~9114`

## 1. 문제 요약

호스트 권위 이동을 연결한 뒤 다음 현상이 함께 나타났다.

1. 게스트의 로컬 플레이어가 입력을 받아 위치는 바뀌지만 걷기·달리기·점프 모션이
   갱신되지 않거나 늦고 심하게 떨려 화면상 움직이지 않는 것처럼 보였다.
2. `FaceCameraDirection`이 꺼진 상태에서도 캐릭터가 이동 방향을 바라보지 않았다.
3. 호스트가 점프하면 게스트 화면에서 캐릭터가 여러 번 순간이동하고, 간헐적으로
   Terrain 아래에 끼인 뒤 위치 갱신이 멈춘 것처럼 보였다.
4. 짧게 누른 점프가 늦게 반응하거나 아예 전달되지 않았다.
5. 새 참가자가 들어와 웨이팅룸 권위 epoch가 교체될 때 호스트의
   `HostAuthorityWorldBridge.OnSimulationStarted()`에서 `NullReferenceException`이 발생하고,
   참가 직후 준비 상태가 상대 화면에 반영되지 않을 수 있었다.
6. 점프를 여러 번 하거나 오래 움직인 뒤 어느 순간부터 게스트 입력과 위치 동기화가
   함께 끊긴 것처럼 보였다.
7. 게스트가 방을 나간 직후 호스트가 보내는 모든 3103이 `host_snapshot_state_rejected`로
   거부되고 10초 뒤 권위 세션 전체가 중단됐다.

> 이 문서에서 확인한 첫 번째 문제는 **Transform 자체의 이동 실패가 아니라 모델과
> Animator가 정지해 보인 문제**다. `transform.position`도 변하지 않는다면 §7의 별도
> 진단 순서를 따라 입력·세션·tick 경로부터 확인한다.

## 2. 정상 데이터 흐름

```text
Input System (Update)
  -> PlayerInputStream (host tick별 불변 명령)
  -> 게스트: PredictiveCharacterMotor로 즉시 예측
  -> 호스트: HostAuthorityWorldBridge에서 권위 물리 실행
  -> 3104 CharacterStateSnapshot
  -> HostSnapshotBuffer
  -> 게스트 로컬: reconcile / 원격 캐릭터: 보간·제한 외삽
  -> Transform + VisualRoot + Animator

게스트 9111 clock probe
  -> 서버 9112 relay
  -> 현재 Unity 호스트가 완료 tick과 단조 시각을 채운 9113
  -> 서버 9114 relay
  -> 게스트의 EstimatedHostTick 재보정
```

문제는 한 지점이 아니라 입력 edge, 예측 회전, Animator writer·컬링, 권위/예측 모터의
충돌 순서, reconcile 화면 보정, 스냅샷 보간, 외삽, 충돌체 수명에서 각각 발생했다.
한 증상만 가려도 다른 경로에서 다시 순간이동할 수 있으므로 아래 원인을 함께 고쳐야 했다.

## 3. 원인 분석

### 3.1 로컬 Animator가 네트워크 tick에 묶이고 writer가 겹침

호스트 권위 시뮬레이션이 시작되면 기존 `OfflinePlayerController`를 중지한다. 게스트의
로컬 위치는 `HostAuthorityLocalCharacter`와 `PredictiveCharacterMotor`가 계속 계산했지만,
최초 경로는 `PlayerAnimatorDriver`를 갱신하지 않았다.

결과적으로 캡슐과 Transform은 이동해도 모델은 Idle 상태에 남았다. 카메라만 움직이는
1인칭 화면에서는 플레이어 전체가 멈춘 것처럼 오인하기 쉬웠다.

예측 상태를 원격용 `RemoteAnimatorDriver`에 연결한 첫 보정 뒤에는 모션이 나오지만 다른
문제가 드러났다. 게스트는 새 입력 tick과 3104 reconcile 시점에만 Animator를 갱신하고,
호스트는 `HostAuthoritativeCharacter`도 같은 로컬 Animator를 권위 tick에서 다시 썼다.
따라서 렌더 프레임의 최신 입력과 이전 tick/확정 상태가 `Speed`를 번갈아 덮어 애니메이션이
늦고 0/1 사이에서 떨렸다.

로컬 Animator는 네트워크 상태를 표현하는 원격 Animator와 수명이 다르다. 로컬은 매 렌더
프레임의 `PlayerInputFrame`을 단일 writer로 즉시 반영하고, 권위 actor와 reconcile은 로컬
Animator를 쓰지 않아야 한다.

### 3.2 1인칭 Renderer 숨김과 Animator 컬링의 충돌

로컬 캐릭터 프리팹의 Animator는 `CullUpdateTransforms`이고, 1인칭에서는
`LocalFirstPersonVisibility`가 모든 로컬 Renderer에 `forceRenderingOff`를 적용한다.
Renderer가 보이지 않는 동안 뼈 갱신이 컬링됐다가 3인칭 전환이나 가시성 변경 시 따라잡으면
모션이 멈추거나 늦게 튀는 것처럼 보일 수 있다. 원격 캐릭터와 달리 로컬 캐릭터는 시점과
무관하게 `AlwaysAnimate`로 유지해야 한다.

### 3.3 권위 모터와 예측 모터의 yaw 계산 규칙 불일치

기존 구현은 몸 방향에 조준 yaw를 바로 넣거나 서로 다른 회전 보간을 사용했다.
`FaceCameraDirection == false`인 설정에서는 몸이 이동 벡터를 바라봐야 한다. 예측 결과와
호스트 확정 스냅샷의 yaw 규칙이 다르면 reconcile할 때마다 VisualRoot가 튄다.

### 3.4 권위/예측 모터의 충돌 순서와 reconcile 화면 연속성 불일치

권위 `CharacterMotor`는 한 tick을 수평·외력 `CharacterController.Move`와 수직
`CharacterController.Move`로 나눠 실행했다. 예측 `PredictiveCharacterMotor`는 두 벡터를
합친 대각 이동 한 번으로 처리했다. 총 이동 벡터가 같아도 경사면·계단·접지에서 PhysX의
충돌 결과가 달라져, 게스트 로컬 위치가 30Hz 확정 snapshot마다 되감겼다.

reconcile도 새 보정 때 `predictedBefore - correctedPosition`으로 offset을 다시 만들었다.
직전 보정이 아직 남아 있으면 실제 `VisualRoot.position`은 `predictedBefore`와 다르므로 기존
offset이 30Hz마다 사라졌다가 다시 생기는 톱니형 떨림이 발생했다. 과거 확정 위치와 현재
선행 예측 위치를 직접 비교해 정상 이동량까지 오차나 teleport로 판단하는 문제도 있었다.

예측 모터는 권위 모터와 같은 수평→수직 Move 순서를 사용하고, reconcile 뒤에는 재실행이
끝난 현재 위치끼리 오차를 계산한다. 화면 offset은 보정 직전 실제 `VisualRoot.position`을
기준으로 다시 만들어 표시 연속성을 유지한다.

### 3.5 같은 host tick 뒤쪽에서 발생한 Jump edge 유실

`JumpPressed`와 `FirePressed`는 한 렌더 프레임만 참인 edge다. `Update()`가 같은 host tick
안에서 여러 번 실행되면 다음 순서가 가능하다.

1. 첫 `Update`: 이동만 든 tick `T` 명령을 기록한다.
2. 다음 `Update`: Space 입력 edge가 발생한다.
3. tick `T` 명령은 불변이므로 다시 기록하지 않는다.
4. edge를 보관하지 않으면 점프가 어느 명령에도 실리지 않는다.

이 때문에 점프가 누락되거나 다음 키 입력과 겹쳐 늦게 반응했다.

### 3.6 30Hz 스냅샷에 비해 작은 보간 버퍼

기본 보간 지연은 80ms이고 스냅샷은 약 30Hz, 즉 약 33.3ms 간격이다. 기존 용량 3은
약 66.7ms의 간격만 안정적으로 포함하므로 80ms 과거를 그릴 때 가장 오래된 표본이 이미
밀려날 수 있었다. 지터나 datagram 유실이 더해지면 보간 대신 최신 상태 외삽과 고정이
반복되어 순간이동처럼 보였다.

### 3.7 접지 유지용 음수 Y 속도를 실제 하강으로 외삽

`CharacterController` 기반 모터는 접지 유지를 위해 접지 상태에서도 작은 음수 Y 속도를
가질 수 있다. 원격 렌더러가 이 값을 그대로 외삽하면 다음 스냅샷을 기다리는 동안 모델을
Terrain 아래로 내린다. 이후 새 확정 위치가 오면 위로 복귀하면서 수직 텔레포트가 생긴다.

### 3.8 호스트 전환 뒤 같은 Entity의 충돌체가 두 개 남음

게스트 표시용 `HostAuthorityCharacterSpawner`가 먼저 만든 보간 캐릭터는
`CharacterController`를 포함한다. 로컬 클라이언트가 물리 호스트로 전환될 때 spawner만
비활성화하고 기존 캐릭터를 제거하지 않으면, 새 권위 actor와 예전 표시 actor가 같은
Entity를 나타내면서 서로 충돌할 수 있었다. 경사면이나 점프 착지에서 끼임과 보정 폭이
커지는 원인이 됐다.

### 3.9 같은 프레임의 epoch 종료·시작에서 Runner 재생성 실패

참가자 명단이 바뀌면 서버는 새 `9103 AuthorityContext`와 `9105 SimulationStarted`를 연속으로
보낸다. 클라이언트는 `9103`을 처리하며 기존 `HostWorldRunner`를 `Destroy`했지만 Unity의
`Destroy`는 프레임 끝에 실행된다. 같은 네트워크 Pump에서 바로 `9105`를 처리해
`AddComponent<HostWorldRunner>()`를 다시 호출하면 `[DisallowMultipleComponent]`가 아직 남은
기존 컴포넌트를 보고 추가를 거부한다. 반환값 `null`에 `Configure()`를 호출한 것이 예외의
직접 원인이었다.

Runner와 로컬 `HostAuthoritativeCharacter`는 Bridge 수명 동안 하나만 유지하고, epoch 종료에는
등록과 물리 실행만 끈 뒤 다음 시작에서 재설정해야 한다. 재설정 시 상태 revision과 마지막
입력도 초기화해 이전 epoch 상태가 새 snapshot에 섞이지 않게 한다.

### 3.10 참가 직후 준비 알림의 명단 반영 순서

상대 클라이언트가 `GameReadyNotification`을 받았을 때 해당 플레이어가 아직 로컬
`RoomSnapshot` 명단에 없으면 기존 `UpdatePlayer()`는 알림을 그대로 버렸다. 참가와 준비가
짧은 간격으로 이어지는 경계에서는 한 번 버린 준비 상태를 복구할 후속 전체 snapshot이 없어
상대 화면이 계속 `대기 중`으로 남을 수 있다.

명단에 없는 플레이어의 준비 알림은 PlayerId별로 잠시 보관하고, `RoomJoinNotification`을
적용할 때 가장 최근 값을 합친다. 방 참가·생성·퇴장 시 보류 표를 비워 다른 방의 상태가
섞이지 않게 한다.

### 3.11 시계 relay 누락으로 미래 입력 버퍼가 포화됨

클라이언트는 1초마다 `9111 HostClockProbeRequest`를 보냈지만 서버 UDP dispatch는 3101과
3103만 처리했다. 호스트에 probe를 전달하는 9112와 호스트 회신 9113 구현도 클라이언트
registry와 Bridge에 없었다. 결과적으로 `HostAuthoritySession.HasClock`은 실제 서버에서
계속 false였고, 게스트는 9105 수신 시점의 로컬 시계만으로 호스트 tick을 추정했다.

호스트가 렌더·물리 부하로 잠깐 밀려도 게스트의 로컬 시계는 계속 흐른다. 이 오차가 누적되면
게스트가 실제 호스트 tick보다 먼 미래의 입력을 만든다. `HostInputBuffer`는 256개 미래 입력을
채운 뒤 새 입력을 `RejectedCapacity`로 거절하므로, 화면에서는 점프 연타 직후 UDP 전체가
끊긴 것처럼 보일 수 있다. 점프 bit 자체가 잘못된 것이 아니라, 반복 조작 중 드러난 시간축
불일치와 버퍼 포화가 원인이다.

9111→9112→9113→9114를 모두 연결해 실제 호스트 완료 tick으로 1Hz 재보정하고, 별도 안전장치로
게스트의 새 입력 tick을 최근 3104의 `LastResolvedInputTick + 12` 이하로 제한한다. 시계 응답
일부가 유실돼도 256칸 버퍼를 채울 수 없고, 제한 중에도 Jump/Fire edge latch는 유지된다.

### 3.12 수평 Move 뒤 접지 플래그 유실로 3000틱에서 snapshot이 거부됨

`CharacterController.Move`는 수평 이동만 실행해도 직전 수직 Move의 Below 충돌 플래그를
지울 수 있다. 기존 권위·예측 모터는 수평 Move 뒤 `isGrounded`만 읽었으므로 실제로는 바닥
위인데도 접지 유지 속도로 초기화하지 못하고 중력 `-20`을 계속 누적했다.

60Hz에서 약 50초가 지난 `hostTick=3000` 부근에 `MotorVelocityY`가 서버 검증 범위
`-1000`을 벗어났다. 그 뒤 모든 3103이 `host_snapshot_malformed`로 거부되고, 10초 뒤
`host_snapshot_stalled`가 권위 세션을 종료해 양쪽 원격 캐릭터가 함께 멈췄다.

수평 Move 전 접지 상태를 수직 계산까지 보존하고, 실제 공중 낙하는 50m/s 종단속도로
제한했다. 종료된 권위 context에서는 9111 시계 probe도 더 이상 보내지 않는다.

`CollisionFlags.Below`, 읽기 전용 `isGrounded`, 기존/수정 코드와 서버 `-1000` 검증까지의
상세 흐름은 [CharacterController 접지 판정 트러블슈팅](CHARACTER_CONTROLLER_IS_GROUNDED_AND_BELOW.md)에
정리했다.

### 3.13 퇴장 Entity가 호스트 Runner에 남아 snapshot 전체가 거부됨

TCP `room_left`를 적용하면 `RoomEntityIdRegistry`와 `WorldSnapshotService`에서는 퇴장한
Entity가 제거됐다. 그러나 `HostAuthorityWorldBridge`의 `_actors`와
`HostWorldRunner.Simulation`에서는 해당 actor를 등록 해제하지 않았다. 그 결과 호스트는
서버 Room 매핑에서 이미 삭제된 Entity를 3103 캐릭터 레코드에 계속 포함했다.

서버는 snapshot 안의 캐릭터 Entity가 현재 Room 참가자인지 검사하며, 하나라도 없으면
부분 수락하지 않고 snapshot 전체를 `state_rejected`로 거부한다. 실제 로그에서는 게스트
Player 2가 나간 뒤 23ms 만에 연속 거부가 시작됐다.

```text
[2026-09-08 07:07:23.057] [26732] [info] [room]
[event:room_left] "조민호" 님이 퇴장하셨습니다.
reason_code=2 remaining_players=1 player_id=2 room_id=1

[2026-09-08 07:07:23.080] [26732] [warning] [host_authority]
[event:host_snapshot_state_rejected] count=40 packet_id=3103
endpoint=172.30.1.1:52670 room_id=1 entity_id=1

[2026-09-08 07:07:24.083] [15756] [warning] [host_authority]
[event:host_snapshot_state_rejected] count=70 packet_id=3103
endpoint=172.30.1.1:52670 room_id=1 entity_id=1

[2026-09-08 07:07:26.276] [14260] [error] [host_authority]
[event:host_snapshot_stream_silent] room_id=1 silence_ms=3234
accepted_count=10345

[2026-09-08 07:07:31.307] [14260] [error] [host_authority]
[event:host_snapshot_stream_silent] room_id=1 silence_ms=8266
accepted_count=10345

[2026-09-08 07:07:33.322] [14260] [error] [host_authority]
[event:host_snapshot_stalled] room_id=1 host_player_id=1
world_epoch=3 authority_epoch=3 last_host_tick=20770 timeout_ms=10000
```

`count=40 → 70 → 100`은 약 30Hz로 거부 로그의 누적 진단값이 증가한 것이며 제한값이
아니다. `accepted_count=10345`도 정상 수락 누계일 뿐 1000 또는 10000개 상한이 아니다.
직접 원인은 퇴장 actor가 남은 상태 검증 실패이고, `timeout_ms=10000`은 그 결과 정상
snapshot이 10초간 없어서 세션을 종료한 후속 조건이다.

명단에서 제거된 Entity는 같은 `Changed` 처리에서 먼저
`HostWorldRunner.UnregisterActor(entityIdentifier)`를 호출하고, `_actors` 및 원격
GameObject에서도 제거한다. 따라서 다음 host tick의 3103부터 퇴장 Entity가 포함되지 않는다.

## 4. 적용한 수정

| 영역 | 수정 내용 | 파일 |
|---|---|---|
| 로컬 표시 | 매 렌더 프레임 입력을 단일 writer로 즉시 적용하고 tick/reconcile writer 제거 | `HostAuthorityLocalCharacter.cs`, `HostAuthorityWorldBridge.cs` |
| 로컬 컬링 | 1인칭 Renderer가 숨겨져도 Animator를 `AlwaysAnimate`로 유지 | `InGameEntryPoint.cs`, `DevWaitingRoomStage.cs` |
| Animator 공통화 | `HostCharacterState`를 직접 받는 공통 적용 경로 추가 | `RemoteAnimatorDriver.cs` |
| 몸 방향 | `CharacterMotor.CalculateFacingYaw`를 권위·예측 모터가 같이 사용 | `CharacterMotor.cs`, `PredictiveCharacterMotor.cs` |
| 로컬 재조정 | 예측 Move 순서를 권위 모터와 맞추고 실제 VisualRoot 위치에서 보정을 이어 그림 | `PredictiveCharacterMotor.cs`, `HostAuthorityLocalCharacter.cs` |
| 입력 edge | Jump/Fire를 새 tick 명령에 기록될 때까지 latch | `PlayerInputStream.cs` |
| 스냅샷 | `HostSnapshotBuffer.Capacity`를 3에서 8로 확장 | `HostAuthorityModels.cs` |
| 접지 외삽 | `IsGrounded`이면 외삽 속도의 Y를 0으로 제한 | `HostAuthorityRemoteCharacter.cs` |
| 충돌체 수명 | 표시 spawner 비활성화 시 `DespawnAll()` 실행 | `HostAuthorityCharacterSpawner.cs` |
| epoch 수명 | Runner·로컬 actor를 파괴 후 재생성하지 않고 비활성화·재설정 | `HostAuthorityWorldBridge.cs`, `HostAuthoritativeCharacter.cs` |
| 준비 상태 | 명단보다 먼저 온 준비 알림을 보류했다가 참가 알림에 병합 | `RoomService.cs` |
| 조립 | 로컬 Animator를 로컬 권위 컴포넌트에 전달 | `InGameEntryPoint.cs`, `DevWaitingRoomStage.cs` |
| 호스트 시계 | 서버의 9111→9112·9113→9114 relay와 호스트 완료 tick 응답 연결 | `UdpService.cpp`, `HostAuthorityWorldBridge.cs`, `HostWorldRunner.cs` |
| 입력 포화 방지 | 게스트 목표 tick을 최근 확정 ACK보다 최대 12틱까지만 선행 | `PlayerInputStream.cs` |
| 퇴장 actor 수명 | TCP 명단 제거와 같은 프레임에 Runner 등록·actor 표·원격 오브젝트를 함께 제거 | `HostAuthorityWorldBridge.cs` |

### 4.1 입력 edge 보존 규칙

`PlayerInputStream.Publish()`는 현재 프레임의 Jump/Fire를 pending 상태에 OR로 누적한다.
같은 tick 명령이 이미 있으면 pending을 유지하고, 실제로 더 새로운 tick 명령을 만든 뒤에만
비운다. 이 규칙으로 다음 두 조건을 동시에 지킨다.

- 한 프레임짜리 입력을 잃지 않는다.
- 이미 기록한 tick 명령을 바꾸거나 같은 edge를 여러 tick에 재사용하지 않는다.

### 4.2 보간 버퍼를 8로 정한 이유

80ms/30Hz의 이론상 최소치만 보면 4개로도 보간할 수 있다. 실제 네트워크에서는 도착 지터와
한두 datagram 유실이 있으므로 8개를 보존해 렌더 시각이 버퍼 범위 밖으로 밀려나는 빈도를
낮췄다. 렌더 지연값이나 snapshot Hz를 바꾸면 이 수치를 다시 계산해야 한다.

### 4.3 외삽에서 Y만 제한한 이유

접지 중 음수 Y는 실제 낙하가 아니지만 XZ 속도는 다음 표본 사이의 이동을 메우는 데 필요하다.
따라서 접지 상태에서는 Y만 0으로 만들고 수평 속도는 유지한다. 공중 상태의 점프·낙하 Y
속도는 그대로 외삽한다.

## 5. 자동 검증

호스트 권위·방 상태·상호작용·이동 프로토콜 테스트 runner에서 **137개 테스트가 모두 통과**했다.
이번 문제를 직접 고정하는 회귀 테스트는 다음과 같다.

- `HostAuthorityServiceTests.같은_tick에_늦게_들어온_점프_edge는_다음_tick에_보존된다`
- `CharacterSnapshotBufferTests.호스트_버퍼는_30Hz에서_80ms_과거를_보간할_상태를_보존한다`
- `CharacterSnapshotBufferTests.접지_상태의_음수_Y속도는_지형_아래로_외삽하지_않는다`
- `CharacterSnapshotBufferTests.오른쪽_이동은_몸을_오른쪽으로_돌리고_전진_애니메이션이_된다`
- `RoomServiceTests.ReadyNotification_UpdatesPlayerAndRaisesChanged`
- `RoomServiceTests.ReadyNotificationBeforeJoin_IsAppliedWhenPlayerJoins`
- `HostAuthorityProtocolTests.시계_왕복_패킷은_표준안_크기와_같다`
- `HostAuthorityServiceTests.게스트_입력_tick은_최근_확정보다_12틱_이상_앞서지_않는다`
- `HostAuthorityServiceTests.다른_actor거나_역전된_호스트_시계_응답은_버린다`
- `CharacterSnapshotBufferTests.수평_Move가_접지를_지워도_수직속도가_3000틱_동안_누적되지_않는다`
- `CharacterSnapshotBufferTests.공중_낙하속도는_종단속도를_넘지_않는다`
- `HostAuthorityServiceTests.시뮬레이션_종료_뒤에는_시계_probe를_보내지_않는다`
- `UdpTransportRecoveryTests.서버가_재시작되어도_기존_UDP_소켓으로_송수신을_재개한다`
- `HostWorldSimulationTests.UnregisterActor_RemovesDepartedEntityFromFollowingSnapshot`

검증 파일:

- `Assets/Game/Tests/Editor/HostAuthorityServiceTests.cs`
- `Assets/Game/Tests/Editor/CharacterSnapshotBufferTests.cs`
- `Assets/Game/Tests/Editor/RoomServiceTests.cs`
- `Assets/Game/Tests/Editor/HostWorldSimulationTests.cs`

Unity 런타임/에디터 C# 컴파일 오류는 0이었다. 서버 `DummyClient2` Release 빌드 후 실행 중인
서버에 두 TCP 클라이언트로 새 방을 만들고, 게스트의 `1010` 요청에 요청자 `1011` 응답과
방장 `1012` 알림이 모두 도착하는 것도 확인했다. 따라서 준비 상태의 서버 송신 경로는 정상이고,
클라이언트의 명단 반영 경계를 회귀 대상으로 둔다.

UDP 시계 변경은 C++ Debug 전체 빌드와 packet 구조체 크기 `static_assert`, WireCheck 145개
단언까지 확인했다. 실행 중인 서버는 이전 Release 바이너리이고 실제 이용자를 끊지 않기 위해
재시작하지 않았으므로, 새 바이너리에서 9111~9114 실제 왕복과 장시간 점프 연타는 아직
2클라이언트 Play Mode로 확인해야 한다.

다만 Unity batch 실행은 Package Manager IPC 연결 실패가 있었고, 실제 호스트·게스트 두 Unity
빌드의 Play Mode 체감 검증은 아직 완료하지 않았다. 자동 테스트·프로토콜 E2E 통과와 Unity
실기 검증 완료를 같은 의미로 기록하면 안 된다.

## 6. 수동 재현 및 완료 판정

### 준비

1. 같은 방에 호스트와 게스트 두 클라이언트를 연결한다.
2. 인게임을 시작해 호스트 권위 시뮬레이션이 활성화됐는지 확인한다.
3. 게스트 화면에서 로컬 캐릭터와 호스트 캐릭터를 각각 관찰할 수 있게 한다.
4. 게스트가 준비를 누른 직후 호스트의 행과 접힌 요약에 `준비 완료`가 반영되는지 확인한다.
5. 이 과정에서 `HostAuthorityWorldBridge.OnSimulationStarted()` 예외가 없는지 확인한다.

### 게스트 로컬 이동

1. 게스트에서 W/A/S/D를 각각 2초 이상 입력한다.
2. 로컬 `transform.position`이 매 tick 진행하는지 확인한다.
3. `FaceCameraDirection == false`이면 모델이 이동 방향으로 회전하는지 확인한다.
4. 걷기와 달리기 Animator가 Idle에 고정되지 않는지 확인한다.

완료 기준: 위치, VisualRoot 방향, Animator가 같은 이동 의도를 표시하고 확정 스냅샷을
받을 때 눈에 띄는 방향 점프가 없다.

### 호스트 점프

1. 평지와 경사 Terrain에서 호스트가 짧은 Space 입력을 20회 이상 반복한다.
2. 게스트 화면에서 점프 시작 누락, 같은 점프의 반복 재생, 수직 텔레포트를 확인한다.
3. 착지 뒤 모델의 발과 캡슐이 Terrain 아래에 남는지 확인한다.
4. 착지 후 바로 이동해 위치 갱신이 계속되는지 확인한다.

완료 기준: 모든 edge가 한 번씩 소비되고, 점프 궤적이 연속적이며, 착지 후 지형 끼임이나
위치 정지가 없다.

### 장시간 UDP 동기화

1. 호스트와 게스트를 같은 방에 둔 채 5분 이상 계속 이동한다.
2. 양쪽에서 Space를 빠르게 50회 이상 누르되 이동 입력도 함께 유지한다.
3. 게스트의 `ClockRepliesApplied`가 1초 간격으로 증가하는지 확인한다.
4. `LastRecordedTick - LastResolvedInputTick`이 12를 넘지 않는지 확인한다.
5. 입력을 멈췄다 다시 시작했을 때 즉시 움직이고 3104가 계속 갱신되는지 확인한다.

완료 기준: 9114 일부를 의도적으로 유실해도 입력 history가 64개에서 계속 넘치지 않고,
호스트 입력 버퍼가 capacity reject 상태에 고정되지 않으며 동기화가 자동으로 이어진다.

### 게스트 퇴장 뒤 호스트 snapshot 유지

1. 두 클라이언트를 같은 방에 두고 3103이 정상 수락되는지 확인한다.
2. 게스트가 방을 나간 뒤 호스트를 15초 이상 계속 이동시킨다.
3. 서버 로그에서 퇴장 직후 `host_snapshot_state_rejected`가 30Hz로 증가하지 않는지 확인한다.
4. `host_snapshot_stream_silent`와 `host_snapshot_stalled`가 발생하지 않는지 확인한다.

완료 기준: 퇴장 다음 host snapshot부터 나간 Entity가 빠지고, 남은 호스트의 위치
동기화와 권위 세션이 중단 없이 계속된다.

## 7. 증상이 남을 때의 진단 순서

### 7.1 Transform 자체가 움직이지 않을 때

다음 값을 순서대로 확인한다.

1. `IHostAuthoritySession.IsSimulating == true`
2. `SelfEntityIdentifier != 0`
3. UDP 연결 상태가 `Connected`
4. `PlayerInputStream.LastRecordedTick`이 증가
5. `TryGetCommand(LastRecordedTick)`의 `MoveX/MoveZ`가 0이 아님
6. `HostAuthorityLocalCharacter.PredictedState.Position`이 증가
7. `CharacterController.enabled == true`

1~5에서 멈추면 입력·세션 문제이고, 6에서 멈추면 예측 모터/충돌 문제다. 예측 위치는
변하는데 화면만 멈추면 VisualRoot 또는 Animator 조립 문제다.

### 7.2 확정 스냅샷마다 튈 때

- `ReconcileCount`가 정상적으로 늘어나는지 확인한다.
- `LastCorrectionDistance`가 매 스냅샷마다 큰 값이면 호스트와 예측 모터의 설정,
  `FaceCameraDirection`, tick delta가 같은지 확인한다.
- `HostSnapshotBuffer.Count`가 계속 1~2에 머물면 3104 도착 주기와 패킷 유실을 확인한다.
- `SnapshotsDroppedWrongEpoch`, `RecordsDroppedStale`, `LastSnapshotReceivedAt` 진단값을 확인한다.

### 7.3 Terrain 아래로 내려갈 때

- 확정 상태의 `IsGrounded` flag가 실제 접지 상태와 일치하는지 확인한다.
- 접지 상태인데 Y 외삽이 적용되는 별도 렌더 경로가 없는지 검색한다.
- 같은 Entity ID를 가진 활성 `CharacterController`가 둘 이상인지 확인한다.
- 호스트 전환 직후 `HostAuthorityCharacterSpawner.Spawned`가 비워지는지 확인한다.

### 7.4 플레이 도중 입력·동기화가 함께 멈출 때

- 게스트 `ClockProbesSent`만 증가하고 `ClockRepliesApplied`가 0이면 서버와 호스트의
  9111~9114 구현 버전이 같은지 먼저 확인한다.
- `InputTicksClamped`가 계속 증가하면 호스트 시계 응답 또는 3104 ACK가 지연되는 상태다.
- `LastSnapshotReceivedAt`이 갱신되는데 `LastResolvedInputTick`만 멈추면 호스트 입력 relay와
  buffer 상태를 확인한다.
- `LastSnapshotReceivedAt` 자체가 멈추면 3103→3104 경로, 권위 epoch 종료, 호스트의
  `HostWorldRunner.OwnsPhysics`를 확인한다.
- 실행 중인 서버 바이너리를 교체하지 않았다면 소스만 고쳐도 9111은 계속 버려진다.

### 7.5 서버 재시작 뒤 양쪽 원격 캐릭터가 멈출 때

- Windows의 연결형 UDP는 서버 포트가 닫힌 동안 `WSAECONNRESET(10054)`을 받을 수 있다.
  이 오류로 receive loop가 끝나면 TCP나 서버만 재시작해도 기존 클라이언트의 UDP는 복구되지
  않는다.
- 수정된 `UdpTransport`는 `SIO_UDP_CONNRESET`을 끄고, 10054와 `ConnectionRefused`는
  datagram 하나의 유실로 처리해 같은 소켓에서 수신을 계속한다.
- 수정 전 클라이언트에서 이미 멈춘 상태라면 새 클라이언트 빌드로 다시 실행해야 한다.
- 서버의 `Utils/logs/host-authority.log`에서 `host_input_stream_silent`와
  `host_snapshot_stream_silent`를 함께 확인한다. 상세한 이벤트별 해석은
  [서버 호스트 권위 UDP 동기화 진단](../../../../Server/docs/troubleshooting/HOST_AUTHORITY_UDP_SYNC.md)에
  정리돼 있다.

### 7.6 참가자 퇴장 직후 `host_snapshot_state_rejected`가 연속될 때

- 같은 시각의 `room-events.log`에서 `room_left`의 `player_id`와 Room의 남은 참가자를 확인한다.
- 퇴장 1초 안에 `state_rejected`가 약 30씩 증가하면 호스트의 다음 3103에도 나간 Entity가
  남았는지 확인한다.
- `accepted_count`는 상한이 아니므로 값이 1000이나 10000을 넘었다는 이유로 판단하지 않는다.
- 호스트에서 `HostWorldRunner.Simulation.ActorCount`와 현재 TCP Entity 명단의 개수가 같은지
  확인한다. 다르면 actor 등록 해제 수명주기 문제다.

## 8. 재발 방지 규칙

1. 렌더 프레임 edge를 tick 명령으로 옮길 때는 실제 소비 시점까지 latch한다.
2. 기록된 `PlayerInputCommand`는 불변으로 유지한다.
3. 권위 모터와 예측 모터는 위치뿐 아니라 yaw, 중력, 접지, 점프 쿨다운 계산도 공유한다.
4. 접지 유지용 음수 Y와 실제 낙하 속도를 렌더 외삽에서 구분한다.
5. 보간 버퍼 용량은 `지연 시간 × snapshot Hz`의 최소치에 유실 여유를 더해 정한다.
6. 표시 actor에서 권위 actor로 전환할 때 Transform만 숨기지 말고 충돌 컴포넌트까지
   수명 단위로 제거한다.
7. 자동 테스트 결과와 실제 두 빌드 Play Mode 결과를 문서에서 분리해 기록한다.
8. Unity 컴포넌트를 `Destroy`한 같은 프레임에 `[DisallowMultipleComponent]` 타입을 다시
   추가하지 말고 수명 소유자가 재사용한다.
9. 증분 알림이 기준 명단보다 먼저 올 수 있는 상태는 버리지 말고 명단 합류 시 병합한다.
10. 호스트 tick 추정은 시작 시각 하나에 맡기지 말고 9111~9114로 주기적으로 재보정한다.
11. 게스트 입력 선행 폭은 최근 확정 ACK 기준으로 제한해 미래 입력이 권위 버퍼를 포화시키지
    않게 한다.
12. 서버가 잠시 내려간 동안의 UDP ICMP 오류는 transport 수명 종료가 아니라 datagram 유실로
    처리하고, 입력·snapshot 무응답은 서버의 rate-limit 진단 로그로 관찰한다.
13. TCP Room 명단에서 Entity를 제거할 때 snapshot 등록만 지우지 말고 호스트 Runner actor와
    원격 GameObject도 같은 프레임에 함께 제거한다.
