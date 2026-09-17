# SSketch Day Theme UI Assets

이 폴더는 합쳐진 시안 이미지가 아니라, Unity UI에 개별 적용할 수 있도록 분리한 투명 PNG 에셋 모음입니다.

## 창 프레임

- `window_create_room_blank.png` — 방 만들기 전용 세로형 창
- `window_frame_9slice.png` — 방 목록과 공통 팝업에 사용하는 범용 9-slice 창
- `window_password_modal_blank.png` — 비밀방 비밀번호 입력 모달

`window_frame_9slice.png`는 Unity Sprite Editor에서 테두리를 보존하는 9-slice로 설정한 뒤, 방 목록에서는 가로로 넓혀 사용합니다. 이 방식이면 좌측 로고와 메뉴 영역을 줄이지 않고 화면 위에 넓은 목록 창을 배치할 수 있습니다.

## 버튼과 입력 요소

- `button_wood_blank.png` — 기본 버튼
- `button_wood_hover.png` — 포인터 오버 상태
- `button_wood_pressed.png` — 눌림 상태
- `input_paper_blank.png` — 방 이름, 방 코드, 비밀번호 입력칸
- `selector_paper_arrows_blank.png` — 3/5라운드 및 공개/비공개 선택기
- `room_row_paper_blank.png` — 방 목록의 한 행
- `status_chip_tintable.png` — 상태 표시 칩
- `scrollbar_vertical.png` — 세로 스크롤바

비활성 버튼과 비활성 비밀번호 입력칸은 별도 이미지 대신 기본 스프라이트의 `Image.color`와 알파값을 낮춰 표현합니다. 상태 칩도 하나의 스프라이트에 색상만 적용합니다.

권장 색상:

- 대기 중: `#C8D8A9`
- 게임 중: `#D7A397`
- 비활성: RGB 70~80%, Alpha 55~65%

## 아이콘

- `icon_lock.png` — 비밀방 표시
- `icon_search.png` — 방 코드 검색
- `icon_refresh.png` — 목록 새로고침
- `icon_back.png` — 뒤로 가기
- `icon_play.png` — 방 만들기/진입

공개방은 자물쇠 아이콘을 숨기고, 비밀방일 때만 `icon_lock.png`를 표시합니다.

## 텍스트 적용

이미지에는 문구를 굽지 않았습니다. 프로젝트에 이미 포함된 다음 글꼴을 TextMesh Pro로 올려 사용합니다.

- `Client/Assets/Game/Shared/Fonts/Resources/Fonts/StartFont SDF.asset`

방 목록 열 구성은 다음 순서를 권장합니다.

`비밀방 여부 | 방 제목 | 라운드 | 인원 | 방 상태`

- 인원은 항상 `현재 인원/4` 형식
- 라운드는 `3R` 또는 `5R`
- 상태는 `대기 중` 또는 `게임 중`

## Unity 가져오기

PNG 공통 설정:

- Texture Type: `Sprite (2D and UI)`
- Sprite Mode: `Single`
- Mesh Type: `Full Rect`
- Alpha Is Transparency: 활성화
- Filter Mode: `Bilinear`
- Compression: `None` 또는 `High Quality`

프레임, 버튼, 입력칸, 선택기, 방 목록 행, 상태 칩은 `Image Type: Sliced`를 권장합니다. 아이콘은 `Image Type: Simple`과 `Preserve Aspect`를 사용합니다.

## 검증

이 폴더의 PNG는 모서리 알파값을 검사했습니다. 생성 과정에서 체크무늬가 실제 배경으로 굳은 파일은 제거했으며, 이 폴더에는 투명 배경으로 사용할 수 있는 파일만 남겼습니다.
