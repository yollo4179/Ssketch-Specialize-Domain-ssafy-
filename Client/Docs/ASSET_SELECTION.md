# 서드파티 에셋 고르기

저장소에 서드파티 팩이 17종, 프리팹이 9천 개 가까이 있습니다. 이름만 훑어서는 쓸 만한 것을
못 찾고, 찾아도 나중에 안 맞는 게 뒤늦게 드러납니다. 이 문서는 **메인페이지·캐릭터·마을 집을
고를 때 실제로 밟았던 순서**를 적어 둔 것입니다.

규칙이 아니라 기록입니다. 더 빠른 길이 보이면 그 길로 가십시오. 다만 아래 단계들은 전부
"안 하고 넘어갔다가 되돌아온" 경험에서 나왔으니, 건너뛸 때는 그 대가를 알고 건너뛰는 편이 낫습니다.

---

## 0. 이미 정해진 것 — 자연 환경은 Synty 에서 고릅니다

> **2026-09-08 결정. 상충되는 지시가 나오기 전까지 유효합니다.**

맵의 **자연 환경 요소**는 Synty 팩에서 먼저 찾습니다.

| 무엇을 | 어디서 |
|---|---|
| 나무·덤불·풀·꽃·버섯 | `Synty/PolygonNature/Prefabs/{Trees,Plants}` (66 + 42) |
| 바위·돌무더기·동굴 입구 | `Synty/PolygonNature/Prefabs/Rocks` (30) |
| 산·둔덕·강바닥·자갈 | `Synty/PolygonNature/Prefabs/Terrain` (33, `SM_Terrain_Mountain_01~03` 포함) |
| 숲·정글 결의 변형 | `Synty/PolygonNatureBiomes/PNB_{Meadow_Forest,Tropical_Jungle}` |

**건물은 여기 해당하지 않습니다.** 마을 집·랜드마크는 지금 polyperfect(통나무 오두막
계열)이고, 이 결정은 그걸 바꾸지 않습니다.

### 쓸 수 있는지는 확인했습니다

말로만 정하지 않고 실제로 씬에 올려 봤습니다.

- **URP에서 정상 렌더됩니다.** `Synty/SyntyStudios_Trees`, `Generic_Basic`, `Foliage`,
  `PolygonShader` 넷 다 `isSupported = true`이고 마젠타가 나오지 않았습니다.
  Synty 자체 ShaderGraph라 URP 전환 작업이 따로 필요할까 걱정했는데 아니었습니다.
- **지금 맵이 쓰는 것과 1:1로 대응됩니다.** 흩뿌리는 장식(나무·덤불·꽃·버섯·돌)도,
  경계를 막는 산도 Synty 쪽에 대응물이 있습니다.

### 대신 두 가지가 걸립니다

**1) 톤이 다릅니다.** Synty 잎은 **채도가 낮은 회녹색**이고, 지금 쓰는 polyperfect
자연물과 오두막은 **채도 높은 초록·따뜻한 갈색**입니다. 나란히 놓으면 두 팩을 기워
붙인 티가 납니다 — 중세 집이 안 어울렸던 것과 같은 종류의 문제입니다.

다행히 이번엔 **코드로 맞출 수 있습니다.** Synty 셰이더에 색 손잡이가 있습니다.

| 셰이더 | 손잡이 |
|---|---|
| `Synty/SyntyStudios_Trees`, `Synty/PolygonShader` | `_Color_Tint` |
| `Synty/Generic_Basic` | `_BaseColor` |
| `Synty/Foliage` | `_Leaf_Base_Color`, `_Trunk_Base_Color` |

간판 때와 달리 정점 색이 아니라 셰이더 프로퍼티라 `Color32` 클램프가 없습니다.
다만 **곱셈이라 밝게는 못 만듭니다**(「색이 안 맞을 때」 절과 같은 제약). 회녹색을
초록 쪽으로 **돌리는** 것은 되고, 전체를 **밝히는** 것은 안 됩니다. 톤을 올려야 하면
방향을 반대로 잡으십시오 — 자연물을 밝히는 대신 다른 쪽을 낮추는 편이 빠릅니다.

**2) 크기가 작습니다.** 같은 종류끼리 재면 Synty 쪽이 한 단계 작습니다.

| | polyperfect (지금) | Synty |
|---|---|---|
| 큰 활엽수 | Tree_Oak 9.7m | SM_Tree_TallRound_01 6.4m |
| 침엽수 | Tree_Conifer 5.7m | SM_Tree_Pine_01 5.7m |
| 자작나무 | Tree_Birch 6.8m | SM_Tree_Birch_01 4.5m |
| 덤불 | Bush_Big 2.6m | SM_Plant_Bush_01 2.0m |

`MapLayoutConfig`의 스캐터 링은 `ScaleMin`/`ScaleMax`를 가지고 있으니 거기서 올리면
됩니다. 그대로 갈아 끼우면 숲이 한 뼘 낮아집니다.

### 반입 절차는 그대로입니다

Synty도 `.gitignore` 대상이라, 고른 프리팹은 의존성까지 `Assets/ThirdPartyUsed/`로
`AssetDatabase.MoveAsset` 해야 팀원 화면에서 안 깨집니다(7절, `THIRD_PARTY_ASSETS.md`).
Synty는 텍스처 아틀라스 한 장을 여럿이 공유하므로, 나무 하나만 옮겨도 아틀라스가
따라옵니다 — 여러 개를 한 번에 정해서 옮기는 편이 낫습니다.

---

## 1. 후보를 좁힐 때는 개수부터 셉니다

팩마다 크기가 천차만별입니다. 어디를 뒤질지부터 정하면 시간이 크게 줄어듭니다.

```bash
for d in */; do n=$(find "$d" -iname "*.prefab" | wc -l); echo "$n  ${d%/}"; done | sort -rn
```

```
6220  polyperfect        ← 여기 없으면 대개 없다
2061  Synty
 262  ithappy
 250  ARTnGAME
```

집을 찾을 때 Synty부터 봤는데 `PolygonNature` 계열이라 건물이 거의 없었습니다. 개수를 먼저
셌으면 polyperfect부터 봤을 겁니다.

## 2. 이름으로 훑되, 이름을 믿지는 않습니다

```bash
find polyperfect -iname "*.prefab" \( -iname "*house*" -o -iname "*cottage*" -o -iname "*cabin*" \)
```

이름은 출발점일 뿐입니다. 실제로 이런 것들을 만났습니다.

- `select_nickname_base.png` — 이름은 닉네임인데 내용은 **"제작진" 간판**이었습니다
- `SM_Bld_Stone_Cabin_01` — 이름은 오두막인데 **지붕 뼈대만 있는 폐허**였습니다
- `Building_Forester_House` — 이름은 집인데 **21m짜리 긴 창고**였습니다

## 3. 눈으로 봅니다 — 프리뷰를 한 장에 모아서

가장 크게 시간을 아껴 준 단계입니다. `AssetPreview.GetAssetPreview`로 썸네일을 뽑아
격자로 붙이면 8개를 한 번에 판단할 수 있습니다.

```csharp
var tex = UnityEditor.AssetPreview.GetAssetPreview(go);
// 비동기라 처음엔 null 이다. 잠깐 기다렸다 다시 묻는다.
for (int i = 0; i < 200 && tex == null; i++)
{
    System.Threading.Thread.Sleep(30);
    tex = UnityEditor.AssetPreview.GetAssetPreview(go);
}
```

이 단계에서 후보 8개 중 4개가 바로 떨어졌습니다. 돌다리는 회색이라 목재 마을과 안 맞았고,
교회는 청회색이라 톤이 달랐습니다. **글로 적힌 스펙으로는 안 보이는 판단**입니다.

### 3-1. 한 계열만 보지 말고 계열을 가로질러 봅니다

`House_Medieval` 3종을 고르고 문 분리·실내·배치까지 다 끝낸 뒤에야 "중세풍이 안
어울린다"는 말을 들었습니다. 기존 `PF_Cottage`가 같은 폴더 출신이라 그 톤을 그대로
이어받았는데, **애초에 그 톤이 맞는지는 아무도 확인하지 않았던 것**입니다.

그래서 두 번째에는 `Buildings / Farm / Empire / Pirates / Tribal / Japan` 계열에서
하나씩 뽑아 한 장의 격자로 만들고, 그걸 보고 고르게 했습니다. 통나무 오두막(Cabin)이
바로 결정됐습니다. 격자 한 장 만드는 데 1분, 잘못 고른 계열을 갈아엎는 데 반나절이었습니다.

**구조 검증(5절)에 들어가기 전에, 계열 격자를 보여 주고 방향을 먼저 받으십시오.**
"이미 있는 것과 같은 톤"은 근거가 아닙니다 — 이미 있는 것이 틀렸을 수 있습니다.

## 4. 치수를 잽니다 — 놓기 전에

크기를 모르고 배치하면 반드시 겹치거나 뜹니다.

```csharp
var b = rends[0].bounds;
for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
float radius = Mathf.Sqrt(b.size.x * b.size.x + b.size.z * b.size.z) * 0.5f;
```

바닥 반지름까지 같이 내면 그대로 배치 계산에 씁니다. 실제로 집을 5.4m → 8.2m 로 바꾸면서
집 링 반경을 함께 늘려야 한다는 걸 이 수치로 알았습니다.

정점 수도 같이 봅니다. 예산이 있는 프로젝트라면 이 자리에서 걸러야 나중에 안 갈아엎습니다.

## 5. 겉이 아니라 **구조**를 확인합니다

여기서 가장 많이 속았습니다. "집처럼 보이는 것"과 "들어갈 수 있는 집"은 다릅니다.

- **콜라이더 종류** — 루트에 `BoxCollider` 하나면 문이 뚫려 있어도 **못 들어갑니다**
- **속이 비었는지** — 안에 카메라를 넣고 렌더해 보면 확실합니다
- **바닥이 있는지** — 껍데기만 있는 모델이 많습니다

```csharp
// 실내 판정: 뒷면도 맞도록 켜고 안에서 위아래로 쏜다
Physics.queriesHitBackfaces = true;
```

`House_Medieval` 3종은 속이 비어 있고 문 구멍도 있었지만, **바닥이 없고 루트 BoxCollider가
출입을 막고** 있었습니다. 프리뷰만 봤으면 "실내 있음"으로 잘못 적을 뻔했습니다.

## 6. 기존 계약을 먼저 읽습니다

교체 대상이 이미 게임 로직과 엮여 있으면, 겉모습만 바꿔서는 안 됩니다.

```
PF_Cottage  (BoxCollider, House)
  HouseMesh
    Body              MeshCollider
    DoorwayBackdrop   ← 문 뒤를 가리는 판. 실내가 없다는 증거
    DoorHinge (HouseDoor) → DoorLeaf
```

`House`, `HouseDoor`, 도어락 설치 지점까지 확인하고 나서야 무엇을 보존해야 하는지 알았습니다.
**바꿀 것보다 지킬 것을 먼저 적으십시오.**

## 7. git 에 있는지 확인합니다

`Client/.gitignore` 가 `Assets/ThirdParty/` 아래 대용량 팩을 무시합니다. 팀원이 pull 하면
**Missing Prefab** 이 됩니다.

- 씬에 직접 배치 → 팀원 화면에서 깨집니다
- `PrefabCatalog` + `ePrefabId` 를 거쳐 참조 → 같은 문제지만 한 곳에서 관리됩니다
- 실제로 쓰는 프리팹만 추적 경로로 복사 → 안전하지만 용량이 듭니다

어느 쪽이든 **고르기 전에 정해 두는 편**이 낫습니다. 나중에 바꾸면 씬을 다시 만져야 합니다.

---

## 색이 안 맞을 때

닉네임 간판이 나머지와 나무색이 달랐을 때, 코드에서 `image.color` 로 보정하려 했지만
동작하지 않았습니다. **Unity 정점 색은 `Color32`(바이트)라 1.0 을 넘는 값이 클램프됩니다.**
곱셈으로는 어두워질 수만 있어서, 파랑을 59 → 92 로 올리는 보정은 불가능했습니다.

측정해서 결론을 냈습니다.

```
원본 4개 나무 평균  222 / 164 /  92
닉네임 간판         233 / 152 /  59
필요 배율          0.955 / 1.081 / 1.577   ← 둘이 1.0 초과 = 런타임 불가
```

그래서 채널별 평균·표준편차를 맞춘 이미지를 새로 구웠습니다(목표와 차이 0.8 이내).
**틴트로 될 일인지 아닌지를 먼저 계산하십시오.** 곱셈으로 밝게 만들 수는 없습니다.

## 렌더를 믿기 전에 렌더 설정을 확인합니다

캐릭터 팔레트가 떠 보여서 값을 두 번 고쳤는데, 원인은 팔레트가 아니라 렌더 설정이었습니다.

- Blender 4부터 기본 뷰 트랜스폼이 **AgX** 라 채도가 크게 눌립니다
- AgX 를 끄면 하이라이트 압축도 사라져 조명이 날아갑니다
- Principled 기본 스페큘러 0.5 는 무광 로우폴리에 흰 반사를 얹습니다

셋을 잡고 나서야 비교가 의미를 가졌습니다. **"색이 이상하다"고 느끼면 대상보다 도구를 먼저
의심해 보십시오.**

---

## 요약

| 단계 | 안 하면 생기는 일 |
|---|---|
| 팩별 개수 세기 | 없는 곳을 오래 뒤집니다 |
| 이름 검색 | — 출발점일 뿐, 이름은 자주 틀립니다 |
| 프리뷰 격자 | 톤이 안 맞는 걸 배치하고 나서 압니다 |
| 계열 가로지르기 | 한 계열 안에서만 골라 다 만든 뒤 방향이 뒤집힙니다 |
| 자연물은 Synty 부터 | (0절) 정해 둔 것을 다시 고르느라 시간을 씁니다 |
| 치수 측정 | 겹치거나 공중에 뜹니다 |
| 구조 확인 | "들어갈 수 있는 집"인 줄 알았다가 아닙니다 |
| 기존 계약 읽기 | 겉만 바꾸고 기능을 깨뜨립니다 |
| git 추적 여부 | 팀원 화면에서 깨집니다 |

관련 문서: `CONCEPT_SHEET_MODELING.md`(직접 만들 때), `THIRD_PARTY_ASSETS.md`(라이선스·정책),
`PREFAB_AUTHORING_RULES.md`(프리팹 규칙).
