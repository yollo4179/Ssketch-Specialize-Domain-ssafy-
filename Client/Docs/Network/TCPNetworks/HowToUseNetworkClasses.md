# TCP 네트워크 모듈 사용 명세

## 1. 문서 목적

이 문서는 `TCPNetworkStructure.md`의 설계를 구현한 뒤 클라이언트 개발자가 TCP 네트워크 클래스와 인터페이스를 올바르게 사용하는 방법을 설명한다.

대상 독자는 다음과 같다.

- 앱 시작과 서버 연결 흐름을 작성하는 개발자
- 네트워크 기반 기능 서비스를 작성하는 개발자
- 서버 Push를 받아 화면을 갱신하는 UI 개발자
- 새로운 패킷 DTO와 메시지 ID를 추가하는 개발자
- 네트워크 모듈 자체를 유지보수하는 개발자

> 네트워크 기반 계층과 12바이트 binary payload 예제가 구현되어 있다. 실제 서버와 연동할 때 메시지 ID와 payload 계약을 서버 명세에 맞춰 함께 갱신한다.

이 모듈은 Photon, Unity NGO, Unity Transport와 무관하다. C++ RAW TCP 서버와 `System.Net.Sockets` 기반으로 직접 통신한다.

---

## 2. 가장 중요한 사용 원칙

기능 및 UI 개발자는 아래 네 가지 규칙을 먼저 따른다.

1. **UI에서 소켓을 직접 사용하지 않는다.**
2. **UI에서 wire message를 직접 만들거나 보내지 않는다.**
3. **기능 서비스는 `INetworkClient`에만 의존한다.**
4. **서버 Push 구독은 소유자가 반드시 해제한다.**

권장 호출 경로:

```text
UI
  → Feature Service의 의미 있는 메서드 호출
  → INetworkClient.SendAsync / RequestAsync
  → TCP Server

TCP Server Push
  → MessageDispatcher
  → Feature Service가 검증하고 상태 갱신
  → Feature Service의 도메인 이벤트
  → UI 갱신
```

금지하는 호출 경로:

```text
UI → TcpClient / Socket / NetworkStream
UI → PacketEncoder
UI → MessageRegistry
UI → MessageDispatcher.Publish
```

---

## 3. 클래스별 역할과 사용자

| 타입 | 역할 | 주 사용자 | 직접 사용 금지 대상 |
|---|---|---|---|
| `INetworkClient` | 연결, 송신, 요청/응답의 공개 진입점 | App Flow, Feature Service | 일반 UI |
| `IMessageDispatcher` | 서버 Push typed 구독 | Feature Service | Transport, 일반 UI |
| `TcpNetworkClient` | 공개 계약의 실제 조정자 | Composition Root | Feature/UI 코드 |
| `INetworkTransport` | 바이트 연결과 송수신 계약 | `TcpNetworkClient` | Feature/UI 코드 |
| `TcpTransport` | RAW TCP 실제 구현 | Composition Root | Feature/UI 코드 |
| `PacketEncoder` | message envelope을 byte frame으로 변환 | `TcpNetworkClient` | Feature/UI 코드 |
| `PacketDecoder` | TCP stream에서 frame 복원 | `TcpNetworkClient` | Feature/UI 코드 |
| `IMessageSerializer` | DTO와 payload 간 직렬화 | 네트워크 내부 | Feature/UI 코드 |
| `MessageRegistry` | ID와 DTO 타입 매핑 | Composition Root, Serializer | 일반 UI |
| `IPayloadCodec<TPayload>` | 메시지별 binary encode/decode 계약 | Payload 작성자, `MessageRegistry` | Feature/UI 코드 |
| `ExamplePayloadCodec` | `ExamplePayload`의 12바이트 codec 구현 | `MessageRegistry`, codec 테스트 | Feature/UI 코드 |
| `MessageDispatcher` | typed handler 저장 및 main-thread 발행 | `TcpNetworkClient` | 외부의 `Publish` 호출 |
| `NetworkRequestManager` | `RequestId`와 응답 Task 매칭 | `TcpNetworkClient` | Feature/UI 코드 |
| `MainThreadMessageQueue` | receive 결과를 Unity thread로 전달 | `TcpNetworkClient` | Feature/UI 코드 |
| `NetworkEndpoint` | host, port, timeout 설정 | App Config, App Flow | UI 하드코딩 |
| `INetworkMessage` | 모든 wire DTO의 marker | DTO 작성자 | 도메인 모델 대용 |

일반 기능 개발자가 알아야 할 핵심 API는 대부분 다음 셋으로 제한된다.

```csharp
INetworkClient.ConnectAsync(...)
INetworkClient.RequestAsync<TRequest, TResponse>(...)
IMessageDispatcher.Subscribe<TMessage>(...)
```

---

## 4. 객체 소유권과 수명

### 4.1 앱 수명 객체

다음 객체는 `AppCompositionRoot`에서 한 번 생성하고 `AppServices`가 소유한다.

```text
GameInstance [DontDestroyOnLoad]
└─ AppServices
   ├─ TcpNetworkClient
   │  ├─ TcpTransport
   │  ├─ PacketEncoder / PacketDecoder
   │  ├─ MessageRegistry / BinaryMessageSerializer
   │  ├─ MessageDispatcher
   │  ├─ NetworkRequestManager
   │  └─ MainThreadMessageQueue
   └─ Feature Service
```

이 객체들은 씬에 귀속하지 않는다. 씬이 전환되어도 같은 TCP 연결을 유지한다.

### 4.2 씬 및 UI 수명 객체

Scene EntryPoint, Presenter, View는 앱 수명 서비스에서 필요한 기능 서비스를 가져오되 해당 서비스를 소유하거나 dispose하지 않는다.

대신 자신이 생성한 이벤트 구독 토큰과 요청용 `CancellationTokenSource`만 정리한다.

```text
SceneEntryPoint
├─ Feature Service 참조     빌림
├─ IDisposable 구독 토큰   소유
└─ CancellationTokenSource 소유
```

### 4.3 종료 순서

앱 종료 또는 Play Mode 종료 시 권장 순서:

```text
Feature Service의 message 구독 해제
→ NetworkClient pending request 실패 처리
→ receive/send loop 취소
→ socket close
→ Transport dispose
→ 나머지 AppServices dispose
```

`AppServices.Dispose()`가 네트워크 클라이언트를 최종 정리한다. UI에서 `Network.DisposeAsync()`를 호출하면 안 된다.

---

## 5. 앱에 모듈 등록하기

네트워크 내부 구현은 `AppCompositionRoot`에서만 조립한다. 기능 코드가 직접 `new TcpNetworkClient()`를 호출하지 않는다.

개념적인 조립 예시:

```csharp
MessageRegistry registry = MessageRegistry.CreateDefault();
IMessageSerializer serializer = new BinaryMessageSerializer(registry);
PacketEncoder encoder = new PacketEncoder(NetworkLimits.Default);
PacketDecoder decoder = new PacketDecoder(NetworkLimits.Default);
MessageDispatcher dispatcher = new MessageDispatcher();
MainThreadMessageQueue inboundQueue = new MainThreadMessageQueue();
INetworkTransport transport = new TcpTransport();

INetworkClient network = new TcpNetworkClient(
    transport,
    encoder,
    decoder,
    serializer,
    registry,
    dispatcher,
    inboundQueue,
    new NetworkRequestManager());

```

`AppServices`는 최소한 다음 공개 프로퍼티를 제공한다.

```csharp
public INetworkClient Network { get; }
```

구체 클래스 대신 공개 인터페이스를 노출하여 테스트에서 fake client로 교체할 수 있게 한다.

---

## 6. 서버 연결 사용법

### 6.1 권장 연결 시점

TCP 소켓은 Lobby Scene에 들어간 후가 아니라 **Lobby 진입을 요청한 뒤, 씬을 전환하기 전** 생성하고 연결한다.

```text
MainMenu에서 시작/로그인 클릭
→ 로딩 UI 표시
→ ConnectAsync
→ 연결 성공 확인
→ 필요한 Scene 로드
→ 실패하면 오류 및 재시도 표시
```

소켓은 Scene 객체가 아니라 앱 수명 `TcpNetworkClient`가 소유한다.

### 6.2 연결 코드

연결 정책은 `MainMenuEntryPoint` 자체보다 `AppFlowManager` 또는 별도 `ConnectionService`에 둔다.

```csharp
public async Task ConnectAsync(CancellationToken cancellationToken)
{
    NetworkEndpoint endpoint = _projectConfig.GameServerEndpoint;
    if (_network.State == NetworkConnectionState.Disconnected)
    {
        await _network.ConnectAsync(endpoint, cancellationToken);
    }
}
```

### 6.3 Endpoint 설정

host와 port를 UI 코드에 하드코딩하지 않는다. `ProjectConfig` 또는 빌드 환경별 설정에서 주입한다.

```csharp
[Serializable]
public sealed class NetworkEndpoint
{
    public string Host;
    public int Port = 10000;
    public float ConnectTimeoutSeconds = 5f;
}
```

필수 검증:

- host가 비어 있지 않음
- port가 `1~65535`
- timeout이 0보다 큼
- 운영 빌드가 개발 endpoint를 사용하지 않음

### 6.4 중복 연결 요청

호출 전 상태를 확인하더라도 최종 중복 방지는 `INetworkClient` 내부가 담당한다.

권장 정책:

- `Disconnected`: 연결 가능
- `Connecting`: 새 호출 거절
- `Connected`: 같은 endpoint면 성공으로 간주하거나 명시적 no-op
- `Disconnecting`: 연결 거절
- `Faulted`: 정리 완료 후 새로운 연결 허용

UI 버튼은 연결 작업 중 비활성화하여 사용자 중복 입력도 막는다.

---

## 7. 메시지 전송 방식 선택

네트워크 메시지는 세 가지 방식으로 사용한다.

| 방식 | 사용 시점 | 예시 |
|---|---|---|
| `SendAsync` | 응답을 기다리지 않는 명령 | 입력 상태, typing 알림 |
| `RequestAsync` | 성공/실패 또는 데이터 응답이 필요 | 상태 조회, 명령 처리 결과 |
| `Subscribe` | 서버가 임의 시점에 보내는 Push | 상태 변경 알림 |

응답이 필요한데 `SendAsync` 후 별도 Push를 기다리는 패턴은 피한다. 요청/응답에는 `RequestAsync`를 사용한다.

---

## 8. 요청/응답 사용법

### 8.1 Feature Service에서 요청하기

```csharp
public sealed class ExampleService
{
    private readonly INetworkClient _network;
    public ExampleService(INetworkClient network) => _network = network;

    public ValueTask SendAsync(int userId, double pos,
        CancellationToken cancellationToken) =>
        _network.SendAsync(new ExamplePayload(userId, pos), cancellationToken);
}
```

Feature Service의 책임:

- 호출 인자 사전 검증
- 적절한 timeout 선택
- wire response를 domain result로 변환
- 서버 `ErrorCode`를 도메인 오류로 매핑
- 필요한 경우 로컬 상태 갱신

`INetworkClient`의 책임:

- `RequestId` 생성
- 직렬화와 송신
- response 매칭
- timeout/cancellation
- 연결 종료 시 pending request 실패

### 8.2 UI에서 기능 요청하기

```csharp
private CancellationTokenSource _requestCancellation;

public async void OnSendButtonClicked()
{
    if (_requestCancellation != null)
    {
        return;
    }

    _requestCancellation = new CancellationTokenSource();
    _joinButton.interactable = false;

    try
    {
        await _exampleService.SendAsync(
            _userId, _pos, _requestCancellation.Token);
    }
    catch (OperationCanceledException)
    {
        // 화면 종료로 취소된 경우 별도 오류 UI를 띄우지 않는다.
    }
    finally
    {
        _requestCancellation.Dispose();
        _requestCancellation = null;

        if (_joinButton != null)
        {
            _joinButton.interactable = true;
        }
    }
}

private void OnDestroy()
{
    _requestCancellation?.Cancel();
    _requestCancellation?.Dispose();
    _requestCancellation = null;
}
```

Unity button callback은 `async void`가 불가피할 수 있다. 이 경계에서만 사용하고, 실제 서비스 API는 반드시 `Task`를 반환한다. callback 내부에서 예외가 빠져나가지 않게 처리한다.

### 8.3 Timeout 기준

권장 초기값:

- 단순 상태 조회: 3~5초
- 처리 시간이 긴 명령: 서버 계약에 따라 별도 지정
- 일반 command 응답: 3초
- 파일 업로드: TCP 게임 채널이 아니라 별도 HTTP 정책

timeout은 UX와 서버 처리 시간을 기준으로 메시지별 결정한다. 모든 요청에 하나의 전역 timeout을 강제하지 않는다.

---

## 9. 응답 없는 메시지 전송

서버 확인이 필요 없는 메시지만 `SendAsync`를 사용한다.

```csharp
public ValueTask SendExampleAsync(
    int userId,
    double pos,
    CancellationToken cancellationToken)
{
    return _network.SendAsync(
        new ExamplePayload(userId, pos),
        cancellationToken);
}
```

주의 사항:

- 호출자는 반환된 `ValueTask`를 await한다.
- `fire-and-forget`으로 버리지 않는다.
- 프레임마다 전송되는 값은 변경 여부, 주기, batching을 먼저 설계한다.
- 서버가 처리 성공을 보장해야 한다면 `RequestAsync`로 바꾼다.
- TCP 전달 성공은 게임 명령 처리 성공을 의미하지 않는다.

---

## 10. 서버 Push 구독

### 10.1 Feature Service에서 구독

서버 Push의 기본 구독자는 Feature Service다.

```csharp
public sealed class ExampleReceiver : IDisposable
{
    private readonly IDisposable _subscription;
    public event Action<ExamplePayload> Received;

    public ExampleReceiver(INetworkClient network)
    {
        _subscription = network.Messages
            .Subscribe<ExamplePayload>(message => Received?.Invoke(message));
    }
    public void Dispose() => _subscription.Dispose();
}
```

handler는 Unity 메인 스레드에서 실행되므로 Unity 객체를 사용할 수 있다. 그래도 handler에서 무거운 연산이나 blocking I/O를 수행하면 프레임이 멈추므로 금지한다.

### 10.2 여러 구독 묶기

서비스가 여러 메시지를 받는 경우 `CompositeSubscription`을 사용한다.

```csharp
private readonly CompositeSubscription _subscriptions = new();

public ChatService(INetworkClient network)
{
    _subscriptions.Add(
        network.Messages.Subscribe<ChatReceivedMessage>(OnChatReceived));
    _subscriptions.Add(
        network.Messages.Subscribe<ChatDeletedMessage>(OnChatDeleted));
    _subscriptions.Add(
        network.Messages.Subscribe<UserMutedMessage>(OnUserMuted));
}

public void Dispose()
{
    _subscriptions.Dispose();
}
```

### 10.3 UI에서 도메인 이벤트 구독

UI는 Feature Service가 제공하는 도메인 이벤트를 구독한다.

```csharp
private void OnEnable() => _exampleReceiver.Received += Render;

private void OnDisable() => _exampleReceiver.Received -= Render;
```

UI가 `network.Messages.Subscribe<ExamplePayload>`를 직접 사용하는 것은 다음과 같은 진단 화면에만 제한한다.

- 개발자 네트워크 모니터
- 패킷 디버거
- 프로토콜 테스트용 화면

일반 게임 UI가 wire DTO에 직접 의존하면 DTO 변경이 모든 화면으로 전파되므로 허용하지 않는다.

---

## 11. 연결 상태와 오류 사용법

### 11.1 상태를 polling하지 않기

버튼을 갱신하기 위해 매 프레임 `network.State`를 조회하지 않는다. 연결 상태 변경 이벤트를 받아 화면 상태를 변경한다.

개념적인 기능 서비스 API:

```csharp
public interface IConnectionStatusSource
{
    NetworkConnectionState Current { get; }
    event Action<NetworkConnectionState> Changed;
    event Action<NetworkError> Faulted;
}
```

UI 매핑 예시:

| 연결 상태 | UI 동작 |
|---|---|
| `Disconnected` | 접속 버튼 활성화 |
| `Connecting` | 로딩 표시, 접속 버튼 비활성화 |
| `Connected` | Lobby 진입 가능 |
| `Disconnecting` | 입력 비활성화 |
| `Reconnecting` | 재연결 안내 |
| `Faulted` | 오류와 재시도 버튼 표시 |

### 11.2 오류 변환

UI에서 `SocketException.SocketErrorCode`를 직접 분기하지 않는다.

```text
SocketException
→ TcpTransport가 NetworkErrorKind로 변환
→ ConnectionService가 사용자 행동으로 변환
→ UI는 ViewState 렌더링
```

예시:

| `NetworkErrorKind` | 사용자 동작 |
|---|---|
| `ConnectTimeout` | 서버 연결 시간 초과, 재시도 제공 |
| `ConnectionRefused` | 서버 접속 불가, 재시도 제공 |
| `RemoteClosed` | 연결 끊김, 메인 메뉴 이동 또는 재접속 |
| `ProtocolViolation` | 재시도보다 버전 확인 안내 |
| `RequestTimeout` | 해당 동작만 다시 시도 |
| `Cancelled` | 일반적으로 오류 표시 없음 |

서버의 문자열을 그대로 사용자에게 표시하지 않는다. `ErrorCode`를 클라이언트 현지화 키로 변환한다.

---

## 12. 메인 스레드 Pump

수신 루프는 백그라운드에서 동작하지만 실제 handler 호출은 `GameInstance.Update()`에서 수행한다.

개념적인 연결:

```csharp
private void Update()
{
    Services?.Network.Pump(maxMessagesPerFrame: 200);
    Services?.Input.Update();
}
```

실제 호출 순서는 게임 요구사항에 맞게 고정하고 문서화한다. 서버 상태를 먼저 반영한 뒤 UI와 게임 프레임 로직이 읽게 하려면 network pump를 입력/게임 update보다 먼저 호출한다.

다음 위치에서 `Pump()`를 호출하면 안 된다.

- 각 Scene EntryPoint
- 여러 UI Presenter
- `TcpTransport`의 receive thread
- 하나 이상의 `MonoBehaviour.Update`

앱 전체에서 정확히 한 번만 호출해야 한다. 중복 호출은 한 프레임의 처리량 제한과 이벤트 순서를 불명확하게 만든다.

---

## 13. 새로운 메시지 추가 절차

새 프로토콜 메시지를 추가할 때 다음 순서를 따른다.

### 13.1 서버와 계약 확정

먼저 다음 항목을 C++ 서버 담당자와 합의한다.

- message ID
- 방향: C2S, S2C 또는 양방향
- request/response 또는 push 여부
- 필드 순서와 고정 크기 타입
- signed 여부와 엔디언
- 고정 길이 또는 가변 길이 표현 방식
- 오류 코드
- 크기 제한
- 버전 호환 정책

### 13.2 Message ID 추가

```csharp
public enum MessageId : uint
{
    C2S_ExamplePayload = 1,
}
```

기존 ID를 재사용하거나 의미를 변경하지 않는다. 폐기된 ID도 다른 메시지에 다시 할당하지 않는다.

### 13.3 Wire DTO 작성

```csharp
public sealed class ExamplePayload : INetworkMessage
{
    public ExamplePayload(int userId, double pos)
    {
        UserId = userId;
        Pos = pos;
    }

    public int UserId { get; }
    public double Pos { get; }
}
```

DTO 규칙:

- 데이터만 보유
- Unity 타입 사용 금지
- 로직과 서비스 참조 금지
- 서버 계약의 필드 순서와 크기가 정확히 일치
- 가변 길이 필드의 길이 표현을 명시
- 민감 정보가 `ToString()` 또는 로그로 새지 않게 주의

### 13.4 Payload codec 작성

DTO와 codec은 `Infrastructure/Network/Payloads` 아래의 별도 파일로 작성한다. Codec은 static 유틸리티가 아니라 `IPayloadCodec<TPayload>` 구현체다.

```csharp
public sealed class ExamplePayloadCodec : IPayloadCodec<ExamplePayload>
{
    public byte[] Encode(ExamplePayload payload)
    {
        // 서버 계약에 맞춰 정확한 길이와 endian으로 기록한다.
    }

    public ExamplePayload Decode(ReadOnlyMemory<byte> payload)
    {
        // 길이를 먼저 검증하고 계약 순서대로 읽는다.
    }
}
```

Codec은 payload null, 정확한 payload 길이, 정수 및 부동소수점 endian을 검증해야 한다.

### 13.5 Registry 등록

```csharp
registry.Register(
    MessageId.C2S_ExamplePayload,
    new ExamplePayloadCodec());
```

제네릭 타입은 `IPayloadCodec<ExamplePayload>`에서 추론되므로 `Register<ExamplePayload>`를 명시하지 않아도 된다. `MessageRegistry.CreateDefault()`에도 같은 등록을 추가한다. 중복 ID와 중복 타입 등록은 앱 시작 시 즉시 실패해야 한다.

### 13.6 Feature Service API 추가

```csharp
public ValueTask SendExampleAsync(
    int userId,
    double pos,
    CancellationToken cancellationToken) =>
    _network.SendAsync(
        new ExamplePayload(userId, pos),
        cancellationToken);
```

기능 계층은 필요할 때 DTO 대신 의미 있는 인자와 도메인 결과를 노출한다.

### 13.7 테스트 추가

최소 테스트:

- payload binary 직렬화 golden test
- encode/decode 왕복 및 정확한 12바이트 길이 검사
- message ID registry test
- request/response mapping test
- 서버 error response 변환 test
- push handler와 구독 해제 test
- C++/C# 상호 호환 frame test

---

## 14. 씬별 권장 사용법

### 14.1 Start/MainMenu

- endpoint 선택
- TCP 연결 시작
- 인증
- 실패 UI 및 재시도
- 성공 시 Lobby 전환

### 14.2 Lobby

- 이미 연결 및 인증된 상태를 전제로 함
- 방 목록 요청
- 방 생성/입장 요청
- 방 목록 변경 Push 구독은 `LobbyService`가 담당
- Lobby Scene 종료 시 UI 이벤트만 해제, TCP 연결은 유지

### 14.3 WaitingRoom

- 필요한 상태 조회 또는 기존 Feature Service 상태 사용
- 플레이어 입장/퇴장/준비 상태 Push 표시
- 방 나가기 요청 시 성공 후 Lobby 이동
- 예기치 않은 연결 종료 시 입력 차단 후 공통 연결 오류 Flow 실행

### 14.4 InGame

- 서버 권위 command를 Feature Service를 통해 전송
- 서버 Push를 도메인 상태에 적용
- 매우 잦은 메시지는 batching, rate limit, coalescing 정책 적용
- 프레임마다 발생하는 Unity 상태를 무조건 TCP로 보내지 않음
- InGame Scene이 종료되어도 로그아웃이 아니라면 TCP 연결 유지

### 14.5 Logout 및 앱 종료

- 가능하면 logout request 전송
- 응답 또는 짧은 timeout 후 `DisconnectAsync`
- 사용자 session 초기화
- 메인 메뉴로 이동
- 앱 종료 시 응답 대기를 무한히 하지 않고 즉시 cancellation/close 가능해야 함

---

## 15. 테스트에서 사용하는 방법

Feature Service 단위 테스트에서는 실제 socket을 열지 않는다. `INetworkClient` fake를 주입한다.

실제 서버 연결을 수동 확인할 때는 `Assets/Game/App/Scenes/NetworkTest.unity`를 연다. 이 씬의 `NetworkTestEntryPoint`는 `GameInstance.Instance.Services.Network`를 빌려 사용하며 다음 동작을 제공한다.

- 입력한 IP와 port로 5초 timeout 연결
- `ExamplePayload(5, 10.5)` 전송
- 수신 `ExamplePayload`, 연결 상태 변경, 네트워크 오류 로그 출력
- 씬 종료 시 메시지 및 상태 이벤트 구독 해제

테스트 EntryPoint는 앱 수명 `INetworkClient`를 소유하거나 dispose하지 않는다. 연결과 송신 버튼은 현재 상태와 입력값을 확인한 뒤 사용하고, 결과와 예외는 Unity Console에서 확인한다.

```csharp
var codec = new ExamplePayloadCodec();
byte[] payload = codec.Encode(new ExamplePayload(42, 12.5));
ExamplePayload decoded = codec.Decode(payload);

Assert.That(payload.Length, Is.EqualTo(12));
Assert.That(decoded.UserId, Is.EqualTo(42));
Assert.That(decoded.Pos, Is.EqualTo(12.5));
```

서버 Push 테스트:

```csharp
FakeNetworkClient network = new FakeNetworkClient();
ExampleReceiver service = new ExampleReceiver(network);
ExamplePayload observed = null;
service.Received += message => observed = message;
network.Publish(new ExamplePayload(42, 12.5));

Assert.That(observed, Is.Not.Null);
```

`FakeNetworkClient.Publish`는 테스트 전용 API이며 운영 `INetworkClient`에는 노출하지 않는다.

실제 TCP 연결은 Transport/통합 테스트에서만 사용한다.

---

## 16. 자주 발생하는 잘못된 사용

### 16.1 UI에서 직접 요청 DTO 전송

```csharp
// 잘못된 사용
await services.Network.SendAsync(new ExamplePayload(userId, pos));
```

```csharp
// 올바른 사용
await exampleService.SendAsync(userId, pos, cancellationToken);
```

### 16.2 구독 해제 누락

```csharp
// 잘못된 사용: 씬을 다시 열 때 handler가 중복됨
network.Messages.Subscribe<ExamplePayload>(OnReceived);
```

```csharp
// 올바른 사용
_subscription = network.Messages
    .Subscribe<ExamplePayload>(OnReceived);

// 소유자 종료 시
_subscription.Dispose();
```

### 16.3 Read 결과 하나를 패킷 하나로 처리

```csharp
// 잘못된 사용
int count = await stream.ReadAsync(buffer);
HandleOnePacket(buffer.AsSpan(0, count));
```

TCP read 결과는 패킷 일부 또는 여러 패킷일 수 있다. 반드시 `PacketDecoder.Append`와 반복 `TryRead`를 사용한다.

### 16.4 Receive thread에서 UI 갱신

```csharp
// 잘못된 사용
await stream.ReadAsync(buffer);
statusText.text = "Received";
```

수신 결과는 `MainThreadMessageQueue`에 넣고 `GameInstance.Update → Pump → Dispatcher`를 통해 전달한다.

### 16.5 요청 Task를 버림

```csharp
// 잘못된 사용
exampleService.SendAsync(userId, pos, cancellationToken);
```

항상 await하고 성공, 실패, timeout, cancellation을 처리한다.

### 16.6 씬 전환 때 NetworkClient 폐기

Lobby, WaitingRoom, InGame은 같은 앱 수명 연결을 공유한다. Scene EntryPoint의 `OnDestroy`에서 NetworkClient를 dispose하지 않는다.

### 16.7 서버 응답을 신뢰하고 즉시 Unity 객체 생성

Feature Service에서 범위, null, ID 중복, 현재 상태와의 일관성을 먼저 검증한다. 검증된 도메인 상태만 UI와 World 계층으로 전달한다.

---

## 17. 코드 리뷰 체크리스트

새 네트워크 기능을 리뷰할 때 확인한다.

- [ ] UI가 Socket, Transport, PacketCodec을 직접 참조하지 않는가?
- [ ] 기능 서비스가 `INetworkClient` 계약에만 의존하는가?
- [ ] 요청과 서버 Push 중 적절한 방식을 선택했는가?
- [ ] 모든 비동기 요청에 timeout 또는 cancellation이 있는가?
- [ ] 반환된 Task/ValueTask를 await하는가?
- [ ] 구독 토큰의 소유자와 해제 시점이 명확한가?
- [ ] wire DTO와 domain/view model이 분리되어 있는가?
- [ ] DTO에 Unity 타입이나 민감한 로그 정보가 없는가?
- [ ] message ID가 서버 계약 및 registry와 일치하는가?
- [ ] handler가 Unity 메인 스레드에서만 Unity API를 호출하는가?
- [ ] handler에서 blocking I/O나 무거운 연산을 하지 않는가?
- [ ] 연결 종료 시 pending 작업과 UI 상태가 정리되는가?
- [ ] 단위 테스트와 C++/C# 호환 테스트가 추가되었는가?

---

## 18. 빠른 선택 가이드

개발 중 어떤 API를 써야 할지 모를 때 다음 기준을 사용한다.

```text
서버 연결/종료가 필요한가?
└─ App Flow 또는 ConnectionService에서 INetworkClient 사용

서버의 처리 결과가 필요한가?
├─ 예 → Feature Service에서 RequestAsync<TRequest, TResponse>
└─ 아니오 → Feature Service에서 SendAsync<TMessage>

서버가 임의 시점에 알리는 메시지인가?
└─ Feature Service에서 Messages.Subscribe<TMessage>

화면을 갱신해야 하는가?
└─ Feature Service의 domain event/view state를 UI가 구독

새 패킷을 추가하는가?
└─ 서버 계약 → MessageId → DTO → Registry → Service → Test 순서
```

모듈 사용의 최종 기준은 다음 한 문장으로 요약한다.

> 앱 흐름은 연결을 소유하고, Feature Service는 패킷을 도메인 동작으로 변환하며, UI는 Feature Service만 사용하고, Transport와 Protocol 구현은 네트워크 모듈 내부에 숨긴다.
