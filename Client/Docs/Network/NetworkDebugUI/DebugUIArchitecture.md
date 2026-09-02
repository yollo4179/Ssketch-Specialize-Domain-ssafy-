# 네트워크 패킷 Debug UI 설계

## 1. 문서 목적

이 문서는 클라이언트가 TCP 또는 UDP 서버와 주고받는 패킷을 실행 중 확인하는 읽기 전용 Debug UI의
구조와 책임을 정의한다.

이 설계는 다음 문서를 기준으로 한다.

- `UI_DEVELOPMENT_RULES.md`
- `PREFAB_AUTHORING_RULES.md`
- `TCPNetworks/TCPNetworkStructure.md`
- `TCPNetworks/HowToUseNetworkClasses.md`

현재 프로젝트의 실제 코드와 최신 UI 문서가 `Assets/Game`을 사용하므로 이 기능도
`Assets/Game` 아래에 작성한다.

## 2. 요구사항

- 최상위 화면을 `클라이언트의 수신`과 `클라이언트의 송신` 탭으로 분리한다.
- 각 방향 탭 안에서 패킷을 로비, 플레이어 이동, 타격 등 도메인별 하위 탭으로 분류한다.
- 각 하위 탭은 패킷 ID, 페이로드 타입, 페이로드 데이터 값을 포함하는 기록 목록을 표시한다.
- 송신 탭은 실제 클라이언트 기능이 서버로 보낸 패킷 내역만 읽기 전용으로 표시한다.
- 수신 스레드에서 Unity UI를 직접 갱신하지 않는다.
- 씬이 바뀌어도 수집된 패킷 기록은 유지할 수 있어야 한다.
- Debug UI가 닫혀 있어도 설정에 따라 패킷 수집을 계속할 수 있어야 한다.

## 3. 전체 책임 구조

```text
TcpNetworkClient
├─ 송신 직렬화/프레임 생성 시 기록 후보 생성
└─ 수신 프레이밍/역직렬화 시 기록 후보 생성
          │
          ▼
NetworkDebugStream                         앱 수명
├─ 메인 스레드 전달
├─ 최근 N개 기록 보관
├─ 수신/송신 및 도메인 분류
├─ 민감 정보 마스킹
└─ 기록 추가/초기화 이벤트 제공
          │
          ▼
Scene EntryPoint                           씬 수명
├─ UI 프리팹 인스턴스 등록
├─ NetworkDebugStream과 UI 연결
└─ 씬 종료 시 구독 및 UI 정리
          │
          ▼
UI_NetworkDebug
├─ 수신/송신 최상위 탭
├─ 도메인 하위 탭
└─ 패킷 목록 및 상세 정보
```

UI가 `TcpNetworkClient`, `TcpTransport`, `PacketEncoder`, `PacketDecoder`를 직접 참조하지
않는다. UI는 `INetworkDebugStream`의 읽기 전용 기록만 사용한다.

각 기록은 `NetworkDebugTransport.Tcp` 또는 `NetworkDebugTransport.Udp`로 생성 시점에 태깅한다. UI의 TCP/UDP 버튼은 이 값을 필터링할 뿐 클라이언트 연결 상태나 실제 송신 transport를 변경하지 않는다.

## 4. 권장 디렉터리 구조

```text
Assets/Game/
├─ UI/
│  ├─ NetworkDebug/
│  │  ├─ Prefabs/
│  │  │  ├─ UI_NetworkDebug.prefab
│  │  │  ├─ NetworkDebugPacketRow.prefab
│  │  │  └─ NetworkDebugDomainTab.prefab
│  │  └─ Runtime/
│  │     ├─ NetworkDebugPacketRow.cs
│  │     └─ NetworkDebugDomainTab.cs
│  └─ Derived/
│     └─ UI_NetworkDebug.cs
│
├─ Core/
│  └─ Contracts/
│     └─ Network/
│        └─ Debug/
│           ├─ INetworkDebugStream.cs
│           └─ NetworkDebugModels.cs
│
├─ Infrastructure/
│  └─ Network/
│     └─ Diagnostics/
│        ├─ NetworkDebugStream.cs
│        ├─ NetworkDebugCategorizer.cs
│        ├─ NetworkDebugPayloadFormatter.cs
│        └─ NetworkDebugPayloadRedactor.cs
│
└─ App/
   └─ Runtime/
      ├─ Bootstrap/
      │  ├─ AppCompositionRoot.cs
      │  └─ AppServices.cs
      └─ EntryPoints/
         └─ 각 씬 EntryPoint
```

프리팹은 시각 요소가 있으므로 반드시 에셋으로 만든다. 패킷 행과 도메인 탭은 개수가
변하므로 `UIBase` 파생 타입으로 만들지 않고 순수 `MonoBehaviour`로 만든다.
`UIManager`는 동일 `UIBase` 타입을 하나만 등록할 수 있기 때문이다.

## 5. UI 계층과 프리팹 구성

### 5.1 UI 레이어

기본 구현은 다음과 같이 한다.

```csharp
public sealed class UI_NetworkDebug : UIWindow
```

개발자가 단축키로 열고 닫는 일반 도구 창이므로 `UIWindow`가 적합하다. 다른 모달이나 로딩
화면보다 항상 위에 있어야 한다는 요구가 추가될 경우에만 `UISystem`으로 변경한다.

포커스 및 Z-order는 `UIManager`가 관리한다. UI 코드에서 `SetAsLastSibling()`을 직접
호출하지 않는다.

### 5.2 권장 Hierarchy

```text
UI_NetworkDebug
├─ Header
│  ├─ TitleLabel
│  ├─ CaptureToggle
│  ├─ PauseButton
│  ├─ ClearButton
│  └─ CloseButton
├─ DirectionTabs
│  ├─ ReceiveTabButton              클라이언트의 수신
│  └─ SendTabButton                 클라이언트의 송신
├─ FilterBar
│  ├─ SearchInput
│  ├─ AutoScrollToggle
│  └─ RecordCountLabel
├─ ReceivePanel
│  ├─ ReceiveDomainTabScroll
│  ├─ ReceivePacketListScroll
│  │  └─ Content
│  └─ ReceiveDetailPanel
│     ├─ HeaderDetailLabel
│     ├─ PayloadTypeLabel
│     ├─ PayloadDataLabel
│     └─ RawHexLabel
└─ SendPanel
   ├─ SendDomainTabScroll
   ├─ SendPacketListScroll
   │  └─ Content
   └─ SendDetailPanel
      ├─ HeaderDetailLabel
      ├─ PayloadTypeLabel
      ├─ PayloadDataLabel
      └─ RawHexLabel
```

`ReceivePanel`과 `SendPanel`은 동시에 활성화하지 않는다. 수신/송신 탭 선택은 기록의 방향
필터를 바꾸는 것이며 원본 기록을 삭제하지 않는다.

### 5.3 enum 바인딩

`UI_NetworkDebug`의 고정 자식은 프로젝트 표준에 따라 타입별 중첩 enum으로 바인딩한다.

```csharp
private enum Buttons
{
    PauseButton,
    ClearButton,
    CloseButton,
    ReceiveTabButton,
    SendTabButton
}

private enum Texts
{
    TitleLabel,
    RecordCountLabel,
    HeaderDetailLabel,
    PayloadTypeLabel,
    PayloadDataLabel,
    RawHexLabel
}

private enum Panels
{
    ReceivePanel,
    SendPanel,
    ReceiveDetailPanel,
    SendDetailPanel
}
```

Hierarchy의 GameObject 이름은 enum 멤버와 대소문자까지 일치시킨다. Inspector의 Button
`On Click()`은 비우고 `OnInitialize()`에서 리스너를 등록한다.

동적으로 생성되는 도메인 탭과 패킷 행은 enum 바인딩 대상이 아니다. 각
`MonoBehaviour`가 자신의 프리팹 내부 고정 자식만 캐싱한다.

## 6. 탭과 도메인 분류

### 6.1 최상위 방향

```csharp
public enum NetworkDebugDirection
{
    Receive,
    Send
}
```

- `Receive`: 서버에서 클라이언트로 들어온 패킷
- `Send`: 클라이언트가 서버로 보낸 패킷

표시 문자열은 UI 계층에서 다음과 같이 매핑한다.

```text
Receive → 클라이언트의 수신
Send    → 클라이언트의 송신
```

### 6.2 도메인 분류

초기 분류 enum은 다음과 같이 둔다. 실제 프로토콜이 확장되면 멤버를 추가한다.

```csharp
public enum NetworkDebugDomain
{
    All,
    Authentication,
    Lobby,
    Room,
    PlayerMovement,
    Combat,
    Drawing,
    Voting,
    GameFlow,
    System,
    Unknown
}
```

분류는 `NetworkDebugCategorizer` 한 곳에서 `PacketId`를 기준으로 처리한다.

```csharp
public interface INetworkDebugCategorizer
{
    NetworkDebugDomain GetDomain(PacketId packetId);
}
```

DTO 클래스명 문자열의 접두사를 런타임에 분석해 분류하지 않는다. 이름 변경에 취약하고 서버
계약과 분류가 조용히 어긋날 수 있기 때문이다. 다음과 같은 명시적 매핑을 사용한다.

```csharp
PacketId.LoginRequest              → Authentication
PacketId.LoginResponse             → Authentication
PacketId.RoomListRequest           → Lobby
PacketId.RoomListResponse          → Lobby
PacketId.RoomCreateRequest         → Room
PacketId.RoomJoinNotification      → Room
PacketId.PlayerSkinChangeRequest   → Room
```

아직 정의하지 않은 패킷은 `Unknown`에 표시한다. 등록되지 않은 ID도 기록 가능하다면
`Unknown`에 원시 헤더와 payload hex만 표시하고 역직렬화된 값은 비워 둔다.

동일한 분류기를 수신 목록과 송신 기록이 함께 사용한다. 화면마다 별도 분류 목록을 만들지
않는다.

## 7. 패킷 기록 모델

UI 전용 기록은 wire DTO와 분리한다.

```csharp
public sealed class NetworkDebugRecord
{
    public long RecordId { get; }
    public DateTimeOffset Timestamp { get; }
    public NetworkDebugDirection Direction { get; }
    public NetworkDebugDomain Domain { get; }
    public PacketId PacketId { get; }
    public uint Sequence { get; }
    public int PayloadSize { get; }
    public string PayloadTypeName { get; }
    public string PayloadSummary { get; }
    public string PayloadDetail { get; }
    public string RawHex { get; }
    public NetworkDebugRecordStatus Status { get; }
    public string ErrorMessage { get; }
}
```

`Status`는 송신 시도와 직렬화 실패까지 구분할 수 있게 한다.

```csharp
public enum NetworkDebugRecordStatus
{
    Received,
    SendPending,
    Sent,
    SerializationFailed,
    SendFailed
}
```

목록 행에는 최소한 다음 정보를 표시한다.

```text
[15:24:18.321] [Room] RoomJoinResponse (ID: 903, Seq: 42, 32 B)
Payload: RoomId=12, Title="테스트 방", PlayerCount=3, Result=Success
```

행을 선택하면 상세 패널에 다음 정보를 표시한다.

- 정확한 수신 또는 송신 시각
- 방향과 도메인
- 숫자 및 enum 형태의 `PacketId`
- sequence
- payload 바이트 크기
- payload CLR 타입 이름
- 마스킹된 전체 필드 값
- 선택 사항인 raw payload hex
- 송신 실패 또는 역직렬화 실패 정보

목록 성능을 위해 `PayloadSummary`는 짧게 제한한다. 전체 포맷과 hex는 기록 시 무조건 만들지
말고 상세 선택 시 지연 생성하거나 최대 길이를 제한한다.

## 8. 기록 수집과 스레드 경계

### 8.1 수신 기록 시점

TCP `ReadAsync` 결과를 패킷 하나로 간주하지 않는다. `PacketDecoder.TryRead()`로 완전한
`PacketEnvelope`가 만들어지고, 가능하면 DTO 역직렬화까지 성공한 뒤 기록한다.

권장 흐름:

```text
TcpTransport receive thread
→ PacketDecoder.Append
→ PacketDecoder.TryRead
→ MainThreadMessageQueue.Enqueue
→ GameInstance.Update
→ TcpNetworkClient.Pump
→ DTO 역직렬화
→ NetworkDebugStream.RecordReceived
→ UI 구독자 통지
```

수신 시각을 정확히 보존해야 하면 receive thread에서 timestamp와 원본 payload를 함께 큐에
넣되, UI 이벤트와 Unity API 호출은 `Pump()`에서만 수행한다.

### 8.2 송신 기록 시점

송신은 `TcpNetworkClient.SendPacketAsync()`에서 registry 조회, 직렬화, 프레임 생성이 끝난
시점에 `SendPending` 기록을 만들고 전송 결과에 따라 `Sent` 또는 `SendFailed`로 갱신한다.

```text
DTO
→ Registry에서 PacketId 확인
→ Serialize
→ Encode
→ SendPending 기록
→ Transport.SendAsync
├─ 성공 → Sent
└─ 실패 → SendFailed + 오류 정보
```

모든 일반 게임 기능이 전송한 패킷을 같은 공통 경로에서 기록해야 한다. 개별 Feature
Service에서 따로 기록하면 해당 경로를 거치지 않는 송신이 누락될 수 있다.

### 8.3 메인 스레드 규칙

- receive thread에서 `UIManager.Open<T>()`, `SetActive()`, TMP 갱신을 호출하지 않는다.
- `Network.Pump()`는 기존처럼 `GameInstance.Update()` 한 곳에서만 호출한다.
- Debug UI가 자체 `Update()`에서 네트워크 큐를 Pump하지 않는다.
- 한 프레임에 UI가 생성하는 행 수에 상한을 두어 패킷 폭주 시 프레임 저하를 막는다.

## 9. NetworkDebugStream

`NetworkDebugStream`은 `AppServices`가 소유하는 앱 수명 서비스로 만든다.

```csharp
public interface INetworkDebugStream
{
    bool IsCaptureEnabled { get; set; }
    bool IsPaused { get; set; }
    int Count { get; }

    event Action<NetworkDebugRecord> RecordAdded;
    event Action RecordsCleared;

    IReadOnlyList<NetworkDebugRecord> GetSnapshot();
    void Clear();
}
```

`IsCaptureEnabled`와 `IsPaused`는 의미를 분리한다.

- Capture Off: 새 기록을 만들지 않는다.
- Pause On: 기록은 계속 보관하지만 UI 자동 갱신만 멈춘다.

Pause를 해제하면 UI는 이벤트 누락분을 하나씩 재생하지 않고 `GetSnapshot()`으로 현재 상태를
다시 그린다.

기록 저장은 고정 용량 ring buffer를 사용한다. 기본값은 예를 들어 2,000건으로 두고,
기획·개발 조정이 필요하면 `NetworkDebugConfig` ScriptableObject로 분리한다. 설정 에셋이
연결되지 않은 테스트 씬에서도 기본값으로 동작해야 한다.

UI 인스턴스가 씬마다 파괴·재생성되어도 `NetworkDebugStream`이 기록을 소유하므로 이전 씬의
기록을 다시 표시할 수 있다.

## 10. 빌드 및 보안 정책

패킷의 payload와 raw hex를 노출하는 Debug UI는 일반 사용자에게 제공하지 않는다.

최소 정책:

```csharp
#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 읽기 전용 Debug UI 활성화
#endif
```

권장 정책:

- Release 빌드에서는 Debug UI 프리팹을 열 수 없게 한다.
- Debug UI 단축키는 Editor/Development Build에서만 처리한다.
- 인증 토큰, 비밀번호, 개인 식별 정보는 마스킹한다.
- payload 객체의 임의 `ToString()` 결과를 그대로 표시하지 않는다.
- raw hex에는 민감 데이터가 포함될 수 있으므로 패킷별 raw 표시 허용 여부를 둔다.

## 11. UI 수명과 여러 씬에서의 사용

기본 정책은 `데이터는 앱 수명, UI는 씬 수명`이다.

각 대상 씬의 EntryPoint는 다음 순서를 따른다.

```text
씬 진입
→ UI_NetworkDebug 프리팹 인스턴스 확보
→ services.UI.RegisterAll
→ DebugStream 연결
→ 기본 상태는 닫힘

씬 종료
→ UI 이벤트 및 서비스 이벤트 구독 해제
→ services.UI.Unregister
→ UI GameObject Destroy
```

`UIManager.Clear()`는 앱 종료용이므로 씬 전환 정리에 사용하지 않는다. 씬 EntryPoint가 자신이
등록한 Debug UI를 반드시 해제해야 동일 타입 재등록 예외가 발생하지 않는다.

모든 주요 씬에 같은 설정을 반복하지 않으려면 Debug UI의 생성·연결만 담당하는
`NetworkDebugUIInstaller` 컴포넌트를 만들 수 있다. 이 컴포넌트도 씬 수명이며 전역
`INetworkClient`를 dispose하지 않는다.

UI 자체를 씬 사이에서 유지해야 하는 별도 요구가 생기면 Bootstrap에서 한 번만 생성하여
`AppServices`가 소유하게 할 수 있다. 이 경우 씬 EntryPoint에서 재등록하거나 파괴하지 않는다.
두 수명 정책을 동시에 사용하지 않는다.

## 12. 화면 내부 상태와 필터링

`UI_NetworkDebug`는 다음 표시 상태만 소유한다.

```csharp
public sealed class NetworkDebugViewState
{
    public NetworkDebugDirection Direction { get; set; }
    public NetworkDebugDomain Domain { get; set; }
    public string SearchText { get; set; }
    public long? SelectedRecordId { get; set; }
    public bool AutoScroll { get; set; }
}
```

검색은 다음 필드를 대상으로 한다.

- `PacketId` 이름과 숫자
- payload 타입 이름
- 마스킹된 payload 요약
- sequence

필터 순서는 다음으로 고정한다.

```text
전체 기록
→ 방향 필터
→ 도메인 필터
→ 검색어 필터
→ 화면에 표시할 목록
```

필터 선택은 수집 데이터에 영향을 주지 않는다. `All` 도메인 탭은 현재 방향의 모든 기록을
표시한다.

## 13. 성능 기준

- 기록 저장량은 고정 상한을 둔다.
- 패킷 행은 풀링하거나 가상화한다.
- 화면이 닫혀 있을 때 목록 행을 생성하지 않는다.
- payload 전체 JSON과 raw hex는 가능한 한 상세 선택 시 생성한다.
- payload byte 배열은 필요한 경우에만 복사하며 최대 보관 크기를 제한한다.
- 초당 다량 발생하는 이동 패킷은 드롭, 샘플링, 동일 패킷 병합 여부를 설정 가능하게 한다.
- UI 갱신은 프레임당 최대 행 수를 제한한다.
- `Clear`는 화면 행과 `NetworkDebugStream` 기록을 함께 비운다.

## 14. 초기 구현 순서

1. `NetworkDebugModels`와 `INetworkDebugStream` 계약을 정의한다.
2. 고정 용량 `NetworkDebugStream`과 민감 정보 마스킹을 구현한다.
3. `TcpNetworkClient`의 수신/송신 공통 경로에 기록 hook을 추가한다.
4. `AppCompositionRoot`에서 Debug Stream을 생성하고 `AppServices`가 소유하게 한다.
5. `PacketId → NetworkDebugDomain` 명시적 분류표를 작성한다.
6. `UI_NetworkDebug.prefab`과 `UI_NetworkDebug : UIWindow`를 작성한다.
7. 목록 행 풀링과 상세 패널을 구현한다.
8. 수신/송신 최상위 탭과 도메인 하위 탭을 연결한다.
9. 각 대상 씬에서 등록·구독·해제 수명을 검증한다.
10. Editor/Development Build 제한과 민감 데이터 마스킹을 검증한다.

## 15. 테스트 전략

### 15.1 EditMode

- 모든 등록 `PacketId`가 정확히 하나의 도메인으로 분류되는지 검사
- 알 수 없는 ID가 `Unknown`으로 분류되는지 검사
- ring buffer 상한 초과 시 가장 오래된 기록이 제거되는지 검사
- 방향, 도메인, 검색어 필터 조합 검사
- DTO 포맷터가 필드 값을 안정적으로 표시하는지 검사
- 비밀번호와 토큰이 요약, 상세, raw 출력에서 마스킹되는지 검사

### 15.2 PlayMode

- Debug UI 프리팹의 누락 스크립트 참조가 0인지 검사
- `UIBase.Initialize()`가 빈 기록에서도 예외 없이 완료되는지 검사
- 수신/송신 및 도메인 탭 전환 시 올바른 기록만 표시되는지 검사
- 패킷 행이 많아도 `UIManager`에는 `UI_NetworkDebug` 하나만 등록되는지 검사
- 씬을 2회 이상 왕복해도 동일 타입 재등록 예외가 없는지 검사
- receive thread에서 Unity API가 호출되지 않는지 검사
- 송신 성공과 실패가 송신 기록에 올바른 상태로 표시되는지 검사

### 15.3 통합 테스트

- 기존 게임 기능으로 실제 서버에 요청했을 때 송신 기록이 표시되는지 검사
- 서버 응답이 수신 탭의 올바른 도메인에 표시되는지 검사
- 요청과 응답의 sequence를 비교할 수 있는지 검사
- 대량 이동 패킷 상황에서 기록 상한과 UI 프레임 제한이 지켜지는지 검사

## 16. 완료 기준

- `클라이언트의 수신`과 `클라이언트의 송신` 탭이 명확히 분리된다.
- 각 방향에서 `All` 및 도메인별 하위 탭이 동작한다.
- 각 기록에 패킷 ID, payload 타입, 필드 값, sequence, 크기, 시간이 표시된다.
- 송신 탭은 실제 클라이언트 기능이 전송한 패킷만 읽기 전용으로 표시한다.
- 수신 스레드가 Unity UI를 직접 갱신하지 않는다.
- UI를 닫거나 씬을 전환해도 설정된 범위에서 기록이 유지된다.
- 동적 패킷 행은 `UIBase`가 아니며 `UIManager` 중복 등록이 발생하지 않는다.
- 모든 이벤트와 UI 등록이 소유자의 종료 시점에 해제된다.
- Release 빌드에서 Debug UI가 노출되지 않는다.
- 민감 데이터가 화면, Unity Console, raw hex에 무단 노출되지 않는다.

## 17. 최종 설계 원칙

> 네트워크 계층은 모든 실제 송수신을 관찰하고, 앱 수명 Debug Stream은 기록을 보관하며,
> Scene EntryPoint는 UI의 생성과 연결을 소유하고, UI는 수신 및 송신 기록의 탐색과 표시만
> 담당한다. Debug UI는 네트워크 전송 기능을 제공하지 않는다.
