# Development Log

이 저장소에서 일어난 **실질적 변경**을 시간순으로 짧게 남깁니다. 최신 항목이 위입니다.
자세한 맥락과 검증 내역은 `HANDOFF.md`, 현재 상태는 `CURRENT_STATE.md`에 있습니다.

한 줄 형식: `날짜 — 영역 — 무엇을 왜 (검증 여부)`

> 프로토타입 시절(팀 저장소 이전)의 로그는 `Archive/Prototype/Dev/DEV_LOG.md`에
> 보존돼 있습니다. 그 로그의 파일 경로는 이 저장소에 적용되지 않습니다.

---

## 2026-09

- **2026-09-07 — 캐릭터 — 5종을 콘셉트 시트와 수치 대조해 형태·비율·색을 전면 보정.**
  시트와 렌더를 같은 높이로 리사이즈해 목을 검출하고 머리·몸 비율을 재는 방식으로
  네 가지를 고쳤다. (1) 5종이 같은 얼굴이던 문제 — 눈 좌표를 손으로 적지 않고
  `FACE_LAYOUT` 비율에서 계산, 곡면 위에 눕히는 `head_point` 신설. (2) 주둥이가
  "붙인 공"으로 보이던 문제 — `ellipsoid`가 셰이딩을 강제로 부드럽게 칠하던 것이 원인.
  (3) 귀·모자 — Pig 귀가 머리 옆면 판이었고 Cat·Bunny 챙이 모자 안에 파묻혀 있었다.
  (4) 두상·몸 비율 — 종별 `HEAD_EXPONENT`/`HEAD_SCALE`/`BODY_SCALE` 도입.
  Dog 몸통 평균폭이 시트 .309 대비 .440 이었던 것이 .308 로 맞았다.
  *(검증: 4방향 + Walk 렌더, FBX 5종 전수 통과. Unity Play Mode 는 미실행.)*
- **2026-09-07 — 리깅 — 늘어진 귀 고정 방식을 좌표 박스에서 정점 그룹으로 교체.**
  Dog 귀를 시트 길이(z 1.57~0.66)로 늘리자 `rigid_boxes` 범위가 팔과 겹쳐 어떤
  임계값으로도 가를 수 없게 됐다. 만들 때 `__head_rigid` 정점 그룹으로 표시하고
  `bind_weights(rigid_group=...)`가 그대로 읽는다. `rigid_boxes`·`HANGING_EARS` 제거.
  `BODY_SCALE` 도입에 맞춰 `scaled_bones(lateral)`로 본 좌표도 함께 축소.
  *(검증: 5종 Walk 프레임 렌더에서 전단·지연 없음.)*
- **2026-09-07 — 아트 — 미리보기 렌더 설정 오류로 팔레트를 두 번 오진.**
  Blender 4부터 기본 뷰 트랜스폼이 AgX 라 채도가 눌려 병아리 노랑이 카키로 보였다.
  `Standard`로 바꾸고 노출(900/450 → 560/280)·스페큘러(0.5 → 0.10)를 잡은 뒤에야
  비교가 가능해졌고, 실제로 틀린 값은 `orange`·`pink`·`teal`·`burgundy` 넷과
  Dog 털에 옷 색(`cream2`)을 쓴 것 하나였다.

- **2026-09-07 — 캐릭터 — 콘셉트 시트 5종을 실루엣 로프트 방식으로 재제작하고 Unity 반입.**
  타원체 적층 방식이 측면에서 계속 무너져 `Tools/Blender/silhouette_loft.py`(정면·측면 외곽선
  동시 입력)를 신설. 5종 정점 4.2k~5.9k / 18본 / 6클립. 프리팹·컨트롤러·마스크·카탈로그
  등록까지 완료. 방법은 `Docs/CONCEPT_SHEET_MODELING.md`에 문서화.
  *(검증: 4방향 렌더 + Play Mode 진입. 클립 전환·보폭·성능은 미검증 — HANDOFF 참고.)*
- **2026-09-07 — 검증 — UnityMCP로 런타임 검증 수행, 문서 오류 2건 수정.**
  EditMode 테스트 189개 실행(4개 실패 — 헤더 규격 2건, 이동 로직 2건),
  Play Mode에서 Start→Lobby→WaitingRoom→InGame→Ending 전 구간 전이 성공(에러 0건),
  Windows64 개발 빌드 실행. 문서의 "8바이트 헤더" 단정과 "AppFlowManager가 씬 전이를
  담당"이 사실과 달라 수정. **`PACKET_SPEC.md`와 코드의 헤더 규격 불일치는 팀 결정 필요.**
  *(검증: 실제 실행. 서버 미기동이라 사용자 흐름·동기화는 여전히 미확인.)*
- **2026-09-07 — 캐릭터 아트 — 콘셉트 시트 기반 Dog/Cat/Chick/Bunny/Pig 5종의 신규
  경량 메시·18본 리그·FBX 제작.** 기존 Bunny/BlackCat 메시 재사용 없음. 공통 체형
  1차 시안은 폐기하고 Dog V2 기준의 종별 독립 실루엣과 부드러운 스킨 셰이딩으로 재제작.
  각 FBX에 Walk/Idle/Carry/Draw/HoldItem/PickUp 6액션 포함.
  *(검증: Blender 5.1 재임포트 및 정지/걷기 렌더. Unity Play Mode는 미실행.)*
- **2026-09-07 — 에셋 — 신규 임포트 팩 5종(622MB)을 `ThirdParty/` 아래로 이동 완료.**
  `Client/.gitignore`에 원본·목적지 양쪽 규칙 추가, `ThirdPartyPackRelocator` 이동
  목록에 5건 등록(`asset_store` 껍데기 제거 포함) 후 Unity에서 실행.
  Dry Run 성공 5/실패 0, 본 실행 후 Console 에러 0건, 고아 `.meta` 0건, GUID 유지.
  *(검증: Unity Console + 파일시스템 + `git check-ignore`. 빌드·테스트는 미실행.)*
- **2026-09-07 — 문서 — 루트에 있던 `AGENTS.md`/`CLAUDE.md`/`ProjectDocs/`를 `Client/`
  아래로 이동.** `Client/AGENTS.md`, `Client/CLAUDE.md`, `Client/Docs/Project/`.
  두 진입점 문서를 클라이언트 범위로 재작성(서버 규칙은 `Server/AGENTS.md` 포인터로 축소).
  본문 경로와 상대 링크 전면 갱신, 저장소 루트는 무변경으로 복구.
- **2026-09-07 — 문서 — 프로토타입 워크스페이스의 에이전트 지침과 `Client/Docs/Project/`를 이
  저장소로 이관.** 루트 `AGENTS.md`/`CLAUDE.md` 신규 작성, `Client/Docs/Project/` 신설(Design·
  Technical·Templates 이관, Dev 3종 신규 작성, 프로토타입 문서는 `Archive/Prototype/`에
  배너 붙여 보존), `Client/Docs/PROJECT_STRUCTURE.md`를 실제 `Assets/Game/` 구조로 교체.
  바이너리(.docx·이미지·SourceModels 98MB 중 대부분)는 이관하지 않음.
  *(검증: 파일 시스템 확인만. Unity·서버 미실행.)*
- **2026-09-07 — 문서 — 위 이관 결과 재검증 및 사실 오류 6건 수정.** 아카이브 무결성
  (줄 수 대조), 원문 동일성(`cmp`), 상대 링크 전수 검사(깨짐 0건), 씬↔진입점 GUID 대조
  (7/7)를 수행. 서드파티 커밋 정책(`ThirdPartyUsed/`), Fusion 파일 수(5→6),
  `FusionSceneLoader` 성격, Unity 다운그레이드 미확인 주장, Start 씬 진입점,
  빌드 등록 씬·테스트 개수를 수정. 상세는 `HANDOFF.md`.
  *(검증: 정적 확인만. 여전히 Unity·서버 미실행.)*
