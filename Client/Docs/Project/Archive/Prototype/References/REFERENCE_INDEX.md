> ⚠️ **아카이브 — 프로토타입 기준 문서입니다.**
> 이 파일은 팀 저장소 이전의 단독 프로토타입 워크스페이스
> (`Assets/Scripts/`, `SampleScene.unity`)를 기준으로 작성됐습니다.
> **여기 적힌 파일 경로·클래스 이름은 현재 저장소에 존재하지 않을 수 있습니다.**
> 현재 상태는 `Client/Docs/Project/Dev/CURRENT_STATE.md`, 클라이언트 구조는
> `Client/Docs/`, 서버는 `Server/docs/`를 보십시오.
> 원본 위치: `specialized_project/ProjectDocs/` (2026-09-07 이관)

# Art Reference Index

Add one row per image, video, model sheet, or reference bundle.

| ID | Local path | Category | Intended use | Source/creator | License | Status | Notes |
|---|---|---|---|---|---|---|---|
| REF-0001 | `Client/Docs/Project/References/Photos/images (1).jpg` | Character modeling | White clay humanoid proportions and silhouette | User-provided | Not recorded | approved | Used for the 2026-08-21 seamless skinned Player and wandering-clone rebuild and the later voxel-fused smoothing pass; editable source is under `Client/Docs/Project/SourceModels/ClayHumanoid/`. A second independent interpretation exists as `ClayHumanoidV2` under `Client/Docs/Project/SourceModels/ClayHumanoidV2/`; it is built but not adopted. |
| REF-0002 | `Client/Docs/Project/References/Photos/forestview.png` | Environment art | Cartoon forest palette, terraced cliff shapes, round canopy silhouette | User-provided; appears to be a screenshot of a third-party game or 360 video | Not recorded — treat as unlicensed | candidate | Used for style direction only in the 2026-08-21 forest backdrop and organic curved-mesh pass. No asset, layout, or character from the image was reproduced. Confirm the source before any production use. |

| REF-0003 | `Client/Docs/Project/SourceModels/AnimeGirl/source/one_one.glb` | Character model | Stylised anime girl in casual outfit, used directly as a game character | User-provided download; textures are named `tripo_*`, indicating AI generation via Tripo | **Not recorded — the download contained no license file** | candidate | Rigged on 2026-08-21 to the seven-bone contract and shipped as `Assets/Models/Characters/AnimeGirl.fbx`. Confirm the source URL and license before any release. |
| REF-0004 | `Client/Docs/Project/SourceModels/HumanBase/HUMAN.blend` | Character model | Untextured anatomical base mesh (`BaseSpiderMan`), used as a grey mannequin | User-provided download | **Not recorded** | candidate | Rigged on 2026-08-21 and shipped as `Assets/Models/Characters/HumanBase.fbx`. This is a sculpting base mesh, not a finished character. |
| REF-0005 | `Client/Docs/Project/References/Photos/keyart_paintingthief_village_day_v01.png` | Character & environment art (key art) | Day-phase visual target: village houses, art-shop/gallery signage, and the animal cast (raccoon painter, deer, crow, corgi ranger) proposed to replace the clay-humanoid cast | User-provided | Not recorded | candidate | Matches the working concept and catchphrase already named in `Client/Docs/Project/Design/GAMEPLAY_SPEC.md` (`위대한 그림 도둑` / "Draw, then steal"). Registered for style direction only; no asset has been built from it yet. See REF-0006 for the paired night version. Confirm generation source/license before production use. |
| REF-0006 | `Client/Docs/Project/References/Photos/keyart_paintingthief_village_night_v01.png` | Character & environment art (key art) | Night-phase visual target: same village lit for the anonymous "mayhem" phase, thief-gear silhouettes (masks, hats, goggles) for the same animal cast | User-provided | Not recorded | candidate | Paired with REF-0005; the two are meant to represent one scene's day/night lighting states, not two separate locations. Registered for style direction only; no asset has been built from it yet. Confirm generation source/license before production use. |

## Status values

- `candidate`: collected but not approved;
- `approved`: may guide production within the recorded license;
- `rejected`: retained only for decision history;
- `superseded`: replaced by a newer reference.

For detailed notes, copy `Client/Docs/Project/Templates/ART_REFERENCE_TEMPLATE.md` into the
reference folder and name it after the subject.
