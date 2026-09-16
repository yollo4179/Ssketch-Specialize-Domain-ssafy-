# Woodland UI — Unity 에셋 v9

2026-09-17 · `feat/ingame-ui-assets` · develop `bfd56c7b` 반영(병합 `890e9335`).
승인된 새 목재/종이/넓은 팔레트를 분리한 **시각 전용 에셋**이다.
MainPage/RoomBrowser PNG 복사 없이 제작했다. 공용 문화재돌봄체와 붓 아이콘 형태는 유지한다.
현재 게임의 OnGUI·서비스·입력을 대체한 완성 UI는 아니다.

다른 작업자 적용 순서: `Docs/UI/WOODLAND_UI_INTEGRATION.md`.
다른 PC에서는 `feat/ingame-ui-assets`의 에셋 커밋까지 받는다. 이전 develop 병합 커밋만 받아서는 안 된다.

**범위 제외:** 방 목록·코드 입장·코드 입장 오류는 이미 완료된 별도 UI다. 기존 구현을 수정하거나 이식하지 않는다.

## 산출물과 배치

- `Assets/Game/UI/Shared/Textures/Woodland`: 투명 PNG **42개**, Sprite 메타, `sprites.json`.
  여러 화면이 공유하므로 기존 InGame 위치에서 Unity AssetDatabase로 이동했다. 기존 GUID 유지.
- 기능별 `Prefabs/Visuals`: **10개**. 텍스트, 선택 상태, 키 힌트는 별도 자식이다.
- 갤러리: `Art/UI/Prototypes/InGameHUD/unity-assets-gallery.html`.
- 조작 시안: 같은 폴더 `ingame-hud-prototype.html?scene=draw&sample=1`.

좌표는 1920×1080에서 좌상단 기준. 루트/자식 anchor/pivot=Top-Left, scale=(1,1,1).

| 기능 폴더 | 프리팹 | 크기 | 좌표 |
| --- | --- | --- | --- |
| InGame | PF_InGamePaletteVisual | 320×342 | 32,202 |
| InGame | PF_InGameDrawingToolbarVisual | 320×484 | 32,564 |
| InGame | PF_InGameQteVisual | 520×112 | 700,872 |
| InGame | PF_DrawingSessionVisual | 420×278 | 1468,24 |
| InGame | PF_DrawingFinishVisual | 248×52 | 836,1016 |
| WaitingRoom | PF_WaitingRoomRosterVisual | 880×484 | 520,24 |
| WaitingRoom | PF_RoomCodeVisual | 340×60 | 1548,24 |
| WaitingRoom | PF_RoomVoiceVisual | 440×350 | 32,24 |
| WaitingRoom | PF_RoomChatVisual | 400×344 | 1488,704 |
| Ending | PF_EndingNavigationVisual | 620×128 | 650,920 |

CanvasScaler: Scale With Screen Size / 1920×1080 / Match 0.5 / Reference PPU **100**.
프리팹 자체 Canvas는 없다. 실제 연결 시 좌측 화구는 Left-Bottom, 상태는 Right-Top,
종료/QTE는 Center-Bottom 컨테이너에 배치한다. 16:9 외 화면비는 별도 검증 대상이다.
고정 시점의 실제 그림 면은 x=31.56~68.44%, y=7.63~92.37%였다.
그리기 상태/주제를 우측으로 옮기고 F 종료 하단 여백만 **12px**로 두어 그림 면을 비웠다.
주제는 말줄임 없이 두 줄 표시. 두 줄을 넘는 서버 주제는 부모 높이와 후속 패널 위치도 함께 늘려야 한다.

## 임포트

Sprite Single / Full Rect / PPU **200** / Alpha Is Transparency / Bilinear / Clamp.
Mip Maps Off / NPOT None / Compression None. 출시용 압축/Atlas 최적화 전 상태다.
PNG는 Git LFS 대상이며 `.meta`를 함께 유지한다. SetNativeSize 대신 위 논리 크기를 사용한다.
목재 640×320, 종이 640×320, 팔레트 640×600 (2배 래스터).
목재 border=40, 종이=36, 키캡/상태 바탕=24, rounded-white=12 (사방, 원본 픽셀).
작은 프레임은 pixelsPerUnitMultiplier로 테두리만 조정한다. 팔레트/아이콘은 Simple.
팔레트 엄지 홈은 음영 표현이며 투명 구멍은 아니다.

구성: 목재/종이/팔레트 3 + 물감 8 + 선택 링 1 + 키캡/도구/QTE/강조/인셋 8 + 틴트 바탕 2 + 아이콘 20.
v9 추가 아이콘: home, key, users, mic, mic-muted, chevron, refresh, camera.

## develop 동작과 연결 경계

모든 Graphic의 Raycast Target은 꺼져 있다. Button, EventSystem, Canvas, GraphicRaycaster,
게임 서비스, 자동 등록 코드를 넣지 않았다. 실제 연결은 기존 enum 바인딩/코드 리스너 규칙을 따른다.

- 팔레트 PaletteBoard/ColorSlot_1..8: Paint/SelectedRing/SelectedCheck/KeyHint 분리.
  실제 클릭 연결 시 슬롯에만 Button/레이캐스트를 추가한다.
- 도구 카드는 B/X/휠/Ctrl+Z 상태 표시다. 클릭 툴바로 조작을 바꾸지 않는다. 키 표시는 실제 바인딩으로 갱신한다.
- QTE는 완료/다음/대기 표시만 포함한다. 키 배열·시간·성패는 기존 컨트롤러 소유.
- 대기실: Tab은 RosterExpandedBody만 접기. 방 코드/음성/채팅은 독립적으로 유지.
  강퇴는 방장에게만, 본인/빈 자리 제외, 처리 중 비활성. 현재 시안은 방장 시점 예시다.
  준비/캐릭터 변경/시작/퇴장은 기존 월드 패드 소유. 화면에 중복 퇴장 버튼을 추가하지 않는다.
  음성 V 토글, 연결 상태, 드래그, 채팅 전송·입력 포커스는 기존 컨트롤러에 연결해야 한다.
- 종료: Enter=대기방 / 메인화면=별도 버튼. 초기 입력 잠금 1.5초와 _leaving 중복 차단 유지.
  이번 종료 프리팹은 **이동 버튼 영역만**이며 전체 결과/순위/작품 화면은 포함하지 않는다.
- CanvasPainter와 PlayerCameraController의 낮/밤 공통 편집, 고정 시점, 움직임 잠금,
  캐릭터 디더 투명화는 develop 동작을 그대로 사용한다. UI 에셋에서 재구현하지 않는다.

평가/메뉴/알림 등 전체 HUD의 런타임 이식은 후속 단계다. 공용 프레임으로 조립할 수 있으나
이번 10개 프리팹에 모든 상태별 화면이 포함된 것은 아니다.

## 재생성·검증

1. PNG 수정 시 Art 폴더 export-unity-ui-assets.cjs 실행 (Playwright/Chrome 필요).
2. Unity 메뉴 Tools > SSketch > InGame HUD Art > Build Develop UI Extensions (총 10개 재생성).
3. Validate: Sprite 설정과 기본 3종의 참조/입력 컴포넌트 검사.
4. Render All Develop UI Previews: 5상태 × 720p/1080p/1440p = **15개** 실제 uGUI 렌더.
   TMP 넘침/누락 참조/스크립트/그림 면 가림 검사. 보고서 unity-v9-verification.json.
5. node verify-hud.cjs <node_modules>: HTML 입력/레이아웃 회귀 검사.

**Build는 생성된 Visuals 프리팹을 덮어쓴다.** 수동 수정본에는 실행하지 말고 Variant 또는 중첩 프리팹을 사용한다.
씬 저장/전역 SaveAssets/공용 폰트 재생성은 호출하지 않는다. 미리보기는 임시 TMP 폰트를 사용한다.
Unity 공용 TMP 캐시 갱신은 사용자 승인 후 허용했으며 기존 변경을 되돌리지 않았다.
이전 ToolName/RemainingTime 세로 여백 수정도 프리팹에 반영·렌더 확인했다.

Play Mode에서 실제 소유 화판 편집 진입/종료, 커서 해제, 고정 카메라 면적을 확인했다.
멀티플레이어 투명화 재현, 마이크/네트워크 왕복, 신규 UI 버튼 연결, Player 빌드는 미검증이다.
그리기 배경은 실제 카메라 캡처이며 나머지는 배치 확인용 단색 배경이다.
