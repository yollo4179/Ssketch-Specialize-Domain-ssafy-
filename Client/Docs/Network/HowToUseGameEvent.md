# Game Event 계층 사용 방법

## 1. 이 계층이 해결하는 것

게임/UI 코드는 `RoomJoinNotification`, `PacketId`, sequence, TCP 같은 wire 세부사항을 직접 사용하지 않는다.

```text
UI / Game Logic
  -> LobbyService / RoomService (도메인 계약)
  -> INetworkClient / IMessageDispatcher (네트워크 기반 계층)
  -> wire DTO
```

- 클라이언트가 서버에 의도를 보내고 결과를 기다리는 동작은 `Task<...Result>` 명령이다.
- 서버가 확정해 Push한 사실은 `RoomService.Current`와 typed C# event로 제공된다.
- 지속 상태는 `Current`에서 읽고, 순간 사건은 `GameStarted`, `Exited`에서 받는다.
- 정상 Response를 다시 게임 이벤트로 발행하지 않는다.

현재 앱 수명 서비스는 `GameInstance.Instance.Services.Lobby`와 `GameInstance.Instance.Services.Room`에서 얻는다.

## 2. 현재 존재하는 서버 -> 클라이언트 이벤트 사용

대기실 화면은 활성화될 때 구독하고 비활성화될 때 반드시 해제한다.

```csharp
private IRoomService _room;

private void OnEnable()
{
    _room = GameInstance.Instance.Services.Room;
    _room.Changed += OnRoomChanged;
    _room.GameStarted += OnGameStarted;
    _room.Exited += OnExited;

    // 늦게 구독해도 현재 상태는 Current에서 즉시 복원한다.
    if (_room.Current != null)
        Render(_room.Current);
}

private void OnDisable()
{
    if (_room == null) return;
    _room.Changed -= OnRoomChanged;
    _room.GameStarted -= OnGameStarted;
    _room.Exited -= OnExited;
}

private void OnRoomChanged(RoomSnapshot snapshot, RoomChange change)
{
    Render(snapshot); // 상태 갱신은 callback 전에 이미 끝나 있다.

    if (change is PlayerJoined joined)
        ShowToast($"플레이어 {joined.PlayerId} 입장");
}

private void OnGameStarted(GameStartInfo info)
{
    // Scene 전환은 여러 View가 아니라 상위 flow coordinator 한 곳에서 수행한다.
}

private void OnExited(RoomExitedInfo info)
{
    // 강퇴, 방 삭제, 연결 종료를 info.Reason으로 구분한다.
}
```

현재 변환되는 Push는 다음과 같다.

| 서버 Push | 공개 결과 |
|---|---|
| `RoomJoinNotification` | `Changed(snapshot, PlayerJoined)` |
| `RoomLeaveNotification` | 다른 참가자면 `PlayerLeft`, 자신이면 `Exited` |
| `GameReadyNotification` | `Changed(snapshot, ReadyChanged)` |
| `PlayerSkinChangeNotification` | `Changed(snapshot, SkinChanged)` |
| `HostChangedNotification` | `Changed(snapshot, HostChanged)` |
| `PlayerKickNotification` | 대상이 자신이면 `Exited`, 아니면 참가자 제거 및 방장 갱신 |
| `RoomDeletedNotification` | 현재 방과 ID가 같으면 `Exited` |
| `GameStartNotification` | `GameStarted(GameStartInfo)` |
| TCP 연결 종료/Fault | 방에 있었다면 `Exited(Disconnected)` |

일반 게임 코드에서 `Services.Network.Messages.Subscribe<TWireDto>()`를 직접 호출하지 않는다. 새 DTO를 도메인 의미로 바꾸는 기능 서비스 내부 또는 네트워크 진단 코드만 직접 구독한다.

## 3. 현재 존재하는 클라이언트 -> 서버 송신 사용

### 로비 명령

```csharp
ILobbyService lobby = GameInstance.Instance.Services.Lobby;

LobbyResult<IReadOnlyList<RoomSummary>> rooms =
    await lobby.GetRoomsAsync(TimeSpan.FromSeconds(3), destroyCancellationToken);

LobbyResult<ulong> created = await lobby.CreateRoomAsync(
    new CreateRoomCommand(6, gameModeId: 1, title: "우리 방",
        isPrivate: false),
    TimeSpan.FromSeconds(3), destroyCancellationToken);

if (!created.IsSuccess)
    ShowServerRejection(created.Error);
```

### 방 명령

```csharp
IRoomService room = GameInstance.Instance.Services.Room;

RoomCommandResult joined = await room.JoinAsync(
    roomId, password, TimeSpan.FromSeconds(3), destroyCancellationToken);

if (joined.IsSuccess)
{
    // Join Response의 전체 방 상태가 Current에 먼저 반영되고 Changed가 호출된다.
    Render(room.Current);
}

await room.SetReadyAsync(true, TimeSpan.FromSeconds(3), destroyCancellationToken);
await room.ChangeSkinAsync(skinId, TimeSpan.FromSeconds(3), destroyCancellationToken);
await room.KickAsync(targetPlayerId, TimeSpan.FromSeconds(3), destroyCancellationToken);
await room.StartAsync(TimeSpan.FromSeconds(3), destroyCancellationToken);
await room.LeaveAsync(TimeSpan.FromSeconds(3), destroyCancellationToken);
```

서버가 거절한 예상 가능한 결과는 `IsSuccess == false`와 `PacketResultCode`로 온다. timeout, 연결 종료, 취소, 프로토콜 오류는 기존 네트워크 계층의 예외로 올라오므로 호출 지점에서 로딩 종료와 사용자 안내를 처리한다.

방 명령은 서비스 안에서 한 번에 하나씩 실행된다. 준비 버튼 연타처럼 다음 의도가 생기면 이전 호출의 완료를 기다린 뒤 다음 호출이 전송된다. `CancellationToken` 취소는 클라이언트가 기다리지 않는다는 뜻이며 서버 실행 취소를 보장하지 않는다.

## 4. 새로운 게임 이벤트와 통신 추가 방법

### 4.1 먼저 성격을 분류한다

1. 특정 요청의 성공/거절인가? `Task<Result>`로 만든다.
2. 서버가 모든 참여자에게 확정한 사실인가? 상태 갱신 또는 typed event로 만든다.
3. 늦은 구독자도 알아야 하는 지속 상태인가? 불변 Snapshot의 필드로 둔다.
4. 게임 시작처럼 한 번만 반응할 순간 사건인가? 별도 event로 둔다.
5. 이동/드로잉 point처럼 고빈도 최신값인가? 이 계층의 전역 이벤트를 복제하지 말고 UDP/Fusion의 buffer/stream 계층을 만든다.

### 4.2 wire 계약을 추가한다

서버와 `PACKET_SPEC.md`를 먼저 맞춘 뒤 아래 항목을 함께 변경한다.

- `PacketId`에 ID와 방향(C2S/S2C/Broad) 추가
- `INetworkMessage` DTO 추가
- `IPayloadCodec<T>` 구현과 `MessageSerialization` registry 등록
- 허용 transport 지정
- codec golden test 추가

서버 계약에는 요청자도 Push를 받는지, Response/Push 순서, 중복/누락 가능성, 재시도 안전성, Snapshot 복구 방법을 기록한다.

### 4.3 기능 계약과 adapter를 추가한다

wire DTO를 public 기능 계약에 노출하지 않는다. 예를 들어 `ScoreChangedNotification`을 추가한다면 `MatchService`가 구독하여 검증·변환한 뒤 `MatchSnapshot`을 먼저 갱신하고 `Changed`를 호출한다.

```csharp
public interface IMatchService
{
    MatchSnapshot Current { get; }
    event Action<MatchSnapshot, MatchChange> Changed;
    Task<MatchCommandResult> SubmitAsync(
        Submission submission, TimeSpan timeout,
        CancellationToken cancellationToken = default);
}
```

구현 순서:

1. 생성자에서 `_network.Messages.Subscribe<ScoreChangedNotification>(...)`하고 토큰을 보관한다.
2. handler에서 ID, enum, 크기, 현재 session/room을 검증한다.
3. 중복 적용에도 같은 결과가 되도록 새 Snapshot을 만든다.
4. `Current`를 교체한 뒤 외부 callback을 호출한다.
5. `Dispose`에서 모든 네트워크 구독을 해제한다.
6. `AppCompositionRoot`에서 한 번 생성하고 `AppServices`에 노출하며 소유자가 한 번 폐기한다.
7. Response/Push 순서, 중복, 잘못된 대상, dispose 후 무반응 테스트를 작성한다.

같은 사건을 feature event와 `AppEventBus`/`WorldEventBus` 양쪽에 자동 발행하지 않는다. 다른 Scene이나 서로 참조하지 않는 여러 월드 시스템까지 전달해야 할 실제 소비자가 생길 때 coordinator가 한 방향으로 bridge한다.

## 5. 개발 시 반드시 고려할 점

- **서버 권위:** UI의 pending/optimistic 상태와 `RoomSnapshot`을 섞지 않는다. Snapshot은 서버가 확정한 값이다.
- **순서와 복구:** 현 패킷에는 room revision 및 전체 resync 요청이 없다. 역순·누락·재접속 복원은 완전하게 보장할 수 없으므로 서버 계약 추가 전에는 reconnect 시 재입장/전체 조회 정책이 필요하다.
- **멱등성:** 중복 Push, 이미 나간 참가자, 다른 방의 삭제 알림은 상태를 두 번 바꾸지 않아야 한다.
- **수명:** View는 `OnDisable`/`OnDestroy`에서 typed event를 해제한다. 기능 서비스는 자신의 wire 구독을 `Dispose`한다.
- **스레드:** Push handler와 그로부터 발생한 feature event는 `INetworkClient.Pump()`가 호출되는 Unity 메인 스레드에서 실행된다. async continuation에서는 Unity 메인 스레드를 무조건 가정하지 않는다.
- **구독자 예외:** 한 구독자의 예외는 다른 구독자를 막지 않도록 격리되어 로그로 남는다. callback 안에서 Scene 전환이나 해제가 일어날 수 있다고 가정한다.
- **보안/검증:** 클라이언트 검증은 UX용일 뿐이다. 권한과 치팅 방지는 서버가 다시 검증해야 한다. 비밀번호·인증 정보·전체 payload를 로그에 남기지 않는다.
- **고빈도 데이터:** 이동/드로잉 sample은 매 패킷마다 전체 Snapshot과 전역 event를 만들지 않는다. tick 검증, 오래된 값 drop, coalescing, jitter buffer와 처리 예산을 별도 설계한다.
- **관측성:** operation ID/sequence, room ID의 안전한 축약값, 처리 지연, drop/duplicate/gap 수를 feature 로그와 wire 로그에서 연결할 수 있게 한다.

## 6. 구현 위치

- 로비 계약/구현: `Assets/Game/Features/Lobby/Runtime/LobbyService.cs`
- 방 계약/모델: `Assets/Game/Features/Room/Runtime/RoomModels.cs`
- 방 구현: `Assets/Game/Features/Room/Runtime/RoomService.cs`
- 앱 조립: `Assets/Game/App/Runtime/Bootstrap/AppCompositionRoot.cs`, `AppServices.cs`
- wire DTO/codec: `Assets/Game/Infrastructure/Network/Payloads`, `Protocol`

`GameEventWithNetwork.md`는 설계 원칙, `Additionals.md`는 향후 서버 계약과 고빈도 경로의 보완점, 이 문서는 현재 코드 사용법을 기준으로 한다.
