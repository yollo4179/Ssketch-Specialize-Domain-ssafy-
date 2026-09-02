# Vivox 클라이언트–C++ 서버 연동 가이드 (2026-09-02)

기준 문서는 저장소 루트의 `SSketch_VoiceChat_Packet_Spec.docx`이며, 클라이언트 MVP는 0x0805/0x0806을 구현한다.

## 현재 클라이언트 구현

| 상태 | 항목 |
|:---:|---|
| O(완료) | `VoiceTokenRequest` 0x0805 등록 및 Codec |
| O(완료) | `VoiceTokenResponse` 0x0806 등록 및 Codec |
| O(완료) | LOGIN/JOIN `VoiceTokenAction` |
| O(완료) | Voice ResultCode 90~95 |
| O(완료) | `requestId` 기반 동시 요청/역순 응답 매칭 |
| O(완료) | `ServerVivoxTokenProvider`와 실제 TCP 토큰 클라이언트 조립 |
| O(완료) | RoomId 기반 `room_{RoomId}` 참가·퇴장 코드 |
| X(미완료) | 실제 C++ 응답을 이용한 Vivox LOGIN/JOIN E2E |

## 중요한 헤더 차이

제공된 DOCX에는 `PacketHeader`가 `size(2) + type(2) + sequence(4)`인 8바이트로 설명되어 있다. 그러나 현재 저장소의 실제 TCP 계약은 `ServerCore/Network/Packet/TCPPacketHeader.h`와 클라이언트 `PacketHeader.Size` 모두 다음 4바이트다.

```text
[size:uint16][packetId:uint16]
```

따라서 클라이언트는 기존 프로젝트와 호환되는 4바이트 헤더를 유지한다. Voice Codec은 공통 헤더를 포함하지 않고 Payload만 처리하며, `PacketEncoder`가 헤더를 붙인다. Voice의 비동기 상관관계는 TCP 헤더 sequence가 아니라 Body의 `requestId`로 처리한다. 서버 구현도 현재 저장소 기준 4바이트 헤더를 사용해야 한다.

## 0x0805 요청 Payload

```text
[requestId:uint32]
[action:uint8]
[requestedExpirationSec:uint32]
[issuerLength:uint16]
[targetUserUriLength:uint16]
[channelUriLength:uint16]
[fromUserUriLength:uint16]
[realmLength:uint16]
[issuer UTF-8]
[targetUserUri UTF-8]
[channelUri UTF-8]
[fromUserUri UTF-8]
[realm UTF-8]
```

- 모든 정수는 Little Endian이다.
- PlayerId와 RoomId는 전송하지 않는다.
- 서버는 Socket → ClientSession → PlayerId/Room 경로로 권한을 판정한다.
- `action=0`은 LOGIN, `action=1`은 JOIN이다.

## 0x0806 응답 Payload

```text
[result:uint16]
[requestId:uint32]
[action:uint8]
[expiresAtUnixSec:uint64]
[tokenLength:uint16]
[token UTF-8]
```

- 성공 시 token은 비어 있으면 안 된다.
- 실패 시 tokenLength는 0이어야 한다.
- 클라이언트는 전체 VAT를 로그로 출력하거나 장기 저장하지 않고 Vivox SDK에 바로 반환한다.

## 서버 준비 후 검증 순서

1. C++ 서버에서 0x0805를 등록하고 가변 길이 합과 전체 Payload 크기를 검증한다.
2. LOGIN 요청에서 Socket의 게임 세션을 기준으로 Vivox 사용자 URI를 생성·바인딩한다.
3. JOIN 요청에서 현재 서버 RoomId에 해당하는 `room_{RoomId}`만 허용한다.
4. 요청의 `requestId`와 `action`을 그대로 0x0806에 복사한다.
5. Unity에서 게임 로그인 후 Console의 `Initializing → LoggingIn → Ready`를 확인한다.
6. 방 입장 후 `JoiningChannel → JoinedChannel`을 확인한다.
7. 방 퇴장 후 기존 채널에서 빠지고 `Ready`로 돌아오는지 확인한다.
8. 서로 다른 두 방을 만들어 다른 방 채널 JOIN 요청이 `VoiceChannelDenied(93)`인지 확인한다.
9. LOGIN/JOIN 요청을 동시에 발생시켜 응답 순서가 바뀌어도 각각 올바른 Task가 완료되는지 확인한다.

## 보안 확인

- Vivox signing key는 C++ 서버 환경 설정에만 둔다.
- 서버는 C2S의 issuer/from/channel 값을 그대로 신뢰하지 않는다.
- JOIN 토큰은 현재 Session의 Room과 채널이 일치할 때만 발급한다.
- 토큰은 짧은 TTL을 사용하며 원문을 로그에 남기지 않는다.
