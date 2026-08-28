# WireCheck — 패킷 Wire 계약 검사

서버 `Server/Server/Packets/*.h`의 구조체와 클라이언트 코덱이 실제로 만들어내는 바이트가
일치하는지 검사한다. 서버가 구조체를 한 필드라도 바꾸면 여기서 먼저 걸린다.

## 실행

```bash
dotnet run --project Client/Tools/WireCheck/WireCheck.csproj
```

모두 통과하면 종료 코드 `0`, 하나라도 어긋나면 `1`이다. CI에 그대로 걸 수 있다.

## 무엇을 검사하나

| 항목 | 내용 |
|---|---|
| 고정 크기 패킷 26종 | 프레임 전체 크기가 서버 `static_assert` 값과 같은지 |
| 인라인 엔트리 | `RoomSummaryPrefix` 14, `PlayerSummaryPrefix` 14 |
| 헤더 바이트 순서 | `RoomListRequest`/seq 1 → `08-00-EA-03-01-00-00-00` (Little Endian) |
| 한글 문자열 | 방 제목 20자(UTF-8 60바이트) 왕복, 21자는 잘라내지 않고 거부 |
| 값 왕복 | `RoomJoinResponse` 전 필드 — 필드 순서가 어긋나면 여기서 깨진다 |
| 스트림 프레이밍 | 헤더 도중에 끊어 붙여도 경계가 유지되는지 (TCP는 경계를 보장하지 않는다) |

## 클라이언트 소스를 복사하지 않는다

`WireCheck.csproj`는 `Assets/Game/` 아래 실제 파일을 `<Compile Include>`로 **링크**한다.
코덱을 고치면 이 검사도 같은 코드를 검사하므로 사본이 낡을 일이 없다.
`UnityEngine`에 의존하는 파일(`NetworkWireLog`, `TcpNetworkClient` 등)은 링크 목록에서 제외한다 —
프로토콜 계층은 순수 C#이라 Unity 없이 그대로 돈다.

## 서버가 패킷을 바꾸면

1. 서버 헤더를 받은 뒤 이 검사를 먼저 돌린다.
2. 깨진 항목의 기대값을 서버 `static_assert` 값으로 고친다.
3. `Assets/Game/Infrastructure/Network/Payloads/LobbyRoomCodecs.cs`의 해당 코덱을 맞춘다.
4. 다시 돌려 전부 통과시킨 뒤 Unity에서 컴파일을 확인한다.

패킷이 새로 추가되면 `Program.cs`에 `Frame("이름", new 메시지(...), 서버_static_assert_크기);`
한 줄을 더한다.

## 관련 문서

- `Server/Server/Packets/CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md` — Wire 계약 원본
- `Server/Server/Packets/LOBBY_ROOM_INTEGRATION_GAP_2026-08-28.md` — 통합 갭 분석과 반영 이력
- `Client/Docs/LOBBY_ROOM_UI_LAYER_REVIEW_2026-08-28.md` — UI 계층 검토
