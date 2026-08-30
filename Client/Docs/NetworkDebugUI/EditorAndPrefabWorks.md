# TCP Debug UI 에디터 마무리 작업

코드 구현은 완료되어 있으며, 아래 작업은 Unity 프리팹과 씬의 직렬화 참조를 만들어야 하므로
Unity Editor에서 직접 진행해야 한다. Debug UI는 Editor 또는 Development Build에서만 설치된다.

## 1. 하위 프리팹 제작

### `NetworkDebugPacketRow.prefab`

저장 위치: `Assets/Game/UI/NetworkDebug/Prefabs/NetworkDebugPacketRow.prefab`

- 루트에 `NetworkDebugPacketRow`를 추가한다.
- 루트 또는 자식의 선택 버튼을 `selectButton`에 연결한다.
- 헤더 TMP 텍스트를 `headerLabel`에 연결한다.
- payload 요약 TMP 텍스트를 `payloadLabel`에 연결한다.
- Button의 Inspector `On Click()` 목록은 비워 둔다.

### `NetworkDebugDomainTab.prefab`

저장 위치: `Assets/Game/UI/NetworkDebug/Prefabs/NetworkDebugDomainTab.prefab`

- 루트에 `NetworkDebugDomainTab`을 추가한다.
- 탭 버튼을 `tabButton`에 연결한다.
- 탭 TMP 텍스트를 `tabLabel`에 연결한다.
- Button의 Inspector `On Click()` 목록은 비워 둔다.

## 2. `UI_NetworkDebug.prefab` 제작

저장 위치: `Assets/Game/UI/NetworkDebug/Prefabs/UI_NetworkDebug.prefab`

루트에 `RectTransform`, 표시용 Graphic, `UI_NetworkDebug`를 추가하고 다음 이름의 자식을 만든다.
enum 바인딩이 이름으로 검색하므로 대소문자까지 정확히 일치해야 한다.

```text
UI_NetworkDebug
├─ Header
│  ├─ TitleLabel                  (TextMeshProUGUI)
│  ├─ CaptureToggle               (Toggle)
│  ├─ PauseButton                 (Button)
│  ├─ ClearButton                 (Button)
│  └─ CloseButton                 (Button)
├─ DirectionTabs
│  ├─ ReceiveTabButton            (Button)
│  └─ SendTabButton               (Button)
├─ FilterBar
│  ├─ SearchInput                 (TMP_InputField)
│  ├─ AutoScrollToggle            (Toggle)
│  └─ RecordCountLabel            (TextMeshProUGUI)
├─ ReceivePanel                   (GameObject)
│  ├─ ReceiveDomainTabScroll/Viewport/Content
│  ├─ ReceivePacketListScroll/Viewport/Content
│  └─ ReceiveDetailPanel          (GameObject)
│     ├─ ReceiveHeaderDetailLabel (TextMeshProUGUI)
│     ├─ ReceivePayloadTypeLabel  (TextMeshProUGUI)
│     ├─ ReceivePayloadDataLabel  (TextMeshProUGUI)
│     └─ ReceiveRawHexLabel       (TextMeshProUGUI)
└─ SendPanel                      (GameObject)
   ├─ SendDomainTabScroll/Viewport/Content
   ├─ SendPacketListScroll/Viewport/Content
   └─ SendDetailPanel             (GameObject)
      ├─ SendHeaderDetailLabel    (TextMeshProUGUI)
      ├─ SendPayloadTypeLabel     (TextMeshProUGUI)
      ├─ SendPayloadDataLabel     (TextMeshProUGUI)
      └─ SendRawHexLabel          (TextMeshProUGUI)
```

`UI_NetworkDebug` Inspector 참조:

- `Packet Row Prefab`: 위에서 만든 `NetworkDebugPacketRow.prefab`
- `Domain Tab Prefab`: 위에서 만든 `NetworkDebugDomainTab.prefab`
- `Receive Packet Content`: ReceivePacketListScroll의 Content
- `Send Packet Content`: SendPacketListScroll의 Content
- `Receive Domain Content`: ReceiveDomainTabScroll의 Content
- `Send Domain Content`: SendDomainTabScroll의 Content

모든 Button의 Inspector `On Click()`은 비워 둔다. TMP 컴포넌트에는 프로젝트 공용 TMP Font
Asset을 연결한다. 코드도 초기화 시 `UIFonts.TryApplyDefault()`를 적용한다.

## 3. 대상 씬에 설치

Debug UI가 필요한 각 씬에 빈 GameObject를 만들고 `NetworkDebugUIInstaller`를 추가한다.

- `Debug UI Prefab`에 `UI_NetworkDebug.prefab`을 연결한다.
- Play 진입 후 기본 상태가 닫힘인지 확인한다.
- `F8`을 눌러 열고 닫을 수 있는지 확인한다.
- 씬 전환 후 중복 `UI_NetworkDebug` 등록 예외가 없는지 확인한다.
- Release Build에서는 인스턴스가 생성되지 않는지 확인한다.

## 4. PlayMode 확인

- 서버 연결 후 송신 행이 `SendPending`에서 `Sent`로 바뀌는지 확인한다.
- 송신 실패 시 같은 행이 `SendFailed`와 오류 메시지를 표시하는지 확인한다.
- 서버 응답이 Receive 탭에 표시되는지 확인한다.
- 요청과 응답의 sequence가 같은지 검색으로 비교한다.
- Capture Off에서는 새 기록이 쌓이지 않는지 확인한다.
- Pause 중 기록은 계속 쌓이고, Pause 해제 시 스냅샷이 다시 그려지는지 확인한다.
- Clear가 Stream 기록과 화면 행을 모두 비우는지 확인한다.
- 수신 스레드 관련 Unity API 예외가 없는지 확인한다.
- 비밀번호/token/secret 계열 필드가 `***`로 표시되는지 확인한다.

현재 보안 기본값으로 raw payload hex는 저장하지 않는다. 패킷별 허용 목록과 추가 마스킹 정책이
정해진 뒤 `NetworkDebugStream`에서 제한적으로 활성화해야 한다.
