# 네트워크 메시지와 게임 이벤트 연동 설계

## 1. 목적

이 문서는 네트워크 wire 메시지를 게임 로직에 직접 노출하지 않고, 큰 기능 범위별 API로 감싸는 기준을 정의한다.

게임 로직은 다음 두 방식으로 네트워크 기능을 사용한다.

- 서버에 행동을 요청할 때는 의미 있는 비동기 메서드를 호출한다.
- 서버가 확정한 상태 변화는 현재 상태 또는 게임 이벤트로 받는다.

이 설계의 목적은 패킷 수를 숨기거나 모든 메시지를 이벤트로 바꾸는 것이 아니다. `PacketId`, `INetworkMessage`, `PacketResultCode`, sequence, timeout, transport와 같은 프로토콜 세부사항을 기능 경계 안에 두고, 게임 로직에는 안정적인 게임 용어를 제공하는 것이다.

이 문서는 목표 구조를 정의한다. 현재 구현에는 `MessageDispatcher`와 요청/응답 파이프라인이 있지만, 네트워크 DTO를 게임 이벤트로 변환하는 기능 서비스와 `AppEventBus`/`WorldEventBus` 연동은 아직 완성되지 않았다.

## 2. 현재 기반 구조

현재 클라이언트의 TCP/UDP 공통 수신 파이프라인은 다음과 같다.

```text
Transport
  -> PacketDecoder
  -> MainThreadMessageQueue
  -> NetworkMessagePipeline.Pump()
  -> BinaryMessageSerializer.Deserialize()
  -> NetworkRequestManager 또는 MessageDispatcher
```

- `INetworkClient.RequestAsync<TRequest, TResponse>`는 TCP 요청과 응답을 sequence로 연결한다.
- 대기 중인 요청과 일치하는 응답은 `NetworkRequestManager`가 소비하고 호출자의 `Task`만 완료한다.
- 서버 Broad 메시지와 대기 중인 요청이 없는 메시지는 `MessageDispatcher`가 타입별 구독자에게 발행한다.
- `MessageDispatcher`의 handler는 `Pump()`를 통해 Unity 메인 스레드에서 실행된다.
- `IMessagePublisher.Publish`는 네트워크 내부 계약이며 게임/UI 코드에서 직접 호출하지 않는다.
- UDP 공개 API에는 요청/응답이 없다. 유실을 허용할 수 있는 snapshot이나 연속 입력만 UDP 후보로 삼는다.

관련 문서:

- `Client/Docs/TCPNetworks/TCPNetworkStructure.md`
- `Client/Docs/TCPNetworks/HowToUseNetworkClasses.md`
- `Client/Docs/UDPNetworks/UDPNetworkStructure.md`
- 저장소 루트 `PACKET_SPEC.md`

## 3. 핵심 설계 원칙

### 3.1 게임 로직은 wire DTO에 의존하지 않는다

일반 게임 로직과 UI에는 `RoomJoinNotification`, `GameReadyResponse` 같은 DTO를 노출하지 않는다. 기능 서비스 구현만 `INetworkClient`와 `IMessageDispatcher`를 사용한다.

예외는 패킷 디버거, 네트워크 진단 화면, 프로토콜 테스트처럼 wire 자체를 관찰해야 하는 도구다.

### 3.2 기능 경계로 나눈다

패킷 하나마다 서비스 하나를 만들지 않는다. `PlayerMovement`, `Lobby`, `Room`, `Drawing`, `Match`처럼 상태와 수명, 소비자가 함께 움직이는 큰 기능 범위로 묶는다.

기능 서비스는 필요에 따라 다음 세 영역을 제공한다.

```text
Feature System
|- 현재 상태 또는 Snapshot
|- 서버 행동 요청 메서드
`- 서버가 확정한 상태 변화/사건 이벤트
```

명령과 이벤트의 소비자가 같다면 하나의 인터페이스에 함께 둬도 된다. 실제 소비자가 달라질 때만 `IRoomCommands`, `IRoomEvents`처럼 인터페이스를 분리한다.

### 3.3 메서드는 의도, 이벤트는 사실을 표현한다

- 메서드: `SetReadyAsync(true)`, `JoinAsync(roomId)`처럼 내가 서버에 보내는 의도
- 반환값: 해당 요청이 승인 또는 거절되었는지 나타내는 결과
- 이벤트: `ReadyChanged`, `PlayerJoined`, `GameStarted`처럼 서버에서 확정되어 관찰된 사실

`SendGameReadyRequestAsync(GameReadyRequest)`나 `GameReadyNotificationReceived`처럼 wire 이름과 타입을 그대로 옮기는 래퍼는 만들지 않는다. 새로운 의미, 검증, 상태 관리 또는 결합도 감소를 제공하지 못하면 래핑하지 않는다.

### 3.4 API 개수보다 의미를 우선한다

게임에 실제 명령이 많다면 public 메서드가 많은 것은 자연스럽다. 이를 `ExecuteAsync(object command)` 하나로 합치면 타입 안정성, 검색 가능성, 권한과 결과 모델이 약해진다.

반면 수신 알림은 소비 방식에 따라 상태 중심으로 압축할 수 있다.

```csharp
public interface IRoomSystem
{
    RoomSnapshot Current { get; }

    event Action<RoomSnapshot> StateChanged;
    event Action<GameStartInfo> GameStarted;
    event Action<RoomExitReason> Exited;

    Task<JoinRoomResult> JoinAsync(
        RoomId roomId,
        RoomPassword password,
        CancellationToken cancellationToken);

    Task<CommandResult> SetReadyAsync(
        bool isReady,
        CancellationToken cancellationToken);
}
```

입장, 퇴장, 준비, 스킨, 방장 변경을 각각 관찰해야 하는 시스템이 없다면 모두 `StateChanged`로 상태 재렌더링하게 할 수 있다. 씬 전환이나 세션 종료처럼 별도의 반응이 필요한 사건은 독립 이벤트로 유지한다.

## 4. 전체 흐름

### 4.1 요청과 응답

```text
Game Logic / Presenter
  -> FeatureSystem.ActionAsync(domain arguments)
  -> Request DTO 생성
  -> INetworkClient.RequestAsync<Request, Response>
  -> Response DTO 검증 및 domain Result 변환
  -> 호출자의 Task 완료
```

응답은 원칙적으로 이벤트로 다시 발행하지 않는다. 요청한 호출자가 로딩, 오류 표시, 취소와 다음 흐름을 직접 처리할 수 있도록 `Task<Result>`로 반환한다.

### 4.2 서버 Push와 게임 이벤트

```text
Server Broad Notification
  -> MessageDispatcher
  -> FeatureSystem handler
  -> DTO 검증 및 domain type 변환
  -> authoritative state 갱신
  -> StateChanged 또는 중요한 GameEvent 발행
  -> Game Logic / Presenter
```

기능 서비스가 이벤트를 발행하기 전 반드시 메시지의 대상, 현재 세션, 상태 전이 가능 여부와 ID 유효성을 검사한다.

### 4.3 연결 상태와 프로토콜 메시지

연결 상태는 `INetworkClient.StateChanged`와 `Faulted`의 별도 채널을 유지한다. 연결 종료를 모든 기능의 wire 이벤트로 복제하지 말고, 상위 세션 관리자가 기능별 종료 의미로 변환한다.

예를 들어 연결 종료가 현재 방 세션 종료를 의미하면 `RoomSystem`은 자신의 상태를 비우고 `Exited(NetworkDisconnected)`를 한 번 발행할 수 있다.

## 5. Request -> Response 별도 처리 규칙

Request/Response와 서버 Push는 모두 수신 메시지지만 목적이 다르므로 별도로 설계한다.

| 구분 | 의미 | 상위 표현 |
|---|---|---|
| Response | 내가 보낸 특정 요청의 승인, 거절, 결과 데이터 | `Task<Result>` 반환 |
| Server Push | 서버에서 확정되어 참여자에게 알려진 사실 | 상태 갱신 및 GameEvent |
| Replicated/Snapshot state | 지속적으로 유지되는 최신 사실 | `Current`/Snapshot 갱신 |

Response가 담당할 수 있는 정보:

- 성공/실패와 거절 사유
- 생성된 Room ID 같은 요청 고유 결과
- timeout, 취소, 연결 종료
- 버튼 로딩 종료 및 재시도 판단

GameEvent가 담당할 수 있는 정보:

- 다른 플레이어 입장/퇴장
- 준비, 스킨, 방장 등 공유 상태 변경
- 게임 시작, 페이즈 종료처럼 여러 시스템이 반응해야 하는 사실

### 5.1 Response와 Push가 모두 오는 명령

예를 들어 준비 변경은 다음 두 결과를 가질 수 있다.

```text
SetReadyAsync
|- GameReadyResponse: 내 요청의 승인/거절
`- GameReadyNotification: 참가자 전체의 권위 있는 준비 상태 변경
```

성공 응답과 Push에서 같은 상태를 두 번 변경하지 않는다. 각 패킷 계약에 대해 다음 중 하나를 선택하고 기록한다.

#### 정책 A: Push가 요청자를 포함한다

- Response는 승인/거절만 반환한다.
- 로컬 상태는 요청자를 포함한 Push에서만 갱신한다.
- 응답 성공 직후에도 Push 전까지 `Current`가 이전 값일 수 있음을 UI가 허용해야 한다.

#### 정책 B: Push가 요청자를 제외한다

- 요청자는 성공 Response로 자신의 로컬 상태를 갱신한다.
- 다른 참가자는 Push로 상태를 갱신한다.
- 동일 변경이 중복 도착할 가능성에 대비해 상태 적용은 idempotent하게 만든다.

정책 A를 우선 권장하지만 서버가 요청자에게 Push 전달을 보장할 때만 사용한다.

### 5.2 구현 전에 확정할 서버 계약

각 Request/Response/Notification 묶음마다 다음 내용을 패킷 명세에 기록한다.

1. 성공한 요청자에게도 Notification을 보내는가?
2. Response와 Notification의 도착 순서를 보장하는가?
3. Response 성공 후 Notification이 누락될 수 있는가?
4. 실패한 요청에도 Notification이 발생할 수 있는가?
5. timeout 뒤 늦은 Response 또는 Notification을 어떻게 처리하는가?
6. 재시도한 요청은 서버에서 중복 실행될 수 있는가?
7. reconnect 후 전체 Snapshot을 어떻게 복원하는가?

순서를 보장하지 않는다면 이벤트 handler가 Response 완료 여부를 전제로 해서는 안 된다. 상태 revision이나 server tick이 제공되면 오래된 갱신을 거부하고, 없다면 동일 값 재적용이 안전하도록 만든다.

## 6. 기능 범위별 초안

아래 구분은 패킷이 추가되기 전의 목표 경계다. 실제 인터페이스는 기능 구현 시 소비자와 서버 계약을 확인해 최소 범위로 확정한다.

| 기능 | 행동 메서드 예 | 상태/이벤트 예 | 기본 전송 |
|---|---|---|---|
| Authentication | `LoginAsync` | 로그인 세션 상태 | TCP Request/Response |
| Lobby | `GetRoomsAsync`, `CreateRoomAsync` | 방 목록 또는 `RoomsChanged` | TCP Request/Response, Push |
| Room | `JoinAsync`, `LeaveAsync`, `SetReadyAsync`, `KickAsync`, `StartAsync`, `ChangeSkinAsync` | `RoomSnapshot`, `StateChanged`, `GameStarted`, `Exited` | TCP Request/Response, Push |
| PlayerMovement | 입력/이동 전송, 필요 시 teleport 요청 | 최신 transform/input snapshot, correction | Fusion 또는 UDP 중심 |
| Drawing | stroke 전송, 제출/확정 요청 | drawing state, phase 변경, 제출 확정 | 데이터 성격에 따라 Fusion/UDP/TCP |
| Match | 투표/행동 제출 | phase, 결과, 사망, 점수 변경 | 중요 명령은 TCP, 실시간 상태는 Fusion |

### 6.1 PlayerMovement

매 프레임 입력이나 위치를 `Task<MoveResult> MoveAsync(...)` 형태로 만들지 않는다. 최신 값이 이전 값을 대체하고 일부 유실을 허용할 수 있는 데이터는 Fusion 복제 또는 UDP stream으로 처리한다.

- 연속 입력/위치: send 또는 replication, snapshot/event
- teleport, 상호작용 승인 등 확정이 필요한 명령: Request/Response 또는 Authority RPC 결과
- correction: 서버 권위 상태를 적용하되 매 snapshot마다 전역 GameEvent를 발생시키지 않는다.

### 6.2 Drawing

stroke처럼 양이 많고 연속적인 데이터와 제출처럼 반드시 확정되어야 하는 명령을 분리한다.

- stroke/preview: batch, 순서, 크기 제한, 유실 허용 여부를 별도 정의
- 제출/완료: `SubmitAsync`의 명시적 결과 사용
- phase 또는 최종 작품 확정: 상태와 중요한 이벤트로 제공

### 6.3 Lobby와 Room

현재 `PACKET_SPEC.md`의 로그인/방 패킷은 가장 먼저 이 구조를 적용할 수 있다.

- `RoomListResponse`, `RoomCreateResponse`, `RoomJoinResponse` 등은 메서드 결과로 변환한다.
- `RoomJoinNotification`, `GameReadyNotification`, `HostChangedNotification` 등은 `RoomSnapshot`을 갱신한다.
- `GameStartNotification`은 상태 갱신과 별도로 씬 전환에 필요한 `GameStarted`를 발행할 수 있다.
- `RoomLeaveNotification`, `RoomDeletedNotification`, `PlayerKickNotification`은 대상이 로컬 플레이어인지 검사한 뒤 `Exited` 또는 참가자 상태 변경으로 변환한다.

## 7. 이벤트 제공 방식

### 7.1 기본은 Feature Service의 typed C# 이벤트

발행자와 소비자가 같은 기능 수명에 있으면 전역 EventBus보다 서비스의 typed 이벤트를 우선한다.

```csharp
roomSystem.StateChanged += RenderRoom;
roomSystem.GameStarted += BeginGameTransition;
```

이 방식은 이벤트의 소유자, 현재 상태, 구독 수명을 명확하게 유지한다.

### 7.2 AppEventBus와 WorldEventBus 사용 기준

- `AppEventBus`: 로그인 만료, 앱 전체 연결 종료처럼 여러 Scene과 앱 기능에 영향을 주는 사건
- `WorldEventBus`: 현재 월드 안에서 서로 직접 참조하지 않는 여러 시스템이 소비하는 사건
- Feature Service event: 해당 기능의 상태와 직접 관련된 기본 경로

같은 사건을 Feature event와 EventBus 양쪽에 무조건 중복 발행하지 않는다. 경계를 넘어 전달해야 하는 경우 Composition/Coordinator 계층이 한 방향으로 bridge하고 소유권과 해제 시점을 명시한다.

## 8. 상태와 이벤트의 관계

이벤트만으로 지속 상태를 보관하지 않는다. 늦게 구독한 소비자도 현재 값을 읽을 수 있어야 한다.

```csharp
public interface IRoomSystem
{
    RoomSnapshot Current { get; }
    event Action<RoomSnapshot> StateChanged;
}
```

권장 규칙:

- 외부에는 변경 불가능한 Snapshot을 제공한다.
- wire DTO 객체를 Snapshot 내부에 그대로 보관하지 않는다.
- handler는 내부 상태를 먼저 갱신한 뒤 이벤트를 발행한다.
- 중복 Notification을 적용해도 결과가 같도록 한다.
- 필요하면 revision/server tick으로 오래된 상태를 거부한다.
- 이벤트 handler 하나의 예외가 네트워크 Pump 전체를 중단시키지 않게 한다.

개별 변경 원인이 필요한 기능에는 discriminated change 모델을 추가할 수 있다.

```csharp
public abstract record RoomChange;
public sealed record PlayerJoined(RoomPlayer Player) : RoomChange;
public sealed record PlayerLeft(PlayerId PlayerId) : RoomChange;
public sealed record ReadyChanged(PlayerId PlayerId, bool IsReady) : RoomChange;
```

단순 UI 재렌더링만 필요하면 `StateChanged` 하나로 충분하며, 세부 이벤트를 미리 만들지 않는다.

## 9. 오류 모델

기능 API는 `PacketResultCode`와 네트워크 예외를 그대로 퍼뜨리지 않는 것을 기본으로 한다.

- 서버의 예상 가능한 거절: 기능별 `Result`/error enum으로 변환
- timeout, 취소, 연결 종료: 공통 application error 정책에 따라 Result 또는 예외로 통일
- 역직렬화 실패와 프로토콜 위반: 네트워크 계층에서 연결 및 진단 정책 수행
- handler의 도메인 검증 실패: 상태를 변경하지 않고 진단 로그 기록, 심각도에 따라 resync 요청

모든 실패를 이벤트로 발행하지 않는다. 특정 요청의 실패는 해당 `Task` 호출자가 처리한다. 연결 종료나 세션 강제 종료처럼 여러 소비자의 상태를 바꾸는 실패만 상위 사건으로 변환한다.

## 10. 수명과 스레딩

- 기능 서비스는 자신이 등록한 `MessageDispatcher` 구독을 `Dispose`해야 한다.
- 여러 구독은 `CompositeSubscription`으로 묶을 수 있다.
- 앱 수명 서비스와 Scene/World 수명 서비스를 구분한다.
- 네트워크 클라이언트는 Scene 전환 때 임의로 폐기하지 않는다.
- `MessageDispatcher` handler와 그로부터 즉시 발생하는 기능 이벤트는 메인 스레드에서 실행한다.
- handler에서 blocking I/O나 무거운 계산을 하지 않는다.
- 비동기 메서드 완료 continuation이 항상 메인 스레드라고 가정하지 않는다. Unity 객체 변경은 프로젝트의 main-thread 전환 정책을 따른다.
- `Pump()`는 TCP와 사용 중인 UDP 클라이언트 각각에 대해 Unity 메인 스레드에서 프레임당 한 번 호출한다.

## 11. 의존성 방향

```text
UI / Game Logic
  -> Feature Contract
  -> Feature Implementation
       -> INetworkClient / IUdpNetworkClient
       -> IMessageDispatcher
       -> wire DTO
  -> Infrastructure Network
```

금지하는 의존성:

```text
일반 UI -> Socket / Transport / PacketEncoder
일반 UI -> INetworkMessage DTO
게임 로직 -> PacketId / PacketResultCode / sequence
게임 로직 -> MessageDispatcher.Publish
Network Infrastructure -> Feature 또는 UI 타입
```

도메인 ID와 결과 타입은 wire 타입과 분리한다. 예를 들어 `ulong`을 그대로 퍼뜨리기보다 경계에서 `PlayerId`, `RoomId`로 변환한다.

## 12. 테스트 기준

각 기능 서비스에 다음 테스트를 둔다.

1. 메서드가 올바른 Request DTO를 만들고 Response를 domain Result로 변환한다.
2. 성공, 서버 거절, timeout, 취소, 연결 종료를 구분한다.
3. Notification이 상태를 먼저 갱신한 후 이벤트를 발행한다.
4. 잘못된 대상, 현재 세션과 다른 ID, 허용되지 않은 상태 전이를 거부한다.
5. 중복 또는 순서가 뒤바뀐 Notification에 대한 정책을 검증한다.
6. 성공 Response와 자기 자신에 대한 Push가 함께 와도 상태/이벤트가 중복되지 않는다.
7. Dispose 후에는 네트워크 메시지에 반응하지 않는다.
8. reconnect/resync를 지원한다면 Snapshot으로 상태를 복원한다.

네트워크 codec과 wire golden test는 기존 네트워크 테스트에 남기고, 기능 서비스 테스트에서는 fake `INetworkClient` 또는 통제 가능한 test client로 행동 의미를 검증한다.

## 13. 단계적 적용 순서

1. 현재 패킷이 완성된 Authentication, Lobby, Room부터 기능 계약과 구현을 만든다.
2. wire DTO를 직접 구독하는 프로덕션 사용처를 기능 서비스 뒤로 이동한다.
3. 각 Request/Response/Notification 묶음의 Push 대상과 상태 권위 정책을 서버 팀과 확정한다.
4. `RoomSnapshot`과 domain ID/result 타입을 정의한다.
5. `AppEventBus`/`WorldEventBus`는 실제로 경계를 넘는 소비자가 생긴 사건에만 구현한다.
6. PlayerMovement와 Drawing은 데이터 빈도, 신뢰성, Authority를 먼저 확정한 뒤 TCP/UDP/Fusion 경계를 선택한다.

## 14. 구현 검토 체크리스트

새 네트워크 기능을 추가할 때 다음을 확인한다.

- [ ] 이것은 요청 결과인가, 서버에서 발생한 사실인가, 지속 상태인가?
- [ ] 반드시 처리 성공을 알아야 한다면 `RequestAsync` 또는 Authority 응답을 사용하는가?
- [ ] 연속 최신값 데이터에 불필요한 Request/Response를 만들지 않았는가?
- [ ] public API가 wire DTO 이름만 바꾼 얇은 복제는 아닌가?
- [ ] 게임 로직에 `INetworkMessage`, `PacketResultCode`, sequence가 노출되지 않는가?
- [ ] Response와 Push 중 어느 경로가 상태를 갱신하는지 한 곳으로 정했는가?
- [ ] 자기 자신에게도 Push가 오는지 서버 계약에 기록했는가?
- [ ] 중복, 역순, 늦은 도착을 안전하게 처리하는가?
- [ ] 지속 상태를 이벤트에만 의존하지 않고 Snapshot으로 제공하는가?
- [ ] Feature event와 EventBus에 같은 사건을 중복 발행하지 않는가?
- [ ] 구독 해제와 Scene/App/World 수명이 명확한가?
- [ ] transport 선택이 신뢰성 및 지연 요구사항과 일치하는가?

## 15. 최종 결정

클라이언트의 네트워크 송수신은 기능별 서비스로 감싼다. 행동은 명시적인 비동기 메서드로, 서버가 확정한 사실은 상태와 typed 게임 이벤트로 제공한다.

패킷별 1:1 API 복제는 하지 않는다. 명령 메서드는 실제 게임 의도를 보존하고, 세부 Push는 소비 방식에 따라 Snapshot 변경 이벤트로 묶는다. Request/Response는 호출자와 요청 결과의 상관관계를 유지하기 위해 `Task<Result>`로 별도 처리하며, 정상 응답을 전역 GameEvent로 중복 발행하지 않는다.

전역 EventBus는 기본 전달 수단이 아니다. Feature Service 이벤트를 우선하고, 앱 또는 월드 경계를 실제로 넘어야 하는 사건만 `AppEventBus`나 `WorldEventBus`로 bridge한다.
