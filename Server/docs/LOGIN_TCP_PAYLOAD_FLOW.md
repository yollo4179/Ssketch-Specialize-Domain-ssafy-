# 로그인 TCP 패킷 페이로드 흐름

이 문서는 TCP 패킷 헤더를 제외하고 로그인 요청과 응답의 페이로드가 클라이언트와 서버 클래스 사이에서 이동하는 구조만 나타낸다.

## 로그인 페이로드

```text
C2S LoginRequest payload

+----------------------+--------------------------+
| NicknameByteLength   | NicknameUtf8             |
| uint8                | N bytes                  |
+----------------------+--------------------------+

NicknameByteLength = UTF-8로 인코딩된 닉네임의 바이트 수
NicknameUtf8 최대 크기 = 60 bytes
```

```text
S2C LoginResponse payload

+----------------------+--------------------------+
| Result               | PlayerIdentifier         |
| uint16               | uint64                   |
+----------------------+--------------------------+

Result = 로그인 처리 결과
PlayerIdentifier = 로그인 성공 후 클라이언트가 사용할 PlayerId
```

`SessionId`는 TCP 연결 직후 서버 내부에서 발급하는 연결 식별자다. 로그인 요청 및 응답 페이로드에는 포함하지 않는다.

## 현재 구현된 이동 구조

```mermaid
sequenceDiagram
    participant UI as Unity Login UI
    participant NC as TcpNetworkClient
    participant Serializer as BinaryMessageSerializer
    participant Codec as LoginRequestCodec
    participant Transport as NetworkTransport
    participant Session as ClientSession
    participant SM as SessionManager

    Transport->>Session: TCP 연결
    Session->>SM: ClientSession 등록
    SM-->>Session: SessionId 발급

    Note over UI,NC: 로그인 UI 호출은 아직 연결되지 않음
    UI-->>NC: LoginRequest(nickname)
    NC->>Serializer: LoginRequest 직렬화 요청
    Serializer->>Codec: nickname 인코딩
    Codec-->>Serializer: [NicknameByteLength][NicknameUtf8]
    Serializer-->>NC: LoginRequest payload
    NC->>Transport: payload 전송
    Transport->>Session: LoginRequest payload 수신

    Note over Session: 현재 OnRecvPacket은 로그인 처리 없이 받은 데이터를 그대로 전송
    Session-->>Transport: 현재 Echo
```

## 로그인 처리 연결 후 구조

```mermaid
flowchart LR
    subgraph Unity[Unity Client]
        UI[Login UI]
        Request[LoginRequest]
        RequestCodec[LoginRequestCodec]
        Client[NetworkClient]
        ResponseCodec[LoginResponseCodec]
        LoginState[현재 PlayerId 저장]

        UI -->|nickname| Request
        Request --> RequestCodec
        RequestCodec -->|NicknameByteLength + NicknameUtf8| Client
        Client --> ResponseCodec
        ResponseCodec -->|Result + PlayerIdentifier| LoginState
    end

    subgraph Server[Game Server]
        ClientSession[ClientSession]
        PacketHandler[PacketHandler]
        LoginHandler[LoginHandler]
        Player[Player]

        ClientSession --> PacketHandler
        PacketHandler --> LoginHandler
        LoginHandler -->|닉네임 검증 및 설정| Player
        Player -->|PlayerId| LoginHandler
        LoginHandler -->|Result + PlayerIdentifier| ClientSession
    end

    Client -->|LoginRequest payload| ClientSession
    ClientSession -->|LoginResponse payload| Client
```

## 클래스별 책임

| 구간 | 클래스 | 책임 |
|---|---|---|
| Unity 요청 생성 | `LoginRequest` | 닉네임 보유 |
| Unity 요청 직렬화 | `LoginRequestCodec` | 닉네임을 길이와 UTF-8 바이트로 변환 |
| Unity 송수신 | `TcpNetworkClient`, `NetworkTransport` | 직렬화된 페이로드 송수신 |
| 서버 연결 관리 | `ClientSession`, `SessionManager` | 연결 수명과 서버 내부 SessionId 관리 |
| 서버 로그인 분기 | `PacketHandler` | 로그인 요청을 로그인 처리기로 전달할 예정 |
| 서버 로그인 처리 | `LoginHandler` | 닉네임 검증, Player 생성 및 응답 생성 예정 |
| Unity 응답 역직렬화 | `LoginResponseCodec` | 결과 코드와 PlayerId 복원 |
| Unity 로그인 상태 | 로그인 상태 관리 클래스 | 로그인 성공 후 PlayerId 보관 예정 |

## 현재 구현 상태

```text
구현됨
  - TCP 연결
  - 연결 시 서버 내부 SessionId 발급
  - Unity LoginRequest/LoginResponse DTO
  - Unity 로그인 페이로드 코덱
  - 서버 로그인 패킷 페이로드 구조 정의

미연결
  - Unity 로그인 UI에서 LoginRequest 전송
  - 서버 PacketHandler 및 LoginHandler
  - 닉네임 검증 후 Player 생성
  - LoginResponse 생성 및 전송
  - Unity의 PlayerId 저장 및 화면 전환
```
