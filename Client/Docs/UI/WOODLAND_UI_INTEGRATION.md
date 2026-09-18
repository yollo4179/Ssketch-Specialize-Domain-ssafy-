# Woodland UI v9 적용 인계 가이드

## 2026-09-18 — 평가 입력 UI 실제 적용

머지 준비: 최신 `origin/develop fc9896bf`에서 `feat/morning-review-ui`를 생성했다.
기존 `feat/ingame-ui-assets`는 develop에 병합 완료되어 재사용하지 않는다.
새 브랜치의 평가 코드/프리팹/도구/검증 자료만 함께 받는다. 별도 로컬 v10 시안과 공용 폰트 캐시는 이 MR에서 제외한다.
최신 기준 재검증: 평가 3개 suite 32/32, 기본 HTML 25검사 통과. 서버 Debug x64 빌드 완료(기존 C4828 경고).
확대 검사 50개 중 `ReviewGalleryTests.평가_자리의_강조_대상은_콜라이더_앵커가_아니라_실제_그림이다`에서
NullReferenceException 발생. 해당 테스트/그림 런타임은 develop 원본이며 이번 MR에서 변경하지 않았다.
전체 검사 통과로 간주하지 않으며 이 항목과 아래 폰트/서버 왕복 검증은 Draft MR 해제 전 확인한다.

원격 develop `e3e6fa19`와 작업 HEAD `15b81b02`의 평가 코드는 동일했다. 사용자 승인으로 단일 그림 평가를 유지했다.
아래 시각 전용 6종 안내와 별개로 **평가 입력 카드만 실제 런타임 적용**했다. 결과 컷신/정산/방 목록/대기실은 미변경.

### 다른 작업자의 적용 순서

1. `UI/Derived/UI_MorningReview.cs`와 `UI/Prefabs/UI_MorningReview.prefab` 및 기존 meta를 **함께** 받는다.
   코드만 받으면 새 `CommentCountLabel` 바인딩이 없어 초기화에 실패한다.
2. 의존 에셋은 `UI/Shared/Textures/Woodland/` Sprite와 기존 `Shared/Fonts/Resources/Fonts/HeritageCare SDF.asset`.
   메타/GUID를 보존한다. 새 Canvas나 평가 카드를 씬에 추가하지 않는다.
3. 기존 PrefabCatalog의 MORNING_REVIEW는 같은 GUID `cd1a6e8c2d45a364fa8253b0c295da47`을 참조한다.
   MorningReviewStage → PrefabFactory → UIManager 경로로 적용되므로 씬/카탈로그 재연결이 필요 없다.
4. 아침에 그림 앞 E → 점수/한줄평 → 등록 후 닫힘 → 같은 그림 E로 수정 → 입력 중 ESC 닫기를 확인한다.
   0~10 정수/기본 5/60자/작성자 비공개/단일 그림/기존 서버 제출 및 페이즈 흐름을 유지했다.
5. 재현: `Tools > SSketch > Evaluation > Render and Verify Review`.
   Editor 렌더에만 `Art/UI/Prototypes/InGameHUD/review-sample-painting.png`, `prototype-background-clean.png`가 필요하다.
   제품은 이 샘플이 아닌 실제 PaintingSurface.Texture를 표시한다.

### 레이아웃 재편집

- 생성 원본: `Tools/Editor/MorningReviewArtBuilder.cs`. `Apply Woodland Review Style` 메뉴는 스타일을 다시 굽는다.
  수동 수정은 덮이므로 먼저 생성기에 반영한다. 기존 프리팹 GUID/입력 컴포넌트 참조를 유지한다.
- 1920×1080/Match .5 기준 1120×760, 주제 2줄 공간, 그림과 입력 종이 높이를 통일했다.
- 입력 종이 좌우 24/상하 8px, 그림 매트 좌우 16/상하 10px 안전 여백 및 컨트롤/라벨 간 겹침을 검사한다.
  버튼과 안내는 종이 내부에 포함한다. PreviewBounds의 FitInParent로 그림 종횡비를 유지한다.
- 한줄평은 60자를 화면에서 줄바꿈 표시하며 Enter는 입력 확정이다. 동적 문구는 TMP 평문이다.
- 슬라이더 트랙 전체 48px 높이가 클릭 영역이다. 장식은 raycast를 받지 않는다.
- 기존 신규 제작 Woodland 키트/공용 HeritageCare 사용. MainPage/RoomBrowser 아트 재사용 없음.

### 검증 범위

- Unity 15렌더: 1280×720, 1920×1080, 2560×1440, 1280×960, 2560×1080 × 기본/긴 주제+60자/빈 그림.
  결과는 `review-unity-verification.json`, `review-unity-*.png`. 글자 넘침/잘림/누락 스크립트/화면 이탈/내부 여백/겹침 검사.
- EditMode: MorningReviewUITests, PaintingReviewTests, ReviewSubmissionTests **32/32 통과**. 기존 Collider 없는 테스트 그림 생성 보정.
- 격리 임시 씬의 실제 Play Mode: GraphicRaycaster 트랙 클릭 8점, 80자 입력→60자 제한, 제출 이벤트/창 닫힘/입력 차단 해제,
  QA 재오픈 시 값 복원/평가 수정 표시, 가상 Keyboard ESC 닫힘 확인. 제품 Stage의 제출 후 닫힘은 변경하지 않았다.
- HTML의 이전/다음/자동 이동/100자 입력 제거. `node verify-review-ui.cjs <node_modules>` 기본 25검사.
  이전 로컬 크레용 예시까지 포함한 49검사는 `--include-crayon` 옵션이며 해당 시안은 별도 미커밋 작업이다.
  옛 v8~v10 검증 JSON/목록 평가 전제 스크립트는 과거 기록이며 현 평가 검증에 쓰지 않는다.
- 미검증: 실서버/다중 클라이언트 왕복, 인게임 전체 페이즈 E2E, 한국어 OS IME 조합 입력, Player 빌드.
  StartScene/Play Off/dirty=false 복원. 기존 무관한 변경/공용 폰트 캐시 보존. 평가 변경만 새 브랜치로 전달한다.
- 남은 환경 이슈: 검증 후 공용 HeritageCare SDF.asset에 `NativeFormatImporter generated inconsistent result` 오류가 기록됐다.
  해당 에셋만 ForceUpdate 재임포트해도 재발한다. 폰트/atlas/원본 참조는 존재하고 최종 렌더/32테스트/Play 입력은 통과했다.
  기존 dirty 폰트 변경을 보존하기 위해 캐시 초기화·에셋 재생성·Library 삭제는 하지 않았다. 배포 전 별도 확인 필요.

2026-09-17 · 에셋 브랜치 `feat/ingame-ui-assets` · 통합된 develop `bfd56c7b`.

## 범위 제외 — 수정하지 않을 화면

방 목록, 코드 입장, 코드 입장 오류 UI는 이미 완료된 별도 작업이다.
이 에셋의 교체·전달·생성·검증 대상에서 제외한다. 기존 UI_RoomJoin, MainMenuEntryPoint와
방 목록 프리팹·레이아웃·오류 표시를 변경하지 않는다.

**대기실**(참가자 목록·방 코드·음성·채팅)도 제외한다. develop 구현(`UI_WaitingRoom` 등,
`Resources/Art/UI/Extra` 아트, 방 나가기는 ESC 공통 메뉴)이 기준이며 다른 작업자가 맡는다.
목재 대기실 시안 프리팹 4개와 생성·미리보기 코드는 2026-09-18 제거했다.

## 먼저 알아둘 점

이 작업은 **Unity에 바로 임포트되는 PNG 42개와 시각 전용 프리팹 6개**까지다.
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
   정확한 6종 크기·좌표·anchor 전환은 `Assets/Game/UI/InGame/README.md` 표를 따른다.

**에셋이 이미 만들어져 있으므로 처음 적용할 때 Build 메뉴를 실행할 필요가 없다.**
Build Develop UI Extensions는 생성된 Visuals를 덮어쓴다. 수동 변경 후에는 함부로 실행하지 않는다.

## 3. 화면별 연결 순서

| 화면 | 현재 동작 소유 | 새 표시 연결 |
| --- | --- | --- |
| 그리기 | `Features/Drawing/Runtime/CanvasPainter.cs`, 현재 팔레트/입력 소유 코드 | Palette/Toolbar/Session/Finish 표시 |
| 종료 이동 | `App/Runtime/EntryPoints/EndingEntryPoint.cs` | EndingNavigationVisual의 두 이동 버튼 |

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
- 낮/밤 편집 진입·종료, 재입장 시 그림 유지, 카메라 복귀, 여러 플레이어가 가릴 때 투명화.
- 팔레트 클릭/1~8, B/X/휠/Ctrl+Z, F 종료와 실제 화판 입력이 충돌하지 않는지 확인.
- QTE 성공/실패/시간 종료, 평가 진입/종료 등 기존 입력 회귀.
- 모든 라운드 종료 직후 1.5초 잠금, Enter 대기방, 메인화면 이동, 연타·동시 입력 중복 요청 방지.
- 이벤트 구독 해제, 재입장 중복 패널 없음, Console 오류 없음, 실제 Player 빌드 및 서버 왕복 확인.

현재 완료된 검증은 Unity 렌더 **15개**, HTML 검사 **189개**, 기존 34개 스프라이트 GUID 유지다.
실제 멀티플레이·네트워크 왕복·신규 버튼 연결·Player 빌드는 적용 작업자의 검증 범위다.
범위 제외 후 Unity 15개 렌더와 Sprite/기본 3종 참조 검사를 다시 통과했다.
위 15개는 대기실 6개를 포함한 결과다. 2026-09-18 대기실 제거 후 렌더(9개 예상)는 아직 재실행하지 않았다.
