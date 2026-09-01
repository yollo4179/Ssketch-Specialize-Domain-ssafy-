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
    participant Store as userProfils.json
    participant Profile as UserProfileManager
    participant UI as MainMenuEntryPoint
    participant Login as LoginService
    participant NC as TcpNetworkClient
    participant Session as ClientSession
    participant Handler as ConnectHandler
    participant Players as PlayerManager

    Store-->>Profile: 앱 초기화 때 닉네임 복원
    UI->>Profile: IReadOnlyUserProfile.Nickname 조회
    UI->>Login: LoginAsync(nickname)
    Login->>NC: LoginRequest(900)
    NC->>Session: TCP 프레임 전송
    Session->>Handler: C2SConnectRequestPacket 분기
    Handler->>Players: 닉네임으로 Player 생성
    Players-->>Handler: PlayerId
    Handler-->>Session: S2CConnectResponsePacket(901)
    Session-->>NC: 결과와 PlayerId
    NC-->>Login: LoginResponse
    Login-->>UI: UserSessionManager 갱신 후 LoginResult
```

클라이언트는 이름을 `LoginRequest`와 `LoginResponse`로, 서버는 같은 패킷 ID 900과 901을 `C2SConnectRequestPacket`과 `S2CConnectResponsePacket`으로 부른다.

## 현재 연결 구조

```mermaid
flowchart LR
    subgraph Unity[Unity Client]
        Profile[UserProfileManager]
        UI[MainMenuEntryPoint]
        Request[LoginRequest]
        RequestCodec[LoginRequestCodec]
        Client[TcpNetworkClient]
        ResponseCodec[LoginResponseCodec]
        LoginState[UserSessionManager]

        Profile -->|읽기 전용 nickname| UI
        UI --> Request
        Request --> RequestCodec
        RequestCodec -->|NicknameByteLength + NicknameUtf8| Client
        Client --> ResponseCodec
        ResponseCodec -->|Result + PlayerIdentifier| LoginState
    end

    subgraph Server[Game Server]
        ClientSession[ClientSession]
        PacketHandler[PacketHandler]
        ConnectHandler[ConnectHandler]
        Player[Player]

        ClientSession --> PacketHandler
        PacketHandler --> ConnectHandler
        ConnectHandler -->|닉네임 검증 및 설정| Player
        Player -->|PlayerId| ConnectHandler
        ConnectHandler -->|Result + PlayerIdentifier| ClientSession
    end

    Client -->|LoginRequest payload| ClientSession
    ClientSession -->|LoginResponse payload| Client
```

## 클래스별 책임

| 구간 | 클래스 | 책임 |
|---|---|---|
| Unity 로컬 프로필 | `UserProfileManager` | 앱 루트 JSON에서 닉네임 복원, 변경 검증과 저장 |
| Unity 시작 흐름 | `MainMenuEntryPoint` | 읽기 전용 프로필 닉네임으로 로그인 호출 |
| Unity 요청 생성 | `LoginRequest` | 로그인 시점의 닉네임 보유 |
| Unity 요청 직렬화 | `LoginRequestCodec` | 닉네임을 길이와 UTF-8 바이트로 변환 |
| Unity 송수신 | `TcpNetworkClient`, `NetworkTransport` | 직렬화된 페이로드 송수신 |
| 서버 연결 관리 | `ClientSession`, `SessionManager` | 연결 수명과 서버 내부 SessionId 관리 |
| 서버 로그인 분기 | `PacketHandler` | ID 900 요청을 `ConnectHandler`로 전달 |
| 서버 로그인 처리 | `ConnectHandler` | 닉네임 검증, Player 생성, ID 901 응답 전송 |
| Unity 응답 역직렬화 | `LoginResponseCodec` | 결과 코드와 PlayerId 복원 |
| Unity 로그인 상태 | `UserSessionManager` | 로그인 성공 후 PlayerId와 현재 세션 닉네임 보관 |

## 현재 구현 상태

```text
구현됨
  - 앱 루트 json/userProfils.json에서 로컬 닉네임 복원
  - 시작 화면의 방 생성/방 참가에서 프로필 닉네임 사용
  - Unity LoginRequest/LoginResponse DTO와 코덱
  - LoginService의 요청/응답 및 오류 처리
  - 서버 PacketHandler와 ConnectHandler 연결
  - 닉네임 검증 후 Player 생성과 응답 전송
  - Unity UserSessionManager의 PlayerId 보관

별도 수명
  - 로컬 닉네임은 앱 재실행 후에도 JSON에서 복원
  - PlayerId는 서버 연결마다 새로 발급하며 JSON에 저장하지 않음
```
