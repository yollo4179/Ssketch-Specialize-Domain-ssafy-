# Network Debug UI 사용 방법

## 1. 용도

Network Debug UI는 Unity 클라이언트가 TCP 또는 UDP 서버와 주고받은 패킷을 실행 중에 확인하는 개발용 도구다.

상단의 `TCP`/`UDP` 버튼으로 조회할 transport를 전환한다. 기본값은 TCP이며, 전환은 기록을 삭제하거나 캡처 대상을 바꾸지 않고 현재 목록에 적용되는 필터만 변경한다. TCP와 UDP 기록은 하나의 앱 수명 debug stream에 함께 보관된다.
송신과 수신 기록을 분리해서 보고, 패킷 도메인이나 검색어로 기록을 좁히고, 각 패킷의 상세 payload와
처리 상태를 확인할 수 있다.

이 UI는 **Unity Editor 또는 Development Build에서만** 설치된다. 일반 Release Build에서는
`NetworkDebugUIInstaller`가 UI를 생성하지 않는다.

## 2. 실행 및 열기

1. Network Debug UI가 설치된 씬을 Play한다.
2. 키보드의 `F8`을 누르면 창이 열린다.
3. 다시 `F8`을 누르거나 창의 `Close` 버튼을 누르면 창이 닫힌다.

현재 `NetworkTest` 씬에는 `NetworkDebugUIInstaller`와 Debug UI 프리팹이 연결되어 있다. 다른 씬에서
사용하려면 해당 씬에도 다음과 같이 설치해야 한다.

1. 빈 GameObject를 만든다.
2. `NetworkDebugUIInstaller` 컴포넌트를 추가한다.
3. `Debug UI Prefab`에
   `Assets/Game/UI/NetworkDebug/Prefabs/UI_NetworkDebug.prefab`을 연결한다.

창을 닫아도 패킷 수집은 중단되지 않는다. 같은 씬에서 다시 열면 스트림에 남아 있는 기록을 다시
표시한다.

## 3. 화면 구성

### 방향 탭

- `Receive`: 서버에서 클라이언트로 수신한 패킷
- `Send`: 클라이언트가 서버로 송신한 패킷

방향을 바꾸면 도메인 필터는 자동으로 `All`로 초기화된다.

### 도메인 탭

현재 방향의 기록을 기능 영역별로 필터링한다.

- `All`: 현재 방향의 모든 기록
- `Authentication`: 로그인 요청 및 응답
- `Lobby`: 방 목록 요청 및 응답
- `Room`: 방 생성·입장·퇴장, 게임 준비·시작, 강퇴, 방장 변경, 스킨 변경 관련 패킷
- `Unknown`: 아직 별도 도메인으로 분류되지 않은 패킷

`PlayerMovement`, `Combat`, `Drawing`, `Voting`, `GameFlow`, `System` 탭도 표시되지만, 현재
분류 코드에는 해당 도메인으로 매핑된 패킷이 없다. 매핑되지 않은 패킷은 `Unknown`에서 확인한다.

### 패킷 목록

각 행에는 다음 정보가 표시된다.

```text
[시각] [TCP|UDP] [도메인] PacketId (ID: 숫자 ID, Seq: sequence, payload 크기) [상태]
Payload: payload 요약
```

최신 기록을 포함하여, 현재 필터와 검색 조건에 맞는 기록을 한 번에 최대 200개 표시한다.
`표시 개수 / 전체 저장 개수` 형식의 카운트에서 전체 저장량도 확인할 수 있다. 전체 기록은 기본적으로
최대 2,000개까지 보관하며, 한도를 넘으면 가장 오래된 기록부터 제거된다.

### 상세 정보

패킷 행을 선택하면 해당 방향의 상세 패널에 다음 정보가 표시된다.

- 정확한 타임스탬프
- 방향과 도메인
- PacketId 이름과 숫자 ID
- sequence와 payload 바이트 크기
- 처리 상태와 오류 메시지
- payload 타입 이름
- payload 필드 값
- raw hex

현재 보안 기본값에서는 raw payload hex를 저장하지 않으므로 `Raw Hex` 영역은 비어 있다.

## 4. 검색과 필터링

검색창은 대소문자를 구분하지 않으며, 다음 값에서 부분 일치를 찾는다.

- PacketId 이름
- PacketId 숫자 값
- sequence
- payload 타입 이름
- payload 요약

방향 탭, 도메인 탭, 검색어는 동시에 적용된다. 예를 들어 송신 요청과 수신 응답의 연관 관계를
확인하려면 `Send`에서 sequence를 검색한 뒤 같은 검색어를 유지한 채 `Receive`로 전환한다.

## 5. 상단 제어 기능

### Capture

- On: 새 패킷을 기록한다. 기본값은 On이다.
- Off: 이후 발생하는 패킷을 기록하지 않는다.

Capture를 Off로 바꿔도 기존 기록은 유지된다. Off였던 동안의 패킷은 나중에 복구되지 않는다.

### Pause

`Pause`는 **수집이 아니라 화면 갱신만 일시 정지**한다. Pause 중에도 Capture가 On이면 패킷 기록은
계속 쌓인다. Pause를 해제하면 현재 스냅샷을 기준으로 목록을 한 번에 다시 그린다.

### Clear

저장된 전체 송수신 기록과 화면의 패킷 행을 모두 삭제한다. 현재 적용된 방향·도메인·검색 조건만
지우는 기능이 아니며, 삭제한 기록은 복구할 수 없다.

### Auto Scroll

현재 구현에서 이 토글은 목록 갱신 후 레이아웃을 즉시 다시 계산한다. 이름과 달리 ScrollRect의 위치를
최신 행으로 직접 이동시키지는 않는다.

## 6. 패킷 상태 해석

| 상태 | 의미 |
| --- | --- |
| `Received` | 패킷을 정상 수신하고 역직렬화했다. |
| `SendPending` | 직렬화와 인코딩을 마치고 전송 결과를 기다리는 중이다. |
| `Sent` | 전송을 정상 완료했다. |
| `SerializationFailed` | 송신 패킷을 직렬화하거나 인코딩하지 못했다. |
| `DeserializationFailed` | 수신 payload를 메시지 객체로 역직렬화하지 못했다. |
| `SendFailed` | 전송 과정에서 오류가 발생했다. |

송신 기록은 같은 행이 `SendPending`에서 `Sent` 또는 `SendFailed`로 갱신된다. 실패 상태에서는 행의
요약 또는 상세 패널에서 오류 메시지를 확인할 수 있다.

## 7. 자주 사용하는 확인 절차

### 요청과 응답 비교

1. `Send` 탭에서 요청 패킷을 찾는다.
2. 행의 `Seq` 값을 확인하거나 검색창에 입력한다.
3. `Receive` 탭으로 바꾼다.
4. 같은 sequence를 가진 응답의 상태와 payload를 확인한다.

### 송신 실패 조사

1. `Send` 탭을 연다.
2. `SendFailed` 또는 `SerializationFailed` 행을 선택한다.
3. 상세 패널의 오류 메시지, PacketId, sequence, payload 타입 및 값을 확인한다.

### 특정 기능의 패킷만 보기

1. `Receive` 또는 `Send` 방향을 선택한다.
2. `Authentication`, `Lobby`, `Room` 등의 도메인 탭을 선택한다.
3. 필요하면 PacketId 이름이나 sequence를 추가로 검색한다.

## 8. 보안 및 표시 제한

- payload의 필드나 프로퍼티 이름에 `password`, `passwd`, `token`, `secret`, `credential`,
  `authorization`이 포함되면 값 대신 `***`를 표시한다.
- payload 상세는 최대 8,000자, 목록 요약은 최대 240자로 제한된다.
- 컬렉션은 최대 20개 항목까지만 펼쳐 표시하고, 객체는 최대 3단계 깊이까지만 탐색한다.
- 오류 메시지는 최대 500자로 제한된다.
- raw hex는 현재 저장하지 않는다.

이 UI는 개발용이지만 payload에 모든 종류의 민감 정보가 자동으로 가려진다고 가정해서는 안 된다.
새로운 인증 정보 필드를 추가할 때는 마스킹 대상 이름도 함께 검토한다.

## 9. 문제 해결

### `F8`을 눌러도 열리지 않는다

- 실행 중인 빌드가 Editor 또는 Development Build인지 확인한다.
- 현재 씬에 활성화된 `NetworkDebugUIInstaller`가 있는지 확인한다.
- Installer의 `Debug UI Prefab` 참조가 연결되어 있는지 확인한다.
- Unity Input System에서 키보드가 인식되는지 확인한다.

### 원하는 패킷이 보이지 않는다

- `Capture`가 On인지 확인한다.
- `Receive`/`Send` 방향이 맞는지 확인한다.
- 도메인을 `All`로 바꾸고 검색어를 지운다.
- 매핑되지 않은 패킷이면 `Unknown` 도메인을 확인한다.
- 조건에 맞는 기록이 200개를 넘으면 더 최신인 200개만 화면에 표시된다.

### Pause 중 기록이 사라진 것처럼 보인다

Pause는 화면 갱신을 멈춘다. Capture가 On이었다면 Pause를 해제할 때 누적 기록이 다시 표시된다.
단, 기본 보관 한도 2,000개를 넘은 오래된 기록은 제거될 수 있다.
