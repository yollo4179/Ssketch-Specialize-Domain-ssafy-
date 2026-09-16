# Woodland UI v9 적용 인계 가이드

2026-09-17 · 에셋 브랜치 `feat/ingame-ui-assets` · 통합된 develop `bfd56c7b`.

## 범위 제외 — 수정하지 않을 화면

방 목록, 코드 입장, 코드 입장 오류 UI는 이미 완료된 별도 작업이다.
이 에셋의 교체·전달·생성·검증 대상에서 제외한다. 기존 UI_RoomJoin, MainMenuEntryPoint와
방 목록 프리팹·레이아웃·오류 표시를 변경하지 않는다. 대기실의 방 코드 **표시**와는 구분한다.

## 먼저 알아둘 점

이 작업은 **Unity에 바로 임포트되는 PNG 42개와 시각 전용 프리팹 10개**까지다.
프리팹을 씬에 놓기만 하면 기존 OnGUI가 자동 교체되거나 버튼이 동작하지는 않는다.
기존 게임 규칙·패킷·입력은 유지하고, 현재 UI 컨트롤러가 새 프리팹의 표시를 갱신하도록 연결해야 한다.
전체 평가/결과/설정 화면까지 구현된 세트가 아니며, 종료 에셋은 이동 버튼 영역만 포함한다.

`890e9335`는 develop 병합 커밋이며 에셋 커밋이 아니다.
다른 작업자는 `feat/ingame-ui-assets`의 최신 에셋 커밋까지 checkout/pull한 뒤 적용한다.
에셋 커밋에는 관련 코드·문서만 포함하며 기존 캐릭터/무기/폰트 캐시 변경은 별도로 보존한다.
로컬 수정이 있으면 먼저 보존하고 공유 브랜치를 강제 reset하지 않는다.

## 1. 전달할 파일

- `Assets/Game/UI/Shared/Textures/Woodland/` 전체 PNG·메타·manifest와 상위 폴더 메타.
- `Assets/Game/UI/InGame/Prefabs/Visuals/` 전체 및 메타.
- `Assets/Game/UI/WaitingRoom/Prefabs/Visuals/` 전체 및 메타.
- `Assets/Game/UI/Ending/Prefabs/Visuals/` 전체 및 메타.
- `Assets/Game/Tools/Editor/InGameHudArtBuilder.cs`, `FrontendUiArtBuilder.cs`, `UiArtPreviewRenderer.cs` 및 메타.
- `Assets/Game/UI/InGame/README.md`, 이 인계 문서.
- 재현/검토용 `Art/UI/Prototypes/InGameHUD/`: exporter, v8-art, v8/v9 CSS·JS,
  HTML, 갤러리, 검증 스크립트/JSON, v9 PNG와 참조하는 월드 캡처.
  HTML의 상대 경로를 유지한다. Unity 에셋 자체에는 Art 폴더가 런타임 의존성이 아니다.
  단 Editor 생성/미리보기 도구는 Art 폴더가 필요하다.

공용 Regular/Bold TMP 폰트는 원래 프로젝트 것을 참조한다. 새 폰트로 교체하거나 GUID를 재생성하지 않는다.
미리보기 중 공용 폰트 캐시는 사용자 승인으로 갱신될 수 있었다. 폰트 변경을 신규 에셋과 무조건 함께
커밋하지 말고 기존 사용자 변경과 구분하여 검토한다. PF_NukeButton/캐릭터 controller/기존 PNG 메타 등
이번 에셋과 무관한 dirty 변경도 그대로 남아 있으므로 선별한다. PNG는 Git LFS로 전달한다.

## 2. Unity에서 열기

1. 전달받은 브랜치에 최신 develop 반영 여부를 확인한다. 프로젝트 기준 Unity는 **6000.3.22f1**이다.
2. Client 프로젝트를 열고 컴파일·임포트 완료를 기다린다. 누락 Sprite/Font/Script가 없는지 확인한다.
3. `Art/UI/Prototypes/InGameHUD/unity-assets-gallery.html`을 먼저 열어 목표 배치를 확인한다.
4. 해당 기능의 기존 UIRoot/ScreenUI 소유 프리팹 아래에 Visuals를 **중첩**한다.
   직접 수정이 필요하면 Prefab Variant나 별도 화면 소유 프리팹을 만든다.
5. CanvasScaler 기준은 1920×1080, Match 0.5, Reference PPU 100, 자식 scale=1.
   정확한 10종 크기·좌표·anchor 전환은 `Assets/Game/UI/InGame/README.md` 표를 따른다.

**에셋이 이미 만들어져 있으므로 처음 적용할 때 Build 메뉴를 실행할 필요가 없다.**
Build Develop UI Extensions는 생성된 Visuals를 덮어쓴다. 수동 변경 후에는 함부로 실행하지 않는다.

## 3. 화면별 연결 순서

| 화면 | 현재 동작 소유 | 새 표시 연결 |
| --- | --- | --- |
| 대기실 | `UI/Derived/UI_WaitingRoom.cs`, `UI_WaitingRoomPlayerRow`, `WaitingRoomEntryPoint` | RosterVisual 및 독립 RoomCodeVisual |
| 음성/채팅 | `UI/Derived/UI_RoomVoice.cs`, `UI_RoomChat.cs` | VoiceVisual/ChatVisual의 상태·입력·전송 |
| 그리기 | `Features/Drawing/Runtime/CanvasPainter.cs`, 현재 팔레트/입력 소유 코드 | Palette/Toolbar/Session/Finish 표시 |
| 종료 이동 | `App/Runtime/EntryPoints/EndingEntryPoint.cs` | EndingNavigationVisual의 두 이동 버튼 |

### 대기실·음성·채팅

- Tab은 참가자 본문 `RosterExpandedBody`만 접고 헤더/방 코드/음성/채팅은 유지한다.
- 샘플 이름·인원·준비·스킨은 실제 데이터로 교체한다. 강퇴는 방장만, 본인·빈 자리 제외,
  요청 처리 중 비활성. 기존 row 이벤트 구독/해제 경로를 유지한다.
- 현재 `UI_WaitingRoom`은 SerializeField 참조와 런타임 배치/방 코드 생성 코드가 있다.
  새 프리팹을 넣은 뒤 기존 자동 생성 패널이 중복되지 않게 수정하고 필수 참조를 다시 연결한다.
  기존 참조/초기화 방식을 확인하고 연결한다.
- 준비/시작/스킨/퇴장은 월드 PadBase 계열 소유다. HUD에 같은 기능을 중복 구현하지 않는다.
- 음성은 연결된 경우만 V 토글. 드래그 동작 유지. 채팅은 기존 TMP_InputField, 포커스 및 전송 경로 유지.
  이름과 메시지는 외부 데이터이므로 기존 rich text/길이/이스케이프 정책도 확인한다.

### 그리기·QTE

- Visual 프리팹은 입력을 받지 않는다. 실제 클릭하는 팔레트 슬롯에만 Button/레이캐스트를 추가한다.
  선택 링/체크/키 힌트·툴바·굵기 예시는 표시 전용으로 두어 화판 입력을 가로채지 않는다.
- `ColorSlot_1..8`의 색과 실제 팔레트 인덱스를 맞춘다. B/X/휠/Ctrl+Z/F 문구는 현재 InputAction 표시값으로 갱신한다.
- 편집 진입/종료, 커서 해제, 움직임 잠금, 시점 고정은 CanvasPainter의 기존 흐름을 따른다.
  PlayerCameraController의 디더 투명화나 카메라 동작을 UI 코드로 중복 구현하지 않는다.
- SessionVisual은 우측, 화구는 좌측, FinishVisual은 하단으로 배치한다.
  긴 주제는 두 줄, 더 길면 패널 높이와 아래 진행/알림 위치를 같이 늘린다. 말줄임 금지.
- QTE의 기존 키 배열/제한 시간/실패 규칙을 유지하며 완료/다음/대기 스프라이트만 전환한다.
  HTML의 취소/연습 동작을 검토 없이 실제 게임 규칙으로 옮기지 않는다.

### 종료 이동

- `EndingEntryPoint`의 `ReturnToWaitingRoom`, `ReturnToMainMenu`는 현재 private 메서드다.
  기존 소유 코드에서 UI 이벤트를 구독하거나 최소한의 요청 진입점을 제공한다. Inspector에서 바로 연결된다고 가정하지 않는다.
- Enter는 대기방만, 메인화면은 별도 클릭. `AcceptsInput`의 초기 1.5초 잠금과 `_leaving` 가드를 모두 유지한다.
- 결과·순위 렌더는 이번 이동 프리팹에 없으므로 그대로 둔다. 새 버튼 연결 후에만
  기존 `DrawNavigationButtons` 경로를 제거/분기하여 중복 클릭 영역을 없앤다.

## 4. 이식 완료 체크리스트

- 720p/1080p/1440p에서 글자·프레임 넘침, 클릭 영역, 선택 링 확인. 16:9 외 화면비는 별도 확인.
- 기존 OnGUI는 대응 새 표시와 기능이 검증된 부분만 숨긴다. 화면별로 한 번에 교체하지 않는다.
- Tab 접힘, 방장·일반 참가자, 빈 자리, 강퇴 처리 중, 음성 끊김, 긴 닉네임, 채팅 입력 중 게임 키 차단.
- 낮/밤 편집 진입·종료, 재입장 시 그림 유지, 카메라 복귀, 여러 플레이어가 가릴 때 투명화.
- 팔레트 클릭/1~8, B/X/휠/Ctrl+Z, F 종료와 실제 화판 입력이 충돌하지 않는지 확인.
- QTE 성공/실패/시간 종료, 평가 진입/종료 등 기존 입력 회귀.
- 모든 라운드 종료 직후 1.5초 잠금, Enter 대기방, 메인화면 이동, 연타·동시 입력 중복 요청 방지.
- 이벤트 구독 해제, 재입장 중복 패널 없음, Console 오류 없음, 실제 Player 빌드 및 서버 왕복 확인.

현재 완료된 검증은 Unity 렌더 **15개**, HTML 검사 **189개**, 기존 34개 스프라이트 GUID 유지다.
실제 멀티플레이·음성·네트워크 왕복·신규 버튼 연결·Player 빌드는 적용 작업자의 검증 범위다.
범위 제외 후 Unity 15개 렌더와 Sprite/기본 3종 참조 검사를 다시 통과했다.
