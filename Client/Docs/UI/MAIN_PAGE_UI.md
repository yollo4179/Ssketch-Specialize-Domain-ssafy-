# SSketch 메인페이지 UI 제작 명세

## 1. 참고 자료

- `Client/Art/UI/MAIN_PAGE.png`: 메인 메뉴의 좌측 종이 메뉴와 우측 스케치북 구도
- `Client/Art/UI/ROOM_LIST.png`: 목재 프레임, 종이 리스트, 팔레트·붓 장식의 재질 방향

참고 이미지는 레이아웃과 분위기만 사용한다. 이미지 내부의 로고, 타 게임 화면,
문구와 개별 그래픽은 복사하지 않는다.

## 2. 디자인 방향

- 콘셉트: 해 질 무렵의 숲속 화가 작업실과 그림책
- 화면 비율: 16:9, 기준 해상도 1920×1080
- 핵심 재질: 따뜻한 목재, 아이보리 종이, 손으로 칠한 물감
- 색상: parchment `#F3E4C3`, ink `#27313B`, wood `#9A6037`,
  sage `#6F8B68`, lavender `#80739B`, coral `#D96B57`
- 폰트: 프로젝트 공용 TMP 한글 폰트 사용. 본문은 짙은 잉크색, 강조는 코랄색.
- 장식은 화면 가장자리에 배치하고, 버튼과 상태 문구의 가독성을 우선한다.

## 3. 메인 화면 레이아웃

- 전체 배경: 제공 원본 `back_ground.png`를 수정 없이 사용하고 16:9 화면 전체에 표시
- 로고: 제공 원본 `Logo_dog.png`를 좌측 상단에 3:1 비율로 표시
- 메뉴: 제공 원본 `select.png`를 수정 없이 좌측 메뉴 전체 이미지로 사용한다.
  - 이미지에 포함된 여섯 나무 표지판 위에 투명 클릭 영역만 배치한다.
  - 별도의 이젤, 종이 카드 또는 TMP 메뉴 문구를 중복 표시하지 않는다.
  - 방 생성
  - 방 참가
  - 랜덤 참가
  - 설정
  - 닉네임 생성/변경
  - 나가기
- 선택 표현: 코랄색 붓 표시와 미세한 확대/색상 변화
- 환영 문구: 메뉴 카드 상단 또는 좌측 하단의 작은 종이 라벨
- 닉네임 편집: 기존 이벤트와 검증 로직을 유지한 별도 종이 카드
- 우측 스케치북: 공지, 선택 캐릭터 또는 추후 업데이트 영역으로 비워 둔다.

## 4. 방 목록 화면 방향

- 중앙에 넓은 목재 프레임과 종이 목록을 배치한다.
- 상단 탭은 `방 목록`과 `검색`으로 단순화한다.
- 방 행은 제목, 인원, 공개/비공개 상태, 참가 버튼을 포함한다.
- 팔레트와 붓은 기능보다 장식 역할이며 클릭 영역을 가리지 않는다.
- 기존 `UI_RoomJoin` 기능과 데이터 바인딩은 유지하고 시각 구조만 교체한다.

## 5. 구현 경로

- 씬: `Assets/Game/App/Scenes/StartScene.unity`
- 메인 UI 로직: `Assets/Game/UI/Derived/UI_StartBG.cs`
- 방 생성·참가 프리팹: `Assets/Game/UI/Prefabs/UI_StartRoomFlow.prefab`
- 전용 이미지: `Assets/Game/UI/StartScene/Textures/MainPage`
  - `back_ground.png`: `Client/Art/UI/main_canvas/main_canvas/back_ground.png`와 바이트 단위로 동일한 전체 배경
  - `select.png`: `Client/Art/UI/main_canvas/main_canvas/select.png`와 바이트 단위로 동일한 메뉴
  - `Logo_dog.png`: `Client/Art/UI/main_canvas/main_canvas/Logo_dog.png`와 바이트 단위로 동일한 로고
- 에디터 빌더: `Assets/Game/Tools/Editor/MainPageUIBuilder.cs`

## 6. 기능 보존 규칙

- `UI_StartBG`의 버튼/텍스트/오브젝트 이름을 변경하지 않는다.
- `MainMenuEntryPoint`의 직렬화 참조를 보존한다.
- 방 생성, 방 참가, 랜덤 참가, 닉네임, 종료 이벤트를 유지한다.
- 설정과 제작진처럼 아직 구현되지 않은 기능은 기존 동작 범위를 넘겨 임의 구현하지 않는다.
- 16:9 외 해상도에서는 `CanvasScaler`와 앵커로 안전 영역을 유지한다.

## 7. 제작 단계

1. 전용 배경과 색상 토큰 적용
2. `UI_StartBG` 좌측 종이 메뉴 재배치
3. 닉네임 카드와 상태 표시 정리
4. Play Mode에서 버튼 이벤트와 다양한 해상도 검증
5. 같은 디자인 언어로 `UI_RoomJoin` 재구성
