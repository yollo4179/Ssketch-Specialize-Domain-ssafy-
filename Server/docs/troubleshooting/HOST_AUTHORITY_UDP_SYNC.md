# 호스트 권위 UDP 동기화 중단 진단

- 작성일: 2026-09-08
- 대상: Windows Unity 클라이언트, C++ IOCP 서버, 호스트 권위 패킷 `3101~3104`, `9111~9114`

## 증상

다음 증상이 동시에 발생하면 로컬 이동 자체보다 UDP 송수신 경로를 먼저 확인한다.

- 게스트 화면에서 호스트가 공중에 뜬 위치에 멈춘다.
- 호스트 화면에서 게스트가 움직이지 않는다.
- TCP 재접속이나 서버 재시작 뒤에도 기존 클라이언트의 원격 캐릭터만 계속 멈춰 있다.
- 점프나 이동을 오래 반복한 뒤 양쪽 원격 상태가 더 이상 갱신되지 않는다.

## 확인된 원인

Windows의 연결형 UDP 소켓은 대상 포트가 닫혀 있을 때 ICMP Port Unreachable을 받으면
다음 `ReceiveAsync`에 `WSAECONNRESET(10054)`을 전달할 수 있다. 기존 Unity 클라이언트는 이를
영구 수신 실패로 처리해 receive loop를 종료했다. TCP가 다시 연결되거나 서버가 같은 포트로
재시작해도 이미 끝난 UDP receive loop는 살아나지 않았으므로, 자신의 캐릭터는 로컬에서
움직여도 상대 캐릭터의 `3104`가 멈췄다.

클라이언트는 이제 Windows `SIO_UDP_CONNRESET`을 끄고, 런타임이 계속 10054 또는
`ConnectionRefused`를 전달하더라도 해당 datagram만 유실된 것으로 처리한다. 서버가 같은
주소와 포트로 돌아오면 기존 UDP 소켓에서 다음 입력·스냅샷 송수신을 자동 재개한다.

> 이 수정 전 빌드에서 receive loop가 이미 종료됐다면 서버만 재시작해도 복구되지 않는다.
> 수정된 클라이언트로 다시 실행해야 하며, 이후의 짧은 서버 재시작부터 자동 복구된다.

## 서버 로그 위치

서버 프로세스의 작업 디렉터리를 기준으로 다음 파일을 확인한다.

- `Utils/logs/host-authority.log`: 호스트 권위 UDP 전용 진단 로그
- `Utils/logs/server.log`: 위 로그가 함께 복제되는 중앙 로그
- 서버 콘솔: 동일 이벤트를 실시간 출력

PowerShell에서 전용 로그를 실시간 확인하는 예시는 다음과 같다.

```powershell
Get-Content -LiteralPath '.\Utils\logs\host-authority.log' -Wait -Tail 100
```

저장소 루트에서 `Server/Binary/Release/Server.exe`를 실행했다면 실제 로그가 생성된 작업
디렉터리를 먼저 확인한다. 현재 서버는 상대 경로 `Utils/logs`를 사용한다.

## 주요 이벤트 해석

| 이벤트 | 의미 | 우선 확인 대상 |
|---|---|---|
| `host_input_stream_silent` | 유효한 게스트 `3101` 입력이 3초 이상 없음 | 게스트 UDP send, 서버 주소·포트, 클라이언트 receive/send loop |
| `host_snapshot_stream_silent` | 유효한 호스트 `3103` snapshot이 3초 이상 없음 | 호스트 `HostWorldRunner`, 호스트 UDP send, 권위 epoch |
| 두 `*_stream_silent` 동시 발생 | 입력과 snapshot이 모두 서버에 도착하지 않음 | 서버 UDP 소켓/IOCP 또는 양쪽 클라이언트의 UDP 수명 |
| `host_snapshot_stalled` | 인게임에서 10초간 유효한 snapshot이 없어 권위 세션 종료 | 직전 snapshot 거부 로그, 호스트 프로세스·Runner |
| `*_binding_rejected` | UDP endpoint와 TCP Session/Player 연결이 맞지 않음 | TCP 재접속 뒤 UDP 바인딩, Player/Entity ID |
| `*_context_rejected` | Room/World/Authority epoch가 현재 방과 다름 | `9103`, `9105` 수신 순서와 이전 epoch 패킷 |
| `*_sequence_rejected` | 중복 또는 오래된 UDP sequence | 클라이언트 sequence 초기화, endpoint 재사용 |
| `*_malformed` | 크기·개수·수치 검증에 실패한 datagram | 클라이언트와 서버 패킷 구조체 버전 |
| `*_relay_failed` | 목적 endpoint가 없거나 서버 UDP 송신 등록 실패 | 대상의 UDP 바인딩과 직전 socket 오류 |
| `udp_receive_*_failed` | 서버 IOCP 수신 완료/등록 실패 | `error_code`, UDP 소켓과 서버 상태 |
| `udp_send_*_failed` | 서버 IOCP 송신 완료/등록 실패 | `error_code`, 목적 endpoint와 네트워크 상태 |

거부·소켓 오류 이벤트는 종류별 최대 1초에 한 번 기록하며 `count`는 누적 발생 횟수다.
입력·snapshot 정지 감지는 첫 유효 패킷 이후 3초부터 시작하고, 계속 조용하면 5초마다
`silence_ms`와 `accepted_count`를 갱신한다.

## 해당 증상에서의 판별 순서

1. 새 서버 바이너리로 재시작하고 `host-authority.log`를 연다.
2. 호스트와 게스트가 같은 방에 들어간 뒤 양쪽에서 10초 이상 이동·점프한다.
3. 게스트 화면의 호스트만 멈추면 `host_snapshot_stream_silent`와 snapshot 거부 이벤트를 본다.
4. 호스트 화면의 게스트만 멈추면 `host_input_stream_silent`와 input 거부 이벤트를 본다.
5. 양쪽 원격 캐릭터가 함께 멈추면 두 silence 이벤트와 `udp_receive_*_failed`를 같은 시각대로 본다.
6. 서버를 3초간 내렸다 같은 UDP 포트로 다시 올린 뒤, 클라이언트를 재시작하지 않고 이동한다.
7. 수정된 클라이언트에서는 다음 `3101/3103`부터 원격 이동이 다시 시작되어야 한다.

로그에 silence가 없는데 화면만 멈추면 서버까지의 UDP는 살아 있는 상태다. 이때는 클라이언트의
`LastSnapshotReceivedAt`, snapshot decode/registry, 원격 캐릭터 spawner와 Animator 경로를
확인한다.

## 완료 기준

- 서버 중단 중 10054가 발생해도 클라이언트 UDP 상태가 `Connected`로 유지된다.
- 같은 포트로 서버가 돌아오면 기존 UDP 소켓에서 송수신이 재개된다.
- 정상 이동 중에는 입력·snapshot silence 이벤트가 발생하지 않는다.
- 동기화가 다시 멈추면 서버 로그만으로 입력, snapshot, 바인딩, context, sequence,
  socket/relay 중 어느 단계에서 끊겼는지 구분할 수 있다.
