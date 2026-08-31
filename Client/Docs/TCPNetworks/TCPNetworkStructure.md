# Unity 클라이언트 RAW TCP 네트워크 구조 설계

## 1. 문서 목적

이 문서는 Unity 6.3 클라이언트가 C++ RAW TCP 게임 서버와 직접 연결을 수립하고, 패킷을 안전하게 송수신하며, 수신 메시지를 게임 로직·서비스·UI가 이벤트 방식으로 소비할 수 있도록 하는 네트워크 계층을 정의한다.

이 설계에서 말하는 `Transport`는 일반적인 전송 계층을 뜻하며 Unity Transport 패키지를 의미하지 않는다. 실제 구현은 .NET의 `System.Net.Sockets.Socket` 또는 `TcpClient`와 `NetworkStream`을 사용한다.

구현의 핵심 목표는 다음과 같다.

- TCP 스트림의 분할 수신과 합쳐진 수신을 올바르게 처리한다.
- 소켓 I/O와 Unity 메인 스레드를 분리한다.
- 네트워크 패킷 타입이 UI와 게임 규칙에 직접 침투하지 않게 한다.
- 연결, 종료, 오류, 요청/응답, 서버 푸시를 일관된 API로 제공한다.
- 앱 종료 및 씬 전환 시 구독과 비동기 작업을 안전하게 정리한다.
- 프로토콜 오류와 과도한 패킷으로부터 클라이언트를 보호한다.

이 문서는 설계 기준이며 실제 메시지 ID와 DTO 필드는 서버 기능이 확정될 때 별도 프로토콜 명세로 관리한다.

---

## 2. 현재 상태와 전제

### 2.1 클라이언트

현재 클라이언트에는 TCP 구현이 없다. `BackendApiClient`, `AppEventBus`도 비어 있고 `AppServices`에는 네트워크 서비스가 등록되어 있지 않다.

본 문서는 다음 기술을 사용하거나 전제로 하지 않는다.

- Photon 또는 Photon Fusion
- Unity Netcode for GameObjects(NGO)
- Unity Transport
- Unity Multiplayer Services
- Unity의 네트워크 객체, RPC, NetworkVariable 또는 상태 복제 기능

로그인, 로비, 방, 채팅, 게임 명령 및 서버 권위 상태는 모두 C++ 서버와 합의한 자체 TCP 프로토콜을 통해 처리한다. 연결, 프레이밍, 직렬화, 메시지 라우팅, 요청/응답 및 재접속도 프로젝트 코드가 직접 소유한다.

기존 `Infrastructure/Network/Fusion` 폴더의 빈 클래스는 본 TCP 설계에 포함하지 않으며 재사용하거나 확장하지 않는다. TCP 구현은 `Infrastructure/Network/TCP`, 패킷 처리는 `Infrastructure/Network/Protocol`, 메시지 DTO와 codec은 `Infrastructure/Network/Payloads` 아래에 둔다. 혼동 방지를 위해 실제 구현 작업 시 기존 빈 Fusion 구조는 별도 정리 대상으로 다룬다.

### 2.2 서버

현재 C++ 서버는 `ServerCore/Session`에서 IOCP 기반 accept/receive를 수행한다. 다만 다음 항목이 아직 없다.

- 송신 처리
- 패킷 헤더 및 메시지 ID
- 누적 수신 버퍼
- 반쪽 패킷 및 여러 패킷이 한 번에 수신되는 경우의 파싱
- 직렬화 규격
- 요청/응답 상관관계

TCP는 메시지가 아니라 바이트 스트림이다. 한 번의 `WSARecv` 또는 `NetworkStream.ReadAsync` 결과가 정확히 패킷 하나라는 보장은 없다. 따라서 아래 프레이밍 규격과 누적 파서는 서버와 클라이언트 양쪽에 함께 구현해야 한다.

---

## 3. 설계 원칙

1. **Transport는 바이트만 안다.** `TcpTransport`는 연결과 바이트 송수신만 담당한다.
2. **Protocol은 프레임을 안다.** 헤더 검증, 누적 버퍼, 직렬화는 소켓과 분리한다.
3. **Dispatcher는 타입을 안다.** 메시지 ID를 구체 메시지 타입과 핸들러에 연결한다.
4. **Unity 객체는 메인 스레드에서만 만진다.** 백그라운드 수신 루프가 UI나 `MonoBehaviour`를 호출하지 않는다.
5. **게임 기능은 Transport에 의존하지 않는다.** 기능 서비스는 `INetworkClient` 또는 기능별 Gateway에 의존한다.
6. **연결 상태는 명시적인 상태 머신으로 관리한다.** bool 여러 개로 연결 상태를 표현하지 않는다.
7. **구독은 소유자가 해제한다.** 모든 구독 API는 `IDisposable` 토큰을 반환한다.
8. **프로토콜 위반은 즉시 실패시킨다.** 크기, 버전, 메시지 ID가 잘못된 프레임을 무한히 수용하지 않는다.
9. **한 연결에는 한 송신 writer만 둔다.** 동시에 여러 `WriteAsync`가 실행되어 프레임이 섞이지 않게 한다.
10. **세션 세대를 구분한다.** 이전 연결에서 늦게 도착한 완료 콜백이 새 연결 상태를 변경하지 못하게 한다.

---

## 4. 전체 계층

```text
UI / Presenter / Scene EntryPoint
              │
              │ 도메인 이벤트 구독, Command 호출
              ▼
Feature Service / Gateway
(Feature Services ...)
              │
              │ typed Send / Request / Subscribe
              ▼
INetworkClient
├─ ConnectionStateMachine
├─ NetworkRequestManager
└─ IMessageDispatcher
              │
              ▼
PacketCodec / MessageSerializer / MessageRegistry
              │
              ▼
TcpTransport
├─ ConnectAsync / DisconnectAsync
├─ 단일 Send Loop
└─ Receive Loop
              │
              ▼
         C++ TCP Server
```

수신 흐름은 다음과 같다.

```text
NetworkStream.ReadAsync (백그라운드)
  → ReceiveAccumulator.Append
  → PacketCodec.TryReadFrame (0..N개)
  → MessageRegistry + Serializer.Deserialize
  → MainThreadMessageQueue.Enqueue
  → GameInstance.Update에서 NetworkClient.Pump
  → RequestManager가 응답 완결 또는 MessageDispatcher.Publish
  → Feature Service
  → 도메인 상태/이벤트
  → UI
```

`MessageDispatcher.Publish` 이후의 핸들러는 모두 Unity 메인 스레드에서 실행한다.

---

## 5. 패킷 프레임 규격

> **⚠ 이 장(5장)은 폐기되었습니다 (2026-08-31).** 아래의 24바이트 `LIRI` 매직 헤더와
> Big Endian 규격은 실제 구현과 다릅니다. 현재 유효한 Wire 계약은 저장소 루트의
> **`PACKET_SPEC.md`** 입니다 — 8바이트 헤더(`size`/`packetId`/`sequence`), Little Endian.
> 이 장은 초기 설계 이력으로만 남겨둡니다. 4장, 6~18장은 여전히 유효합니다.

### 5.1 고정 헤더

초기 규격은 24바이트 고정 헤더를 사용한다. 모든 정수는 **Network Byte Order(Big Endian)** 로 인코딩한다. C#의 구조체 메모리를 그대로 전송하거나 C++ 구조체를 `reinterpret_cast`하여 전송하지 않는다. 패딩과 엔디언 차이를 피하기 위해 필드별로 명시적으로 읽고 쓴다.

| Offset | 크기 | 타입 | 필드 | 설명 |
|---:|---:|---|---|---|
| 0 | 4 | `uint32` | `Magic` | 고정값 `0x4C495249` (`LIRI`) |
| 4 | 2 | `uint16` | `Version` | 프로토콜 버전, 최초 `1` |
| 6 | 2 | `uint16` | `Flags` | 응답/오류/압축 등 비트 플래그 |
| 8 | 4 | `uint32` | `MessageId` | 메시지 종류 |
| 12 | 4 | `uint32` | `PayloadLength` | 헤더를 제외한 payload 크기 |
| 16 | 4 | `uint32` | `RequestId` | 요청/응답 연결용, 서버 푸시는 `0` |
| 20 | 4 | `uint32` | `Sequence` | 연결 내 송신 순번, 진단 및 중복 탐지용 |

`TotalFrameLength = 24 + PayloadLength`이다.

권장 플래그:

```csharp
[Flags]
public enum PacketFlags : ushort
{
    None       = 0,
    Response   = 1 << 0,
    Error      = 1 << 1,
    Compressed = 1 << 2,
}
```

초기 구현에서는 `Compressed`를 보내지 않는다. 암호화 여부는 TCP 자체 암호화 플래그가 아니라 TLS 적용으로 해결한다.

### 5.2 크기 제한

- `MaxPayloadSize`: 기본 1 MiB
- `MaxBufferedBytes`: 기본 2 MiB
- 헤더의 `PayloadLength`가 제한을 넘으면 프로토콜 오류로 연결을 종료한다.
- 그림 원본과 같은 대용량 바이너리는 이 게임 패킷 채널로 직접 보내지 않고 HTTP/object storage 업로드를 사용한다.

크기 제한은 클라이언트와 서버에서 동일하게 적용한다.

### 5.3 직렬화

Payload는 JSON이 아니라 서버와 합의한 필드 순서와 크기에 따라 구성한 **raw byte 배열**이다. 각 메시지 codec은 고정 폭 타입과 엔디언을 명시하고 정확한 payload 길이를 검증한다.

직렬화 규칙:

- UTF-8, BOM 없음
- 필드 순서, 크기, signed 여부와 엔디언은 서버 계약과 일치
- enum은 초기에는 숫자로 전송
- 시간은 UTC Unix milliseconds (`int64`)
- ID 범위를 문서화하고 C++/C#에서 동일한 너비의 타입 사용
- 알 수 없는 필드는 무시할 수 있으나 필수 필드 누락은 해당 메시지 오류
- payload가 없는 메시지는 길이 `0`

### 5.4 메시지 ID

메시지 ID는 코드 곳곳의 magic number로 사용하지 않는다.

```csharp
public enum MessageId : uint
{
    C2S_ExamplePayload = 1,
}
```

범위 예시:

- `1~99`: 연결 관리/heartbeat
- `1000~1999`: 인증 및 사용자
- `2000~2999`: 로비와 방
- `3000~3999`: 인게임
- `4000~4999`: 채팅/소셜

ID와 payload 계약의 최종 원본은 하나만 유지해야 한다. 장기적으로 schema에서 C#과 C++ codec 코드를 생성하는 방식을 권장한다.

---

## 6. 주요 인터페이스

### 6.1 Transport

```csharp
public interface INetworkTransport : IAsyncDisposable
{
    bool IsConnected { get; }

    Task ConnectAsync(
        string host,
        int port,
        CancellationToken cancellationToken);

    ValueTask SendAsync(
        ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken);

    Task DisconnectAsync(DisconnectReason reason);
}
```

`TcpTransport` 구현 책임:

- `TcpClient`/`Socket` 생성 및 DNS 연결
- connect timeout과 취소
- `NetworkStream` 소유
- receive loop 시작/종료
- send queue 또는 `SemaphoreSlim`을 이용한 단일 writer 보장
- 정상 종료와 예외 종료를 한 번만 통지
- `SocketException`, EOF, 취소를 `TransportClosed` 모델로 정규화

Transport는 payload 형식, `MessageId`, UI 이벤트를 알지 않는다.

### 6.2 상위 Network Client

```csharp
public interface INetworkClient : IAsyncDisposable
{
    NetworkConnectionState State { get; }
    IMessageDispatcher Messages { get; }

    Task ConnectAsync(
        NetworkEndpoint endpoint,
        CancellationToken cancellationToken = default);

    Task DisconnectAsync(
        DisconnectReason reason = DisconnectReason.UserRequested);

    ValueTask SendAsync<TMessage>(
        TMessage message,
        CancellationToken cancellationToken = default)
        where TMessage : class, INetworkMessage;

    Task<TResponse> RequestAsync<TRequest, TResponse>(
        TRequest request,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
        where TRequest : class, INetworkMessage
        where TResponse : class, INetworkMessage;

    void Pump(int maxMessagesPerFrame = 200);
}
```

`Pump`은 `GameInstance.Update()`에서 프레임마다 한 번 호출한다. 한 프레임에 무제한 메시지를 처리하지 않고 개수 또는 시간 budget을 둬 프레임 스파이크를 방지한다. 남은 메시지는 다음 프레임에 처리한다.

### 6.3 메시지 모델

```csharp
public interface INetworkMessage
{
}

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

DTO에는 다음을 넣지 않는다.

- `GameObject`, `Transform`, `Vector3` 같은 Unity 객체/타입
- 서비스 참조
- UI 문자열과 프리팹 참조

좌표가 필요하면 프로토콜 DTO로 `NetVector3(float X, float Y, float Z)`를 정의한 뒤 기능 계층에서 Unity 타입으로 변환한다.

---

## 7. Message Registry와 Codec

`MessageRegistry`는 메시지 ID, C# 타입, payload codec을 한 곳에 매핑한다. Wire DTO와 codec은 각각 별도 파일로 분리하며, codec은 메시지별 `IPayloadCodec<TPayload>` 구현체로 작성한다.

```csharp
public interface IMessageRegistry
{
    MessageId GetId<TMessage>() where TMessage : INetworkMessage;
    MessageId GetId(Type type);
    byte[] Serialize(INetworkMessage message);
    INetworkMessage Deserialize(MessageId id, ReadOnlySpan<byte> payload);
}

public interface IPayloadCodec<TPayload>
    where TPayload : class, INetworkMessage
{
    byte[] Encode(TPayload payload);
    TPayload Decode(ReadOnlyMemory<byte> payload);
}

public interface IMessageSerializer
{
    byte[] Serialize<TMessage>(TMessage message)
        where TMessage : INetworkMessage;

    INetworkMessage Deserialize(
        MessageId id,
        ReadOnlySpan<byte> payload);
}
```

> **`ExamplePayload`는 제거되었다 (2026-08-31).** 서버 계약에 없는 임시 에코 패킷이었고,
> 전체 계약이 Little Endian인데 이것만 Big Endian이라 규칙의 예외로 남아 있었다. 로그인
> 흐름이 생기면서 예정대로 삭제했고, `NetworkTest` 씬은 실제 계약 패킷인 `LoginRequest`(900)를
> 보낸다. 아래 표는 codec 작성 방식의 예시로만 읽을 것 — **실제 계약은
> 저장소 루트 `PACKET_SPEC.md`가 원본이다.**

예제 `ExamplePayload`의 binary 계약은 다음과 같다.

| Offset | Size | Type | Field |
|---:|---:|---|---|
| 0 | 4 | signed int32, big-endian | `userId` |
| 4 | 8 | IEEE 754 float64, big-endian | `pos` |

`ExamplePayloadCodec : IPayloadCodec<ExamplePayload>`은 위 순서대로 정확히 12바이트를 기록하고 읽는다. codec은 상태 없는 인스턴스로 registry에 주입하며, decode 시 payload 길이가 12바이트가 아니면 프로토콜 위반으로 처리한다.

```csharp
MessageRegistry registry = new MessageRegistry()
    .Register(MessageId.C2S_ExamplePayload, new ExamplePayloadCodec());
```

등록 시 중복 ID 또는 중복 타입은 앱 시작 단계에서 즉시 예외로 처리한다. 수신 시 알 수 없는 메시지 ID는 다음 정책을 적용한다.

- 동일 major protocol version 내 선택적 확장 메시지: 경고 후 폐기 가능
- 필수 시스템 메시지 또는 반복되는 미등록 ID: 프로토콜 불일치로 연결 종료

**구현(2026-08-31):** 연결마다 미등록 패킷 수를 세어 `MaximumUnknownPacketsPerConnection`
(현재 64)을 넘으면 `ProtocolViolationException`으로 연결을 끊는다. 그 아래에서는 경고 후
건너뛴다 — 상대가 새 패킷을 먼저 추가한 경우를 죽이지 않기 위해서다. 카운터는 연결마다
0으로 초기화된다.

`PacketCodec`은 상태 없는 header writer와 누적 상태를 가진 frame reader로 분리한다.

```csharp
public interface IPacketEncoder
{
    byte[] Encode(PacketEnvelope packet);
}

public interface IPacketDecoder
{
    void Append(ReadOnlySpan<byte> bytes);
    bool TryRead(out PacketEnvelope packet);
    void Reset();
}
```

`TryRead`는 다음을 보장한다.

1. 헤더보다 적게 쌓이면 `false`
2. magic/version/flags/size 검증
3. 전체 payload가 아직 없으면 소비하지 않고 `false`
4. 완성된 프레임 하나만 소비하고 `true`
5. 호출자가 `while (TryRead(...))`로 한 번에 여러 프레임 처리

---

## 8. MessageDispatcher

### 8.1 책임

`MessageDispatcher`는 역직렬화된 메시지를 타입별 구독자에게 전달한다. 연결 상태와 프로토콜 메시지를 구분하기 위해 다음 두 종류를 제공한다.

- `Subscribe<TMessage>`: 서버에서 수신한 typed message
- `SubscribeConnection`: 연결 상태 변경 및 오류

```csharp
public interface IMessageDispatcher
{
    IDisposable Subscribe<TMessage>(Action<TMessage> handler)
        where TMessage : class, INetworkMessage;

    IDisposable Subscribe<TMessage>(
        object owner,
        Action<TMessage> handler)
        where TMessage : class, INetworkMessage;
}
```

`Publish`는 외부 기능 코드에 노출하지 않고 네트워크 조립 계층에서만 사용할 수 있게 internal 인터페이스로 분리한다.

```csharp
internal interface IMessagePublisher
{
    void Publish(INetworkMessage message);
}
```

구현 규칙:

- 등록 순서대로 호출하되 기능 로직이 호출 순서에 의존하지 않게 한다.
- dispatch 중 구독/해제가 발생해도 안전하도록 handler snapshot을 사용한다.
- 한 handler의 예외가 다른 handler 실행을 막지 않게 개별적으로 잡고 로깅한다.
- 같은 delegate의 중복 구독을 자동으로 추론하지 않는다. 반환된 토큰을 각각 해제한다.
- 명시적인 구독 해제를 기본으로 한다. **다만 안전망은 둔다(2026-08-31 정정):**
  소유자가 `UnityEngine.Object`이고 이미 파괴되었다면 그 구독을 자동으로 제거한다. 대신
  **조용히 넘어가지 않고 경고를 남겨** 해제를 잊은 자리가 드러나게 한다. 안전망에 기대어
  해제를 생략하는 것은 여전히 금지다.
- 모든 handler는 메인 스레드에서 호출한다.

### 8.2 UI 구독 수명

UI나 씬 객체는 `OnEnable`에서 구독하고 `OnDisable`에서 해제하거나, 구독 토큰을 `CompositeDisposable`에 보관하고 `OnDestroy`에서 정리한다.

```csharp
private IDisposable _messageSubscription;

private void OnEnable()
{
    _messageSubscription =
        _network.Messages.Subscribe<ExamplePayload>(RenderExample);
}

private void OnDisable()
{
    _messageSubscription?.Dispose();
    _messageSubscription = null;
}
```

UI가 wire DTO를 직접 구독할 수도 있지만 기본 경로로 삼지 않는다. 권장 흐름은 기능 서비스가 wire DTO를 검증해 도메인 상태를 갱신하고 UI에는 도메인 이벤트를 제공하는 것이다.

```text
MessageDispatcher<ExamplePayload>
  → FeatureService.OnReceived
  → 도메인 상태 갱신
  → UI Render
```

이렇게 하면 프로토콜 필드 변경이 UI 전체로 전파되지 않는다.

---

## 9. 요청/응답과 서버 Push

### 9.1 요청/응답

`RequestAsync`는 0이 아닌 `RequestId`를 발급하고 pending dictionary에 완료 소스를 등록한다.

```text
Client Request  { RequestId = 42, Response flag 없음 }
Server Response { RequestId = 42, Response flag 있음 }
```

`NetworkRequestManager`의 책임:

- `RequestId` 원자적 발급, `0` 제외
- 기대 응답 타입과 `RequestId` 저장
- 응답 수신 시 `TaskCompletionSource` 완료
- timeout/cancellation 시 pending 제거
- 연결 종료 시 모든 pending 요청을 `NetworkDisconnectedException`으로 실패
- 모르는/이미 완료된 `RequestId` 응답은 **경고 후 Dispatcher로 발행**(2026-08-31 정정).
  원래는 "경고 후 폐기"였으나, 폐기하면 `SendAsync` + `Messages.Subscribe<T>` 조합이 아무
  신호 없이 죽는다. 짝을 잃은 응답이라는 사실은 경고 로그로 남긴다
- 응답 타입 불일치는 프로토콜 오류로 보고
- `TaskCompletionSource`에 `RunContinuationsAsynchronously` 적용

응답 패킷은 먼저 `RequestManager`가 소비한다. **대기 중인 요청이 있으면 그쪽만 완결되고 Dispatcher로는 발행하지 않는다** — 요청 호출자와 전역 구독자가 같은 결과를 중복 처리하는 것을 막기 위함이다. **대기 중인 요청이 없을 때만** 경고와 함께 Dispatcher로 발행한다(2026-08-31 정정).

### 9.2 서버 Push

방 상태 변경, 다른 플레이어 입장, 채팅처럼 사전 요청과 직접 연결되지 않은 메시지는 `RequestId = 0`으로 보내고 Dispatcher로 발행한다.

오류 응답 payload는 공통 모델을 사용한다.

```csharp
public sealed record ErrorResponse(
    string Code,
    string Message,
    bool Retryable) : INetworkMessage;
```

사용자에게 보여줄 최종 문구는 서버 문자열을 그대로 출력하기보다 클라이언트가 `Code`를 현지화된 문구로 매핑한다.

---

## 10. 스레딩 모델

### 10.1 백그라운드 영역

- socket connect/read/write
- frame 조립과 기본 header 검증
- binary payload decode와 프레임 검증
- main-thread queue enqueue

### 10.2 Unity 메인 스레드 영역

- 연결 상태 이벤트 발행
- request task 완료를 queue에서 반영
- `MessageDispatcher.Publish`
- 게임 상태 변경
- UI 및 모든 Unity API 접근

receive loop는 `ConcurrentQueue<InboundEvent>`에 다음 이벤트만 넣는다.

```csharp
internal abstract record InboundEvent;
internal sealed record MessageReceived(PacketEnvelope Packet) : InboundEvent;
internal sealed record TransportClosed(DisconnectInfo Info) : InboundEvent;
internal sealed record TransportFaulted(NetworkError Error) : InboundEvent;
```

연결 완료도 가능한 한 동일 queue를 통과시켜 상태 이벤트의 실행 스레드를 일관되게 유지한다.

메인 스레드 queue에 상한을 둔다. 상한 초과는 조용히 메시지를 버리지 말고 다음 중 하나로 처리한다.

- 비필수 갱신 메시지는 최신 값만 남기는 coalescing 정책
- 일반 메시지는 overload 오류 기록 후 연결 종료

메시지별 폐기 정책이 정의되기 전에는 안전하게 연결 종료를 기본값으로 한다.

---

## 11. 연결 상태와 생명주기

```csharp
public enum NetworkConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Disconnecting,
    Reconnecting,
    Faulted,
}
```

정상 전이:

```text
Disconnected → Connecting → Connected
Connecting   → Faulted → Disconnected
Connected    → Disconnecting → Disconnected
Connected    → Reconnecting → Connected
Reconnecting → Faulted → Disconnected
```

규칙:

- `ConnectAsync` 중복 호출은 하나를 공유하거나 명시적으로 거절한다. 초기 구현은 거절을 권장한다.
- 한 연결 시도마다 새로운 `TcpClient`와 연결 generation ID를 생성한다.
- `DisconnectAsync`는 여러 번 호출해도 안전한 idempotent API로 만든다.
- EOF(`ReadAsync == 0`)는 원격 정상/비정상 여부와 무관하게 연결 종료로 처리한다.
- 앱 종료 시 `GameInstance → AppServices.Dispose → NetworkClient.DisposeAsync` 순서로 정리한다.
- Unity의 동기 `OnDestroy`에서 비동기 완료를 무한 대기하지 않는다. cancellation 후 소켓을 닫아 I/O를 깨우고 자원을 즉시 해제할 수 있어야 한다.

`AppServices`에는 다음 서비스가 추가되어야 한다.

```text
AppServices
├─ INetworkClient Network
└─ Feature Services
```

`NetworkClient`는 씬이 아니라 `GameInstance`와 같은 앱 수명을 갖는다. 씬 전용 서비스와 UI 구독은 씬 종료 때 해제한다.

### 11.1 Heartbeat

> **구현됨 (2026-08-31).** `Ping`(1) / `Pong`(2) 패킷과 `HeartbeatOptions`(기본 5초 간격,
> 15초 timeout). `TcpNetworkClient.TickHeartbeat`가 `Pump`에서 돌고, 실패는 메인 스레드에서
> `NetworkErrorKind.HeartbeatTimeout`으로 연결을 끊는다. 계약은 `PACKET_SPEC.md` §1.6.
> **서버가 1/2를 처리하기 전까지는 꺼져 있다**(에코 서버는 Ping을 그대로 되돌려 보내
> 응답 타입 불일치가 된다) — `ProjectConfig`에서 간격을 5초로 올리면 켜진다.

연결 성공 후 애플리케이션 heartbeat를 사용한다.

- 클라이언트가 일정 간격으로 heartbeat request 전송
- 서버가 마지막 정상 패킷/heartbeat 시각 갱신
- 지정 시간 동안 응답이 없으면 연결 장애로 판단
- heartbeat는 Unity `Time.timeScale`의 영향을 받지 않는 실제 시간 사용

OS TCP keepalive는 보조 수단이며 빠른 장애 탐지의 유일한 수단으로 사용하지 않는다.

### 11.2 재접속

1차 구현에서는 자동 재접속보다 다음 정책을 먼저 완성한다.

1. 연결 끊김을 한 번만 알림
2. pending request 전체 실패
3. 기능 서비스를 offline 상태로 전환
4. UI에 재시도 또는 메인 메뉴 이동 제공
5. 사용자가 재시도하면 새 소켓으로 연결

자동 재접속을 추가할 경우 exponential backoff + jitter, 최대 횟수, 인증 토큰 갱신, 방 재입장 정책을 별도로 정의한다. 이전 소켓과 receive loop는 절대 재사용하지 않는다.

---

## 12. 오류 모델과 로깅

오류를 UI 문자열이나 `SocketException` 원본으로 상위에 노출하지 않는다.

```csharp
public enum NetworkErrorKind
{
    DnsFailure,
    ConnectTimeout,
    ConnectionRefused,
    RemoteClosed,
    SendFailure,
    ReceiveFailure,
    ProtocolViolation,
    SerializationFailure,
    RequestTimeout,
    Cancelled,
}
```

로그에 포함할 값:

- connection generation
- endpoint (민감 정보 제외)
- connection state transition
- message ID와 이름
- request ID, sequence
- payload byte length
- 처리 시간 및 timeout
- disconnect reason

로그에 포함하지 않을 값:

- access/refresh token
- 비밀번호
- 개인 채팅 원문
- 전체 개인정보 payload

개발 빌드에서도 payload 전체 출력은 메시지별 opt-in으로 제한한다.

---

## 13. 보안

인터넷 또는 신뢰할 수 없는 네트워크에서 사용한다면 평문 TCP가 아닌 TLS를 적용해야 한다. Unity/C#에서는 `NetworkStream` 위에 `SslStream`을 구성할 수 있다. 인증 토큰은 TLS 적용 전에는 전송하지 않는다.

필수 방어:

- header와 payload 크기 검증
- 허용된 protocol version 검증
- 역직렬화 깊이/크기 제한
- 잘못된 패킷 반복 시 연결 종료
- 서버에서 모든 게임 명령과 권한 재검증
- 클라이언트가 보낸 위치, 재화, 승패 결과를 신뢰하지 않음
- 인증 완료 전 허용 메시지 ID whitelist

`Magic`과 `Sequence`는 암호학적 보안 기능이 아니다. 변조 방지는 TLS와 서버 검증이 담당한다.

---

## 14. 권장 디렉터리 구조

현재 프로젝트 구조에 맞춘 권장 배치는 다음과 같다.

```text
Client/Assets/Game/
├─ Core/
│  └─ Contracts/
│     └─ Network/
│        ├─ INetworkClient.cs
│        ├─ IMessageDispatcher.cs
│        ├─ INetworkMessage.cs
│        ├─ NetworkConnectionState.cs
│        └─ NetworkError.cs
│
├─ Infrastructure/
│  └─ Network/
│     ├─ TCP/
│     │  ├─ TcpTransport.cs
│     │  ├─ TcpNetworkClient.cs
│     │  ├─ ConnectionStateMachine.cs
│     │  └─ MainThreadMessageQueue.cs
│     ├─ Protocol/
│     │  ├─ PacketCodec.cs
│     │  ├─ PacketModels.cs
│     │  └─ MessageSerialization.cs
│     ├─ Payloads/
│     │  ├─ IPayloadCodec.cs
│     │  ├─ ExamplePayload.cs
│     │  └─ ExamplePayloadCodec.cs
│     ├─ Dispatching/
│     │  ├─ MessageDispatcher.cs
│     │  ├─ Subscription.cs
│     │  └─ CompositeSubscription.cs
│     └─ Requests/
│        └─ NetworkRequestManager.cs
│
├─ Features/
│  ├─ Authentication/NetworkMessages/
│  ├─ Lobby/NetworkMessages/
│  └─ Room/NetworkMessages/
│
└─ App/Runtime/Bootstrap/
   ├─ AppCompositionRoot.cs
   ├─ AppServices.cs
   └─ GameInstance.cs
```

`Core` 계약은 `TcpClient`, `Socket`, binary codec 구현을 참조하지 않는다. 현재 공통 wire DTO와 codec은 `Infrastructure/Network/Payloads`에 함께 배치하되 파일을 분리한다. 기능별로 분리할 때도 DTO가 서버 계약과 일치하는 wire 타입임을 명확히 하고, 대응 codec과 같은 기능 디렉터리에서 관리한다.

서버에도 대응되는 구조가 필요하다.

```text
Server/
├─ ServerCore/
│  ├─ SendBuffer / SendQueue
│  ├─ ReceiveAccumulator
│  ├─ PacketHeader / PacketCodec
│  └─ Session send + partial-send 처리
└─ Server/
   ├─ MessageRegistry
   ├─ PacketDispatcher
   └─ 기능별 PacketHandler
```

---

## 15. 기능 계층 사용 예시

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

UI는 가능하면 기능 서비스의 의미 있는 메서드를 호출한다. 네트워크 실패를 도메인 결과로 변환하는 책임도 기능 서비스에 둔다.

---

## 16. 테스트 전략

### 16.1 PacketDecoder 단위 테스트

필수 케이스:

- 헤더가 1바이트씩 들어오는 경우
- payload가 여러 read에 나뉘는 경우
- 여러 프레임이 한 read에 합쳐지는 경우
- 한 프레임의 끝과 다음 프레임 일부가 같이 들어오는 경우
- payload 길이 0
- 잘못된 magic/version
- payload 제한 초과
- 알 수 없는 flags/message ID
- payload 길이와 binary 필드 손상

### 16.2 Dispatcher 단위 테스트

- 타입별 handler 호출
- 구독 해제 후 미호출
- dispatch 도중 구독 해제
- handler 하나가 예외를 던져도 다음 handler 호출
- 동일 타입 다중 구독
- main-thread pump 이전에는 handler 미호출

### 16.3 RequestManager 단위 테스트

- request/response 정상 매칭
- out-of-order response
- timeout과 cancellation
- 연결 종료 시 pending 전체 실패
- 알 수 없는 request ID
- 잘못된 response type
- request ID overflow 시 0 회피

### 16.4 통합 테스트

- 로컬 C++ 서버 연결/해제
- 강제 서버 종료
- 연결 직후 종료
- 큰 메시지와 연속 다중 메시지
- 서버가 의도적으로 1~N 바이트씩 잘라 송신
- 클라이언트 송신 중 서버 종료
- scene 전환 중 push 수신
- Play Mode 종료 시 task/socket 잔존 여부

프로토콜 호환 테스트에서는 동일한 golden byte frame을 C++과 C# 양쪽에서 encode/decode하여 header byte 배열이 정확히 일치하는지 검사한다.

---

## 17. 구현 순서

### Phase 1: 프로토콜 기반

1. C++/C# 공통 header 규격과 message ID 확정
2. 양쪽 endian encode/decode 및 golden test
3. 누적 receive buffer와 frame decoder 구현
4. 최대 크기 및 오류 정책 구현

### Phase 2: 송수신 Transport

1. 서버 partial send를 처리하는 send queue 구현
2. Unity `TcpTransport` connect/send/receive/disconnect 구현
3. cancellation, timeout, 단일 writer 구현
4. 로컬 echo/heartbeat 통합 테스트

### Phase 3: Dispatcher와 요청/응답

1. `MessageRegistry`와 binary serializer 구현
2. main-thread queue와 `Pump` 구현
3. typed `MessageDispatcher` 구현
4. `RequestManager` 구현

### Phase 4: 앱 통합

1. `AppCompositionRoot`에서 네트워크 계층 조립
2. `AppServices`와 `GameInstance.Update/Dispose` 연결
3. 실제 기능 service 하나를 첫 vertical slice로 구현
4. UI가 기능 서비스 이벤트를 소비하도록 연결

### Phase 5: 운영 안정성

1. heartbeat와 timeout
2. 구조화된 로그와 지표
3. 재접속 정책
4. TLS
5. 필요 시 binary serializer 전환

첫 완료 기준은 다음과 같다.

> Unity 클라이언트가 로컬 C++ 서버에 연결하고, framed login/echo 요청을 전송한 뒤, 서버가 의도적으로 분할 전송한 응답을 복원하고, 메인 스레드의 기능 서비스 이벤트를 통해 UI를 갱신하며, 종료 후 socket/task/subscription이 남지 않는다.

---

## 18. 구현 전 확정해야 할 계약

다음 항목은 구현 전에 클라이언트와 서버 담당자가 함께 결정해야 한다.

- payload 필드 순서, 타입 크기와 엔디언
- protocol version 호환 정책
- 실제 message ID 목록과 생성/관리 방식
- endpoint, 개발/스테이징/운영 환경 설정 위치
- 인증 handshake와 token 갱신 방식
- heartbeat 주기와 timeout
- 최대 payload 및 queue 크기
- TLS 적용 시점과 인증서 검증 정책
- reconnect 및 방 재입장 정책
- 서버 push 메시지의 순서/중복 허용 여부

이 계약이 확정되기 전에도 Transport, PacketDecoder, Dispatcher는 인터페이스와 테스트 더블부터 구현할 수 있다. 다만 클라이언트만 프레임 규격을 구현해서는 현재 서버와 통신할 수 없으므로, Phase 1과 Phase 2의 서버 변경을 반드시 같은 작업 범위로 잡아야 한다.
