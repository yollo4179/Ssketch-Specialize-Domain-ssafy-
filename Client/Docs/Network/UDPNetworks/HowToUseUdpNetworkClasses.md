# UDP 네트워크 모듈 사용 명세

## 1. 생성과 보관

UDP 클라이언트는 feature/UI에서 직접 생성하지 않는다. 앱 수명 composition root에서 한 번 만들고 씬 전환과 무관하게 보관한다.

```csharp
// 일반 인터넷 경로에서는 fragmentation을 피하도록 1,200 byte frame을 권장한다.
NetworkLimits udpLimits = new NetworkLimits(
    maxPayloadSize: 1200 - PacketHeader.Size,
    maxBufferedBytes: 1200);

IUdpNetworkClient udp = NetworkClientFactory.CreateUdp(udpLimits);
await udp.ConnectAsync(new NetworkEndpoint("game.example.com", 31001));
```

`ConnectAsync`는 원격 endpoint를 고정하고 receive loop를 시작한다. TCP handshake처럼 상대 서버의 생존이나 인증 성공을 보장하지 않는다. 서버가 UDP session 등록 token을 요구하면 TCP 로그인 결과로 받은 token을 서버 명세에 따라 먼저 보내야 한다.

## 2. 메시지 등록

UDP도 `PacketId`, `INetworkMessage` DTO, `IPayloadCodec<T>`를 사용한다. 새 메시지는 서버의 packet identifier와 같은 번호로 `PacketModels.cs`에 추가하고 `MessageRegistry.CreateDefault()`에 codec과 허용 transport를 등록한다.

```csharp
.Register(PacketId.PlayerSnapshot, new PlayerSnapshotCodec(), NetworkMessageTransport.Udp)
```

TCP와 UDP 양쪽에서 실제로 지원하는 메시지만 `NetworkMessageTransport.All`로 등록한다. 클라이언트는 송신 직전 메시지 타입을, 수신 직전 Packet ID를 기준으로 현재 transport가 허용되어 있는지 검사한다.

메시지를 설계할 때 다음을 함께 문서화한다.

- UDP를 쓰는 이유와 유실 허용 여부
- 최신 값이 이전 값을 대체하는지
- sequence 생성 주체와 오래된/중복 packet 폐기 규칙
- 최대 payload 크기와 send 주기
- 서버 권위 검증 및 rate limit
- 신뢰성 필요 시 TCP fallback 또는 별도 ack 규칙

현재 registry의 로그인/방 메시지는 TCP 계약을 위해 `NetworkMessageTransport.Tcp`로 등록되어 있다. 서버 UDP handler가 명시적으로 지원하는 ID만 `Udp` 허용 목록에 추가한다.

## 3. 송신

```csharp
await udp.SendAsync(snapshot, cancellationToken);
```

`SendAsync` 완료는 로컬 socket이 datagram을 운영체제에 넘겼다는 뜻이다. 서버 수신·처리·순서를 보장하지 않는다. 프레임마다 무조건 보내지 말고 기능별 고정 주기와 변화 임계값을 둔다. 하나의 큰 snapshot보다 MTU 안의 최신 snapshot을 선호한다.

UDP facade는 의도적으로 `RequestAsync`를 제공하지 않는다. 반드시 응답을 받아야 하는 명령은 TCP `INetworkClient.RequestAsync`를 사용한다.

## 4. 수신과 메인 스레드

```csharp
private IDisposable _subscription;

void OnEnable()
{
    _subscription = udp.Messages.Subscribe<PlayerSnapshot>(this, OnSnapshot);
}

void OnDisable()
{
    _subscription?.Dispose();
    _subscription = null;
}

void Update()
{
    udp.Pump();
}
```

receive loop는 background thread에서 datagram을 검증해 queue에 넣는다. 실제 역직렬화와 handler 호출은 `Pump()` 스레드에서 일어나므로 `Pump()`는 앱의 Unity main-thread update 지점에서 매 frame 정확히 한 번 호출한다. TCP와 UDP를 함께 쓰면 둘 다 pump해야 한다.

오래된 snapshot과 중복 packet을 버리는 책임은 해당 feature handler에 있다. `sequence`가 크다는 단순 비교는 wrap-around에서 틀릴 수 있으므로 기능 공통 sequence 비교 helper를 마련한 뒤 사용한다.

## 5. 종료과 오류

```csharp
await udp.DisconnectAsync(DisconnectReason.UserRequested);
await udp.DisposeAsync();
```

`Faulted`와 `StateChanged`도 `Pump()`에서 전달된다. UDP에는 정상적인 remote close 신호가 없으므로 서버 무응답은 자동 감지되지 않는다. 기능상 필요하면 마지막 유효 snapshot 시각을 기준으로 stale 상태를 표시하고, 재등록 또는 TCP 제어 채널을 통한 endpoint 재협상을 수행한다.

## 6. 금지 사항 체크리스트

- [ ] UI/feature가 `UdpClient`, `UdpTransport`, `UdpPacketDecoder`를 직접 참조하지 않는가?
- [ ] 중요 명령을 UDP send 성공만으로 완료 처리하지 않는가?
- [ ] 한 datagram에 둘 이상의 packet frame을 넣지 않는가?
- [ ] datagram을 다음 datagram과 이어 붙이지 않는가?
- [ ] 기본 frame 크기를 1,200바이트 이내로 제한했는가?
- [ ] 매 frame의 무제한 송신 대신 rate limit이 있는가?
- [ ] 오래된 packet, 중복, wrap-around 정책이 있는가?
- [ ] UDP session 인증과 재바인딩 정책이 서버 명세와 합의됐는가?
- [ ] 구독을 scene/object 수명에 맞춰 해제하는가?
- [ ] main thread에서 TCP와 UDP `Pump()`를 모두 호출하는가?
