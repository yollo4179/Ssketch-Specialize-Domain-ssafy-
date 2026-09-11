# Client AI Guide — SSketch (S15P21D204)

이 문서는 **Unity 클라이언트(`Client/`) 작업**을 위한 에이전트 지침입니다.
사용자의 지시가 항상 이 문서보다 우선합니다.

> **경로 표기.** 이 문서의 경로는 별도 표시가 없으면 **`Client/` 기준**입니다.
> 저장소 루트를 가리킬 때만 `저장소 루트 …`라고 명시합니다.

## 범위

| 다루는 것 | 다루지 않는 것 |
|---|---|
| `Client/` 전체 — Unity 6000.3.22f1, URP, Input System | **`Server/` (C++ 서버)** — 그쪽은 `Server/AGENTS.md`가 지침이고, 문서는 `Server/docs/`에만 만듭니다. 서버 코드를 고쳐야 하면 먼저 그 문서를 읽으십시오. |
| 클라이언트 쪽 패킷 코덱 | 와이어 규격 자체 — 저장소 루트 `PACKET_SPEC.md`가 원본이며 **코드보다 우선**합니다 |

**패킷 변경은 항상 양쪽 작업입니다.** 패킷 id나 페이로드 배치를 바꾸려면
`PACKET_SPEC.md` → Unity 코덱 → C++ 코덱을 함께 고쳐야 하고, 클라이언트만 고치면
안 됩니다. 문서와 코드가 다르면 **문서를 먼저 고쳐 합의한 뒤** 양쪽 코드를 맞춥니다.

## 읽는 순서

1. `AGENTS.md` (이 문서)
2. `Docs/Project/PROJECT_OVERVIEW.md` — 제품 목표, 기술 스택, 씬 목록
3. `Docs/Project/Dev/CURRENT_STATE.md` — **실제로 무엇이 있는가**
4. 건드릴 영역을 소유한 문서:
   - 구조·네이밍 → `Docs/PROJECT_STRUCTURE.md`, `Docs/LIRI_ARCHITECTURE.md`
   - 네트워크 → `Docs/Network/`, 그리고 저장소 루트 `PACKET_SPEC.md`
   - UI → `Docs/UI_DEVELOPMENT_RULES.md`
   - 프리팹·풀링 → `Docs/PREFAB_AUTHORING_RULES.md`, `Docs/Pool.md`,
     `Docs/ASSET_MANAGEMENT_IMPLEMENTATION.md`
   - 서드파티 에셋 → `Docs/THIRD_PARTY_ASSETS.md`
   - 게임 규칙·기획 의도 → `Docs/Project/Design/GAMEPLAY_SPEC.md`
5. 다른 사람 작업을 이어받을 때 `Docs/Project/Dev/HANDOFF.md`

## 진행 중인 작업 — 낮·밤·라운드 통합 v5 (역할 B)

**지금 이 저장소에서 진행 중인 작업입니다. 무기·그림·페이즈·방 관련 코드를 건드리기
전에 반드시 아래를 먼저 읽으십시오.**

우리 팀이 맡은 역할은 **B — Unity 호스트·클라이언트**입니다. C++ 서버·공용
`PacketIdentifier`·프로토콜 manifest는 **역할 A 소유**이므로 임의로 바꾸지 않습니다.
C# DTO·씬·Prefab·Presenter가 B 소유입니다.

| 문서 | 역할 |
|---|---|
| `Docs/Project/Dev/DayNightV5/PLAN_ROLE_B.md` | **작업 순서와 완료 상태.** 단계마다 갱신 |
| `Docs/Project/Dev/DayNightV5/TROUBLESHOOTING.md` | 증상→원인→처리. 이미 겪은 함정 6종 |
| `Docs/Project/Dev/DayNightV5/CHANGELOG.md` | 무엇을 왜 바꿨는지 |
| `Docs/Project/Dev/DayNightV5/PERF_LOG.md` | 성능·캐시 측정값 (사용자가 채움) |

원본 기획은 저장소 **밖**에 있습니다 — `C:\Users\SSAFY\Desktop\SSketch_DayNight_v5\`
(`Role_B_Unity_Plan.md`, `Implementation_Plan_v5.md`, `Packet_API_Spec_v5.md`).

> 위 `DayNightV5/` 문서들은 `.gitignore` 대상인 **로컬 작업 문서**입니다. 저장소를
> 새로 clone한 사람에게는 없습니다. 팀 공유가 필요해지면 그때 추적으로 바꾸십시오.

### 작업 규칙

1. **작업 순서를 지킵니다:** 416 → 425 → 424 → 422 → 418 → 414 → 420.
   합류 게이트(G0~G5)를 건너뛰지 않습니다.
2. **1단계를 완성할 때마다** `PLAN_ROLE_B.md`의 세부항목과 상위 항목을
   `[O]완료 / [X]미완`으로 갱신하고, `CHANGELOG.md`에 항목을 추가합니다.
3. **완료한 기능을 다시 만들지 않습니다.** 이동·장착·공격·밀림·VFX·F12·
   `DrawState`·`QteSession`·`MatchDirector`는 재사용 대상입니다. 새 manager를 만들기
   전에 기존 서비스·원장의 동등 기능을 찾아 adapter로 연결하십시오.
4. **기존 패킷 번호 79개와 이름을 유지합니다.** 새 번호는 기능 영역 안에서 +1.
   `RoomId`/`PlayerId`는 64비트, `Entity`는 16비트입니다. 구형 문서의 32비트 가정으로
   되돌리지 마십시오.
5. **컴파일된 것을 완료로 보고하지 않습니다.** 계약 테스트 결과와 실제 Unity Play
   Mode 결과를 분리해 적습니다.
6. **`Server/` 변경이 포함된 pull 이후에는 서버를 재빌드**합니다. 안 하면 2500 협상이
   실패해 게임 시작이 `InvalidState`로 막힙니다(`TROUBLESHOOTING.md` 유형 2).
7. `PLAN_ROLE_B.md` §5에 **미해결 결정 사항**이 있습니다. 특히 **§5.1(425 정면 공격이
   기존 조준 정확도 작업과 충돌)** 은 결정 전에 착수하지 않습니다.
8. Jira는 Atlassian 연동으로 **조회는 가능**합니다(2026-09-10 확인). 단, 상태 전환·
   댓글·필드 변경은 팀 전원에게 보이는, 밖으로 나가는 행위이므로 사용자 동의 후에만
   합니다. 특히 **311은 김시후 담당·진행 중**이므로 425 작업 시 조율이 필요합니다.

## 문서 소유권 — 같은 내용을 두 곳에 쓰지 마십시오

| 주제 | 소유 문서 |
|---|---|
| 패킷/와이어 규격 | 저장소 루트 `PACKET_SPEC.md` |
| 클라이언트 구조·규칙 | `Docs/` |
| 제품 기획 의도 | `Docs/Project/Design/` |
| 구현 상태 | `Docs/Project/Dev/` |
| 서버 | `Server/docs/` (규칙은 `Server/AGENTS.md`) |

새 규칙이 필요하면 **소유 문서를 늘리십시오.** 새 문서를 만들어 경쟁시키지 마십시오.

## 작업 전 필수 확인

파일을 만들거나 고치거나 옮기거나 지우기 전에:

1. 사용자가 원하는 결과를 확인하고 바뀔 파일을 특정한다.
2. `Docs/Project/Dev/CURRENT_STATE.md`와 최신 `HANDOFF.md`를 읽는다.
3. 고칠 파일의 **현재 내용을 먼저 읽는다.** 큰 파일이면 영향받는 클래스·객체·직렬화
   구간 전체를 본다.
4. 직접 관련된 스크립트, 프리팹, 씬, 머티리얼, `.meta` 참조를 함께 확인한다.
5. 다른 사람·도구가 더 최근 변경을 남겼는지 확인한다. **이 저장소는 여러 명이 함께
   씁니다 — 넘겨짚지 말고 `git status`와 `git log`를 먼저 보십시오.**
6. Unity Editor를 쓸 수 있으면 런타임 코드·씬·프리팹을 고치기 전에 활성 씬과 Console을
   확인한다.
7. 관련 없는 사용자 변경을 보존한다. 소유자나 의도가 불분명한 작업을 덮어쓰게 되면
   멈추고 물어본다.

작업 후에는 확인한 파일·바꾼 파일·**실제로 수행한 검증**을 `Docs/Project/Dev/HANDOFF.md`에
기록하고, 의미 있는 변경은 `Docs/Project/Dev/DEV_LOG.md`에 한 줄 남긴다.

## 저장소 경계

- 우리가 만드는 코드와 콘텐츠는 전부 `Assets/Game/` 아래에 두고,
  `App / Core / Features / Infrastructure / Shared / UI / Tools / Tests` 구성을 따른다.
- 서드파티는 **두 폴더로 나눈다** (`Docs/THIRD_PARTY_ASSETS.md`):
  - `Assets/ThirdParty/<팩>/` — 임포트 원본, **커밋하지 않는다.** `.gitignore`가 팩
    이름별이므로 새 팩을 넣으면 무시 규칙을 추가한다. Asset Store가 프로젝트 최상위로
    다시 임포트하므로 `Assets/<팩>/` 방어 규칙도 함께 넣는다.
  - `Assets/ThirdPartyUsed/` — 실제로 쓰는 파일만 골라 **커밋한다**.
  - 예외: `ThirdParty/` 아래 `UnityChan/`, `Photon/`, `ImportedAssets/`는 이미 커밋된
    상태를 유지한다. "정리"하지 말 것 — `.gitignore` 주석에 의도적이라고 적혀 있다.
- Unity 생성 폴더는 절대 건드리지 않는다: `Library/`, `Temp/`, `Logs/`, `UserSettings/`.
- `.meta`와 GUID 관계를 보존한다. **탐색기나 `mv`로 에셋을 옮기지 말 것** —
  에디터 스크립트에서 `AssetDatabase.MoveAsset`을 쓴다.
  기존 예시: `Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`
  (Dry Run 메뉴 먼저, 그다음 실행).
- 씬·프리팹 변경은 Unity Editor로 한다. 이유가 분명하고 결과를 검증할 수 있을 때만
  YAML을 직접 손댄다.
- Git LFS 대상은 저장소 루트 `.gitattributes`의 `*.tga`, `*.fbx`, `*.psd`, `*.ai`뿐이다.
  다른 대용량 형식을 커밋하려면 **커밋 전에** 거기 추가한다.
- 비밀값은 `.env`에 두고, 커밋되는 것은 `.env.server.example`뿐이다.

## Git과 브랜치

- **`develop`과 `master`에 직접 커밋·푸시하지 않는다.**
- 작업 브랜치(`feat/…`, `fix/…`)에서 작업하고
  `.gitlab/merge_request_templates/Default.md`로 `develop`에 MR을 연다.
- CI가 **`develop`에서만 `master`로 병합**되도록 강제한다. 다른 브랜치에서 `master`로
  MR을 열면 파이프라인이 실패한다.
- 커밋과 푸시는 사용자가 요청할 때만 한다.

### MR을 API로 열 때

- 원격은 GitLab `lab.ssafy.com`, 프로젝트 `s15-metaverse-game-sub1/S15P21D204`
  (id `1443651`), API는 `https://lab.ssafy.com/api/v4`.
- MR 생성용 Personal Access Token은 **관리자 PC에 이미 만들어져 있다.** 경로는 그 PC의
  전역 에이전트 지침(`~/.claude/CLAUDE.md`)에 적혀 있으니 **거기서 읽어 쓰고, 새 토큰을
  만들어 달라고 요청하지 않는다.** 토큰 값은 저장소에 커밋하지 말고 화면에도 찍지 않는다.
  (Windows 자격 증명 관리자에 있는 것은 PAT가 아니라 계정 비밀번호라 API가 401을 준다.
  `git push`는 되는데 API만 막히면 이것을 의심한다.)
- 열기 전에 중복을 확인한다:
  `GET /api/v4/projects/<id>/merge_requests?source_branch=<브랜치>&state=opened`
- 만든 직후 `changes_count`나 커밋 목록이 0으로 보이는 것은 GitLab이 diff를 비동기로
  계산하기 때문이다. 몇 초 뒤 다시 조회한다.

### LFS — `.gitattributes`가 두 개다

저장소 루트의 `.gitattributes`에는 `*.tga/*.fbx/*.psd/*.ai`뿐이지만
**`Client/.gitattributes`가 `*.png`를 비롯한 텍스처 포맷을 포함한다.** 루트만 보고
"png는 LFS를 안 탄다"고 판단하지 말 것 — 커밋 전에
`git check-attr filter -- <경로>`로 확인한다.

## 엔지니어링 규칙

- 하나의 큰 MonoBehaviour에 책임을 더하지 말고 역할이 좁은 컴포넌트로 나눈다.
- 파일 하나 때문에 새 구조를 만들지 말고 기존
  `Assets/Game/Features/<Feature>/{Runtime,Config,Prefabs,…}` 배치를 따른다.
- 조작이나 직렬화된 튜닝 값을 말없이 바꾸지 않는다. 의도한 변경은
  `Docs/Project/Dev/CURRENT_STATE.md`에 기록한다.
- 씬을 추가하면 `Core/IDs/eSceneId`, `Infrastructure/SceneLoading/SceneCatalog`,
  `ProjectSettings/EditorBuildSettings.asset` **세 곳을 함께** 고친다.
- 사용자가 승인하지 않은 서드파티 패키지를 추가하지 않는다.
- 씬 참조에 null 검사를 넣고, 생성한 오브젝트의 소유권·수명을 분명히 한다.
- `OnGUI`와 디버그 오버레이는 프로토타입 UI로 취급한다. 최종 인터페이스 계층이 아니다.

## 검증 체크리스트

코드·프리팹·씬을 바꾼 뒤:

1. Unity 컴파일이 끝났는지 확인한다.
2. Console에 새 에러·경고가 없는지 본다.
3. 해당 기능을 소유한 씬(`Core/IDs/eSceneId`, `Assets/Game/App/Scenes/`)이나
   `Assets/Game/Tools/Scenes/`의 샌드박스에서 실제로 눌러 본다.
4. 프리팹의 스크립트 참조가 유지되는지, 고아 `.meta`가 없는지 확인한다.
5. 패킷을 바꿨으면 "클라이언트는 될 것"이라고 말하지 말고 `Server/DummyClient` 경로로
   실제 왕복을 확인한다.
6. 의미 있는 변경이면 `Docs/Project/Dev/`의 세 문서를 갱신한다.

## 협업 규약

- `Docs/Project/Dev/CURRENT_STATE.md` — 지금 무엇이 되는가에 대한 유일한 기준.
- `Docs/Project/Dev/HANDOFF.md` — 최근 작업, 결정, 위험, 다음 할 일.
- `Docs/Project/Dev/DEV_LOG.md` — 간결한 시간순 변경 이력.
- 오래 남을 설계 결정은 핸드오프에만 적지 말고 소유 문서에 넣는다.
- 관찰한 것, 확인된 사실, 제안을 구분해서 쓴다.
- **Play Mode 테스트·빌드·서버 왕복을 실제로 돌리지 않았다면 통과했다고 쓰지 않는다.**
  무엇을 돌렸고 무엇을 안 돌렸는지 밝힌다.
