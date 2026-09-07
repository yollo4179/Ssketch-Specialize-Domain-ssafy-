# Archive — 프로토타입 워크스페이스 문서

> ⚠️ **이 폴더의 문서는 현재 저장소를 설명하지 않습니다.**

## 무엇인가

팀 저장소(`S15P21D204`)가 생기기 전, 단독 프로토타입 워크스페이스
`specialized_project/`에서 작성된 문서들입니다. 그 워크스페이스는 별개의 Unity
프로젝트로, 구조가 이 저장소와 완전히 다릅니다.

| | 프로토타입 워크스페이스 | 이 저장소 |
|---|---|---|
| 코드 위치 | `Assets/Scripts/` | `Client/Assets/Game/` |
| 씬 | `Assets/Scenes/SampleScene.unity` 하나 | `App/Scenes/` 6개 + 개발용 씬 |
| 단계 | 물리 전투 샌드박스 | 클라이언트 + C++ 서버 |
| 서버 | 없음 | `Server/` |

프로토타입 쪽 `HANDOFF.md` 자체가 이 불일치를 경고합니다:

> part 17부터의 작업은 원본 프로토타입이 아니라 팀 저장소 `S15P21D204/Client`에서
> 이뤄집니다. … `CURRENT_STATE.md`의 파일 경로를 Client 작업에 그대로 믿고 쓰면 안 됩니다.

## 어떻게 쓰는가

- ✅ **결정 이력**을 찾을 때 — 왜 이런 선택을 했는지, 무엇을 시도했다 접었는지.
- ✅ **아트 레퍼런스 출처와 라이선스** 확인 (`References/REFERENCE_INDEX.md`).
  REF-0003 / REF-0004는 라이선스가 기록되지 않았습니다. 릴리스 전 확인이 필요합니다.
- ❌ **파일이나 클래스를 찾을 때 쓰지 마십시오.** `PlayerController`, `BazookaWeapon`,
  `ClayRigDriver`, `SampleScene` 등은 이 저장소에 없습니다.
- ❌ 여기 있는 내용을 근거로 "구현되어 있다"고 말하지 마십시오.

현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는 `Client/Docs/`,
서버는 `Server/docs/`를 보십시오.

## 내용물

| 파일 | 원래 무엇이었나 | 대체 문서 |
|---|---|---|
| `PROJECT_OVERVIEW.md` | 프로토타입 시절 개요 | `Client/Docs/Project/PROJECT_OVERVIEW.md` |
| `Dev/CURRENT_STATE.md` | 샌드박스 구현 상태 (61KB) | `Client/Docs/Project/Dev/CURRENT_STATE.md` |
| `Dev/HANDOFF.md` | part 1~27 핸드오프 (136KB) | `Client/Docs/Project/Dev/HANDOFF.md` |
| `Dev/DEV_LOG.md` | 프로토타입 변경 이력 (155KB) | `Client/Docs/Project/Dev/DEV_LOG.md` |
| `Technical/ARCHITECTURE.md` | 샌드박스 컴포넌트 맵 | `Client/Docs/LIRI_ARCHITECTURE.md` |
| `Technical/GAMEPLAY_SYSTEMS.md` | 샌드박스 시스템 설명 | — |
| `Technical/CONTROLS_AND_VALIDATION.md` | 샌드박스 조작·검증 | `AGENTS.md` 검증 체크리스트 |
| `References/REFERENCE_INDEX.md` | 아트 레퍼런스 대장 | (이미지 파일은 미이관) |

이관하지 않은 것: `Pool.md`(→ `Client/Docs/Pool.md`에 최신본 존재), `.docx` 원본,
`References/Photos/`, `SourceModels/`. 전부 `specialized_project/ProjectDocs/`에
그대로 남아 있습니다.

*이관: 2026-09-07*
