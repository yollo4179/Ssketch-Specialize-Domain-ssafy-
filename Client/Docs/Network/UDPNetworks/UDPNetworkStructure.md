# Unity 클라이언트 RAW UDP 네트워크 구조 설계

## 1. 목적과 범위

이 문서는 기존 TCP 모듈의 wire 규격과 계층 분리 원칙을 유지하면서, 지연에 민감하고 일부 유실을 허용할 수 있는 메시지를 UDP로 송수신하는 구조를 정의한다. 구현 위치는 `Infrastructure/Network/UDP`이며 Photon, Unity Transport, NGO와 무관한 `System.Net.Sockets.UdpClient` 기반 RAW UDP이다.

UDP는 TCP의 대체물이 아니다. 로그인, 방 생성, 결제성 명령처럼 반드시 한 번 처리되어야 하는 데이터는 TCP를 사용한다. 위치·시선·입력 snapshot처럼 최신 값이 이전 값을 대체하고 일부 유실이 허용되는 데이터만 UDP 후보이다.

## 2. TCP 설계에서 그대로 유지하는 원칙

- Transport는 datagram byte 송수신만 담당한다.
- 8바이트 `PacketHeader`, Little Endian, `PacketId`, `sequence`, payload codec을 공유한다.
- DTO와 codec은 `MessageRegistry`에 명시적으로 등록한다.
- receive loop에서는 Unity API와 feature/UI 코드를 호출하지 않는다.
- 수신 결과는 `MainThreadMessageQueue`에 넣고 `Pump()`에서 역직렬화·발행한다.
- feature와 UI는 socket, transport, encoder/decoder를 직접 생성하거나 참조하지 않는다.
- 크기 제한, 미등록 ID 제한, queue 상한, 예외 정규화 원칙을 유지한다.
- 생성은 composition root의 `NetworkClientFactory.CreateUdp()`로 제한한다.

## 3. TCP와 달라지는 전송 의미

| 항목 | TCP | UDP |
|---|---|---|
| 경계 | byte stream, 패킷 경계 없음 | datagram 경계 보존 |
| decoder | 분할·병합된 byte를 누적 | datagram 하나를 즉시 정확히 한 frame으로 검증 |
| 전달 | 연결 생존 중 순서·재전송 보장 | 유실·중복·순서 역전 가능 |
| Connect | 원격과 handshake | OS에 기본 원격 피어를 지정하고 다른 송신자를 필터링 |
| 장애 감지 | close/heartbeat 가능 | send 성공만으로 원격 생존을 알 수 없음 |
| 요청/응답 | `RequestAsync` 제공 | 기본 공개 계약에서 제공하지 않음 |

UDP datagram은 반드시 packet frame 하나만 담는다. header의 `size`가 실제 datagram 길이와 다르거나, header보다 짧거나, 제한보다 큰 payload이면 해당 datagram은 프로토콜 위반이다. 잘린 datagram을 다음 datagram과 합치거나 한 datagram 안의 여러 frame을 나누지 않는다.

## 4. Wire 규격

TCP와 같은 `PACKET_SPEC.md` header를 쓴다.

| Offset | 크기 | 타입 | 의미 |
|---:|---:|---|---|
| 0 | 2 | `uint16 LE` | header 포함 datagram 전체 크기 |
| 2 | 2 | `uint16 LE` | `PacketId` |
| 4 | 4 | `uint32 LE` | sequence |
| 8 | N | bytes | payload codec 결과 |

IP fragmentation은 일부 조각만 유실되어도 datagram 전체가 폐기되므로 애플리케이션 datagram은 기본적으로 1,200바이트 이하를 권장한다. wire의 `uint16` 상한과 실제 네트워크에서 안전한 크기는 다르다. 구현은 UDP 절대 상한 65,507바이트를 거부하며, 서비스별 `NetworkLimits`는 더 작게 설정해야 한다.

UDP의 `sequence`는 TCP 요청/응답 상관관계가 아니라, 기능별 최신성 판단·중복 제거를 위해 사용할 수 있다. 비교 시 `uint32` wrap-around를 고려하고, 전역 순서를 가정하지 않는다. sequence 정책은 각 UDP payload 명세에 따로 기록한다.

## 5. 구성 요소와 책임

```text
Feature / UI
    ↓ IUdpNetworkClient.SendAsync / Messages.Subscribe
UdpNetworkClient
    ↓ 기존 message pipeline 위임
MessageRegistry / BinaryMessageSerializer / MessageDispatcher
PacketEncoder / UdpPacketDecoder
MainThreadMessageQueue
UdpTransport
    ↓ connected UdpClient
UDP Server
```

- `IUdpNetworkClient`: feature가 보는 최소 계약. 연결, 단방향 send, 구독, pump만 노출한다.
- `UdpNetworkClient`: UDP 공개 facade. 검증된 공통 message pipeline을 재사용한다.
- `UdpTransport`: DNS 해석, 원격 피어 고정, datagram send/receive, 수명 종료를 담당한다.
- `UdpPacketDecoder`: datagram 경계와 header size의 정확한 일치를 검증한다.
- `NetworkClientFactory.CreateUdp`: 공통 registry, serializer, dispatcher, queue를 올바르게 조립한다.

공통 pipeline 내부 구현은 현재 `TcpNetworkClient`를 재사용하지만 UDP 공개 API에는 TCP의 `RequestAsync`와 heartbeat를 노출하지 않는다. 이는 코드 중복 없이 동일한 main-thread dispatch·오류·debug 정책을 유지하기 위한 내부 구성 세부사항이다.

## 6. 연결과 수명

1. 앱 composition root에서 UDP 인스턴스를 한 번 생성한다.
2. TCP 인증 후 서버가 알려준 UDP endpoint와 session token이 있다면 UDP용 등록 payload로 서버에 피어를 등록한다.
3. `ConnectAsync`는 DNS를 timeout 안에 해석하고 connected UDP socket을 만든 뒤 receive loop를 시작한다.
4. 매 frame `Pump()`를 호출한다.
5. 로그아웃·앱 종료 시 `DisconnectAsync` 또는 `DisposeAsync`를 호출한다.

현재 구현은 transport와 message pipeline까지만 제공한다. UDP session 등록/재바인딩 payload는 서버 계약 확정 후 `PacketId`, DTO, codec에 함께 추가해야 한다. `ConnectAsync` 성공은 서버가 존재하거나 UDP session이 인증됐다는 뜻이 아니다.

## 7. 오류와 보안

- 잘못된 datagram은 `ProtocolViolation`으로 연결 facade를 fault 처리한다.
- socket send/receive 오류는 `SendFailure`/`ReceiveFailure`로 정규화한다.
- connected UDP socket은 지정 원격 endpoint 외 datagram을 OS 수준에서 걸러 주지만, 발신자 인증·암호화를 제공하지 않는다.
- 인터넷 환경에서는 session token, nonce/replay 방지, 메시지 인증 또는 DTLS 등 서버와 합의한 보호가 필요하다.
- UDP에는 remote close가 없으므로 기능에서 필요하면 별도의 activity timeout을 정의한다. TCP heartbeat를 UDP 생존 판정에 그대로 재사용하지 않는다.
- 신뢰성이 필요한 중요 이벤트를 UDP 재전송으로 임의 구현하지 않는다. 필요한 경우 명시적인 ack/window/중복 제거 프로토콜을 별도 설계하거나 TCP를 사용한다.

## 8. 테스트 기준

- datagram 하나가 packet 하나로 복원된다.
- header 미만 datagram을 거부한다.
- header size와 실제 길이가 다르면 거부한다.
- 두 frame을 합친 datagram을 거부한다.
- payload 제한을 초과하면 거부한다.
- loopback 통합 테스트에서 send/receive와 disconnect가 교착 없이 끝난다.
- handler와 상태/fault 이벤트가 `Pump()` 호출 스레드에서만 실행된다.

현재 `UdpPacketDecoderTests`가 앞의 다섯 경계 조건을 고정한다.
