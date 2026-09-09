# Host 권위 아이템 줍기 장애 진단 사고 흐름

기준 시각: 2026-09-09 18:40 KST  
연관 계획: [오늘 계획 — Item/Object/Hitscan](TODAY_PLAN_ITEM_OBJECT_HITSCAN_2026-09-09.md)  
기준 명세: [SSketch Item/Object/Hitscan Spec v4.1](SSketch_Item_Object_Hitscan_Spec_v4_1.docx)

## 결론 요약

- 서버는 권총 `1025`, 야구방망이 `1026`의 생성 요청을 승인했다.
- 플레이어 1과 플레이어 2의 `2404 ObjectInteractionRequest`도 서버 검증을 통과했다.
- 그러나 호스트가 보내야 하는 `2408 HostObjectStateCommitRequest`와 `2406 HostObjectInteractionResultRequest`의 승인 로그가 없다.
- 따라서 현재 주된 단절 지점은 `서버의 2405 전송 이후 ~ 호스트 클라이언트의 2408 전송 이전`이다.
- `udp_receive_completion_failed error_code=1234`는 클라이언트 UDP 포트가 닫힌 뒤 발생한 `ERROR_PORT_UNREACHABLE` 반복 오류다. 첫 줍기 요청들보다 약 2분 20초 뒤 시작했으므로, 이번 줍기 실패의 직접 원인은 아니다.

## 진단 사고 흐름

```mermaid
flowchart TD
    A[증상: 상호작용 표시는 뜨지만<br/>권총/방망이가 주워지지 않음]
    B{서버가 Object Spawn을<br/>승인했는가?}
    C[아니오: 2400 크기·Context·Entity 범위 점검]
    D[예: object_spawn_accepted<br/>1025=권총 605, 1026=방망이 604]
    E{서버가 2404 요청을<br/>승인했는가?}
    F[아니오: 8바이트 Host TCP 헤더,<br/>총 61바이트, revision 점검]
    G[예: object_interaction_accepted<br/>플레이어 1·2 요청 모두 확인]
    H[배제: 입력 버튼 미동작,<br/>2404 직렬화 실패, 서버 Object 미등록]
    I[서버 Room Job이 Host 세션에<br/>2405 알림 전송 시도]
    J{호스트 Unity에<br/>2405 수신 로그가 있는가?}
    K[아니오: 서버 SendFixed 결과,<br/>TCP 수신·역직렬화·메시지 dispatch 점검]
    L[예: HostObjectService가<br/>HostInteractionReceived 이벤트 발행]
    M{호스트 판정 시작 로그가<br/>있는가?}
    N[아니오: Controller 생성·구독 수명,<br/>AppServices Dispose 여부 점검]
    O[예: 등록된 Replica와 상태를 검증]
    P{2408 전송/서버 승인 로그가<br/>있는가?}
    Q[아니오: 판정 중 예외,<br/>null 상태·직렬화·TCP Send 점검]
    R[예: 방 전체에 2409 상태 확정 전파]
    S{2406 결과 전송/서버 승인이<br/>이어지는가?}
    T[아니오: request·actor·commitSequence<br/>연결 검증]
    U[예: 요청자에게 2407 최종 결과 전달]
    V{양쪽 Replica가 2409를<br/>적용했는가?}
    W[아니오: 구독·EntityId·revision 점검]
    X[예: 장착 소켓을 찾아 parent 변경,<br/>바닥 Rigidbody 비활성화]
    Y[별도 현상: 18:37:08부터<br/>UDP error 1234 반복]
    Z[ERROR_PORT_UNREACHABLE:<br/>닫힌 클라이언트 UDP endpoint에 대한 오류]

    A --> B
    B -- 아니오 --> C
    B -- 예 --> D --> E
    E -- 아니오 --> F
    E -- 예 --> G --> H --> I --> J
    J -- 아니오 --> K
    J -- 예 --> L --> M
    M -- 아니오 --> N
    M -- 예 --> O --> P
    P -- 아니오 --> Q
    P -- 예 --> R --> S
    S -- 아니오 --> T
    S -- 예 --> U --> V
    V -- 아니오 --> W
    V -- 예 --> X
    Y --> Z
```

## 로그에서 확정한 사실

### 1. Object 생성은 정상

```text
object_spawn_accepted ... object_id=1025 definition_id=605
object_spawn_accepted ... object_id=1026 definition_id=604
```

서버 Object 원장에 두 Entity가 등록됐다. 따라서 이번 실행에서는 이전의 `2400 packet_bytes=60` 오류가 해소됐다.

### 2. 줍기 요청은 서버까지 정상 도착

```text
object_interaction_accepted ... player_id=1 object_id=1026
object_interaction_accepted ... player_id=2 object_id=1025
```

서버가 플레이어의 방 소속, WorldContext, Object Entity, 요청 식별자와 revision을 검증한 뒤 요청을 승인했다. 따라서 입력 처리와 `2404` 전송 자체는 현재 병목이 아니다.

### 3. 호스트 결과와 상태 확정이 관찰되지 않음

정상 흐름이라면 다음 서버 로그가 이어져야 한다.

```text
object_state_commit_accepted ...         # 2408
object_interaction_result_accepted ...   # 2406
```

제공된 로그에는 두 이벤트가 없다. 현재 조사 범위를 다음 구간으로 한정한다.

```text
서버 2405 송신
  -> 호스트 TCP 수신/역직렬화
  -> HostAuthorityObjectService 이벤트 발행
  -> HostAuthorityWeaponObjectController 판정
  -> 호스트 2408 송신
```

## Unity 로그별 다음 판단

| 마지막으로 보이는 로그 | 의미 | 다음 확인 지점 |
|---|---|---|
| `[HostObject][2404 전송]` | 요청자가 서버로 요청함 | 서버 `object_interaction_accepted` |
| 서버 `object_interaction_accepted`만 보임 | 서버 요청 승인, Host 응답 없음 | 호스트 Unity의 `[2405 수신]` |
| `[HostObject][2405 수신]`까지만 보임 | 역직렬화·서비스 수신 정상 | Controller 구독과 `[호스트 판정 시작]` |
| `[호스트 판정 시작]`까지만 보임 | Controller 진입 정상 | 예외와 `[2408 전송]` |
| 서버 `object_state_commit_accepted` | 권위 상태 확정 정상 | 양쪽의 `[2409 수신]`, 이어지는 2406 |
| 서버 `object_interaction_result_accepted` | commit을 참조한 결과 전달 정상 | 요청자의 `[2407 수신]` |
| `[Replica 적용]` 후에도 손에 안 붙음 | 상태 수신은 정상 | holder Entity와 attachment resolver |

## 함께 발견한 예외와 판단

### HostAuthorityObjectReplica NullReferenceException

첫 `2409`를 받기 전에는 `_lastState`가 없다. 이 시점에 `LateUpdate`, `IsHeld`, `HolderEntityIdentifier`가 상태를 참조하면 호스트 판정 흐름이 예외로 중단될 수 있다. 첫 상태 수신 전에는 `미장착, holder=0`으로 취급하고 `LateUpdate`를 건너뛰도록 방어한다.

### 같은 응답 타입의 동시 요청 예외

기존 공용 `NetworkRequestManager`는 응답 DTO 타입 하나당 대기 요청 하나만 관리한다. 권총과 방망이가 모두 `ObjectInteractionResponse`를 기다리면 충돌한다. Object 요청은 `RequestIdentifier`별 pending map으로 분리하고, 같은 Replica의 연속 입력은 이미 진행 중인 Task를 재사용한다.

### MinCanvasScaleGuard NullReferenceException

`OnValidate()`가 런타임 초기화보다 먼저 호출될 수 있어 캐시된 `RectTransform`이 null일 수 있다. 이는 아이템 프로토콜과 별개인 UI 초기화 문제이며, `Apply()`에서 component를 다시 조회하고 없으면 반환한다.

## UDP 1234 오류의 별도 흐름

```mermaid
sequenceDiagram
    participant C as Unity Client
    participant OS as Windows UDP/IP
    participant S as Server UdpService

    C->>S: UDP 입력/상태 송신
    C--xOS: Play 종료 또는 UDP socket 종료
    S->>OS: 기존 endpoint로 UDP 처리 계속
    OS-->>S: error 1234, ERROR_PORT_UNREACHABLE
    S->>S: Receive 비동기 작업을 즉시 재등록
    OS-->>S: 같은 오류 반복
```

현재 로그 제한은 1초마다 한 줄만 출력하지만 내부 count는 약 30씩 증가한다. 이 오류는 해당 UDP endpoint를 만료시키거나, `ERROR_PORT_UNREACHABLE`에서 재등록을 지연·중단하는 별도 수명 관리 수정이 필요하다.

## 다음 재현에서 필요한 최소 증거

1. 호스트 Unity Console의 `[HostObject][2405 수신]` 존재 여부
2. 호스트 Unity Console의 `[HostObject][호스트 판정 시작]` 존재 여부
3. 호스트 Unity Console의 예외 전체 stack trace
4. 서버의 `object_interaction_result_accepted`와 `object_state_commit_accepted` 존재 여부
5. 양쪽 Unity Console의 `[HostObject][2409 수신]`과 `[Replica 적용]` 존재 여부

이 다섯 지점만 순서대로 확인하면 다음 실행에서 단절 위치를 한 단계로 확정할 수 있다.

## 19:15 반영한 수정

- [o] DOCX 원문의 `2405 → 2408/2409 → 2406/2407` 순서에 맞게 서버 Room mirror와 Unity Host 전송 순서를 수정했다.
- [o] 실패·Pending·상태 무변경 결과의 `committedSequence=0`을 서버가 허용하도록 수정했다.
- [o] 동일 Object의 비동기 판정이 겹치지 않도록 호스트 판정을 Object Entity별로 직렬화했다.
- [o] `2405` 서버 송신 큐 등록, `2406`·`2408` 서버 거절 원인을 구분할 로그를 추가했다.
- [o] 첫 `2409` 전 Replica의 null 상태를 안전하게 처리하고, `2401`의 spawn revision으로 Replica를 초기화했다.
- [o] Object 응답 대기를 응답 타입 하나가 아니라 `RequestIdentifier`별로 관리하도록 분리했다.
- [o] UDP 소켓에서 `SIO_UDP_CONNRESET=FALSE`를 설정해 ICMP Port Unreachable이 32개 수신 슬롯을 연속 실패시키지 않게 했다.
- [o] Unity `Assembly-CSharp.csproj` 빌드: 경고 0, 오류 0.
- [o] 서버 변경 소스 컴파일 완료. 실행 중인 `Server.exe` 점유로 최종 링크만 `LNK1104`에서 중단됐다.
- [x] 실행 중인 서버를 종료한 뒤 새 바이너리 링크 및 2인 Unity 재검증이 필요하다.

## 19:25 재검증 결과와 2408 수정

실제 로그에서 다음 순서가 확인됐다.

```text
object_interaction_accepted
object_interaction_forwarded
tcp_packet_handling_failed packet_id=2408 packet_bytes=186 declared_bytes=186
object_interaction_result_rejected commit_sequence=1 또는 2
요청자 Object request timeout
```

`packet_bytes=186`은 `44-byte prefix + 142-byte changes`와 일치하므로 패킷 길이 문제는 아니다. 서버의 2408 검증은 `InventoryState.AudienceEntityIdentifier == ActorEntityIdentifier`를 요구하지만, C# `CreateInventoryState`가 기본값 `0`을 기록하고 있었다. 세 번째 변경 레코드가 공개 대상으로 인코딩되어 2408 전체가 거절되고, 승인되지 않은 commit sequence를 참조한 2406도 연쇄 거절된 것이다.

- [o] `CreateInventoryState`가 별도 audience 인자를 받지 않고 `state.ActorEntityIdentifier`를 항상 기록하도록 수정했다.
- [o] 공개 ObjectState와 EquipmentState는 audience `0`, 소유자 전용 InventoryState는 actor Entity라는 v4.1 필터 규칙에 맞췄다.
- [o] 남아 있던 .NET/MSBuild 빌드 서버를 종료하고 단일 노드·재사용 비활성화로 `Assembly-CSharp.csproj`를 다시 빌드했다. 경고 0, 오류 0으로 통과했다.
- [o] 수정 클라이언트와 서버의 2인 실행에서 권총 줍기와, 플레이어가 이동할 때 장착 아이템이 따라 움직이는 것까지 확인했다.

수정 후 정상 서버 로그는 다음 순서여야 한다.

```text
object_interaction_accepted
object_interaction_forwarded
object_state_commit_accepted
object_interaction_result_accepted
```
