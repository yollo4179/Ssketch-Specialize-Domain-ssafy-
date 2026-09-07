# Claude Entry Point — Client

같은 폴더의 `AGENTS.md`를 먼저 읽고, 거기 적힌 순서대로 문서를 읽으십시오.

이 문서는 **Unity 클라이언트(`Client/`) 작업용**입니다. 여기에 별도의 프로젝트 설명을
만들지 말고, `AGENTS.md`의 소유권 표에 이미 주인이 있는 규칙을 두 번 적지 마십시오 —
소유 문서를 늘리는 쪽으로 가십시오.

## 빠른 지도

경로는 `Client/` 기준입니다.

- `Assets/Game/` — 우리가 만드는 코드와 콘텐츠 전부
- `Docs/` — 클라이언트 구조·네트워크·UI·에셋 규칙
- `Docs/Project/Dev/CURRENT_STATE.md` — **지금 실제로 무엇이 있는가**
- `Docs/Project/Design/` — 게임 기획
- `Docs/Project/Archive/Prototype/` — 팀 저장소 이전 프로토타입 문서.
  **경로가 낡았습니다.** 이 저장소에서 파일을 찾는 데 쓰지 마십시오.

저장소 루트 쪽:

- `PACKET_SPEC.md` — 와이어 계약. **양쪽 코드보다 우선합니다.**
- `Server/` — C++ 서버. 손대기 전에 `Server/AGENTS.md`를 읽으십시오. 서버 문서는
  `Server/docs/`에만 만듭니다.

## 여기서 자주 틀리는 것 넷

1. **`develop`·`master`에 직접 푸시하지 않습니다.** 작업 브랜치 → MR.
2. **탐색기나 `mv`로 에셋을 옮기지 않습니다.** `.meta` GUID가 깨집니다 —
   에디터 스크립트에서 `AssetDatabase.MoveAsset`을 쓰십시오
   (예: `Assets/Game/Tools/Editor/ThirdPartyPackRelocator.cs`).
3. **씬을 추가하면 세 곳을 함께 고칩니다** — `Core/IDs/eSceneId`,
   `Infrastructure/SceneLoading/SceneCatalog`, `ProjectSettings/EditorBuildSettings.asset`.
4. **패킷 변경은 클라이언트만의 일이 아닙니다.** `PACKET_SPEC.md`를 먼저 고쳐 합의하고
   Unity 코덱과 C++ 코덱을 함께 맞춥니다.
