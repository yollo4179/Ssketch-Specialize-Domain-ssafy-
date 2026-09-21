# Prefab / 설정 에셋 제작·검증 규칙

## 인게임 개울 둑 보정 (2026-09-19)

`Tools > Main Map > Repair Floating Creek Edges`는 현재 메인 환경의 개울 스트립을 읽어
외곽 둑과 반원 끝부분을 보정한다. 수면 외곽이 지형 안에 묻히도록 샘플링하며,
기존 식생/엄폐물의 지면 높이도 같이 조정한다. `MainMapWetlandsBuilder`의 바닥 페인팅
직전에 실행된다. 대기실이나 공유 물 셰이더는 수정하지 않는다.

## 메인맵 혼합 바닥 (2026-09-18)

`Tools > Main Map > Paint Organic Ground Palette`는 현재 환경의 지형 높이를 복사한
`Wetlands/OrganicGroundTerrain.asset`과 전용 `Ground_*.terrainlayer` 4개를 적용한다.
잔디/흙/낙엽/자갈을 길·물가·나무 위치와 노이즈로 혼합한다. 원본 공유 레이어를
수정하지 않는다. MainMapWetlandsBuilder의 마지막 단계에서도 호출된다.
수동 페인팅은 재실행 시 덮이므로 패턴 변경은 MainMapGroundPaletteBuilder에 반영한다.

## 메인맵 생활 소품 확장 (2026-09-18)

`Tools > Main Map > Dress Village with Workshops and Gardens`는 현재 환경 프리팹의
`Village_Life_and_Wild_Gardens` 그룹만 교체한다. 6종 테마 구역과 12종 야생 식생을
고정 시드로 배치하며 기존 길·집·랜드마크·개울을 피한다. `MainMapWetlandsBuilder`도
동일 단계를 호출하므로 물길을 재생성해도 소품이 반영된다. 생성 그룹을 수동으로
편집하면 다음 실행에서 덮이므로 변경은 `MainMapVillageDressingBuilder`에 반영한다.
직접 조립한 소품 메시와 재질은 Wetlands/VillageDressingMeshes 및 Dressing_*.mat에
저장한다. 기본 통·목재·상자와 벤치에는 고정 충돌체가 있고, 꽃·화분·차양 천은 장식이다.

## 메인 맵 물길/엄폐물 확장 (2026-09-16)

현재 MapLayoutConfig.EnvironmentPrefab은 MainVillageNature/Wetlands/PF_MainVillageWetlands를 사용한다.
Tools > Main Map > Build Waterways and Dense Cover는 기반 PF_MainVillageNature와 지형을 복사해 개울 4개, 엄폐물과 물가 식생을 굽는다. 원본 맵을 변경한 후 이 메뉴를 다시 실행해야 파생 맵에 반영된다. 생성 결과 수동 편집은 덮이므로 변경은 MainMapWetlandsBuilder에도 반영한다. 물가는 기존 Synty 물 재질을 재사용하고 신규 패키지는 필요 없다.


## 인게임 대기실 스타일 환경 (2026-09-14)

`Tools > Main Map > Add Chase Cover`는 시야 차단 돌담 및 양측 탈출 공간을 갱신한다.
은신처 주위 생성 바위/나무와 Terrain 경사를 함께 조정하므로 실행 후 CC 이동을 검증한다.

소품은 `MainMapDetailBuilder`의 `Tools > Main Map > Add Synty Scenic Details`로 갱신한다.
집 옆 정원/길 이정표/숲 쉼터/이끼 유적을 생성하며, 쉼터 안의 생성 식생/바위만 비운다.
기존 프리팹 수동 배치 변경은 재생성 전에 생성기에도 반영한다.

`MainVillageNature/PF_MainVillageNature`는 MapLayoutConfig.EnvironmentPrefab에서 연결한다.
`Tools > Main Map > Build Waiting Forest Style`로 대기실 실제 에셋과 재질을 재사용해 굽는다.
Terrain은 중앙/집/기존 VillagePaths/랜드마크 평지를 보존한다. 길은 Terrain 레이어로 칠한다.
기존 랜드마크는 런타임이 추가하며 환경에 포함된 조명/게임플레이 집은 없다.
프리팹 수동 편집 후 재생성하면 덮인다. 좌표 설정 변경 후 환경도 다시 구워 검증할 것.

## 메인 맵 확장 주택 (2026-09-14)

문은 중앙 DoorLockAnchor의 E 상호작용으로 조작한다. 두 HouseDoor의
_manualInteraction을 유지하고, 문 충돌 bounds는 참조된 삼각형 정점만으로 계산한다.

후속 변경: 계단/데크/난간을 Body에서 제거하고 건물/실내/현관을1.2m 내려
지면형 주택으로 굽는다. GroundLevelMasonry가 새 실내 바닥과 평평한 현관을 담당한다.
배달 존과 깃대 높이도 낮춘 건물에 맞췄다. 이전 오두막 데크로 되돌리지 않도록 주의.

`Drawing/Prefabs/MainHouse/PF_MainHouse`가 카탈로그641을 통해 메인 네 곳에 생성된다.
`Tools > Main Map > Build Expanded House`는 기존 `PF_CottageCabin_Big`에서 메시를
X1.35/Z1.25로 굽고 실내 가구 위치/차양/꽃 상자/테라스 좌석을 조립한다.
원본 및 지하 WillowVillage는 변경하지 않는다. 재생성은 결과 프리팹의 수동 편집을 덮는다.
문 경첩은 스케일1을 유지하며 메시와 이동값만 굽는다. 양면 건축 메시의 원본 법선을
역스케일 보정하여 유지하고 RecalculateNormals로 평균내지 않는다.
`DrawingSliceBootstrap`은 지하 장식 집이 아닌 `Cottage_East/North/West/South`로
메인 집 존재 여부를 판단한다. 플레이어 소유/전시/문 동작은 기존 House 계층을 사용한다.

## 개울 숲 대기방 배치 (2026-09-13)

`Tools > Waiting Yard > Repair Floor Only`는 ContinuousFloorSupport만 재생성한다.
Terrain40m와 산 경계60m 사이를 메워64m 바닥을 만들고, 최저 지형 아래 보조 충돌 바닥을 둔다.
전체 환경 재생성에도 포함된다. 개울 안쪽 높이/원본 TerrainData는 바꾸지 않는다.

`Features/Environment/Prefabs/CreekWaitingRoom/PF_CreekWaitingRoom`은 작은 숲 대기방의
환경 프리팹이다. `WillowCreekLayout.EnvironmentPrefab`으로 연결하며 지형 때문에 회전 0,
스케일 1로 배치한다. 거울/화판/텔레포트는 기존 bootstrap이 연결한다.
`Tools > Waiting Yard > Build Creek Waiting Environment`는 배치표를 읽어 프리팹을 다시 굽는다.
프리팹 수동 배치 수정은 재생성 시 덮이므로 재생성 전 해당 수정을 배치표/생성기에 반영한다.
산은 기존 POLYGON Nature Mountain_01/03 및 Boulder/Cluster 에셋으로 구성하고
숲의 Reference_LavenderCliff 재질을 재사용한다. 에셋 메시 충돌과 정상 투명벽을 포함한다.
`Tools > Waiting Yard > Refine Mountains Only`는 내부 배치를 보존하고 산/정상 경계만 갱신한다.
`CreekFallRecovery.asset`에서
추락 감지 영역과 중앙 근처 평지의 복귀 좌표를 조정한다. `LocalDaylightZone`은 카메라가 영역 안에
있을 때 렌더 구간의 조명만 바꾸고 복원한다. 원본 Synty 재질은 그대로 유지한다.

`Features/Room/Prefabs/PF_ReadyPad`는 `PF_TeleportPad` 외형을 상속한 대기방 전용
Variant이다. 순간이동 컴포넌트 대신 Trigger를 가지며 `ReadyPad` 동작은 생성 시 붙는다.
`WaitingRoomReadyPadBootstrap`이 개울 숲의 평평하고 빈 자리를 찾아 생성한다. 외형을
일반 프리팹으로 다시 구울 때는 `Tools > Waiting Room > Build Ready Pad`를 사용한다.

## WillowVillage 배치 (2026-09-11)

현재 InGameScene에는 지하 원점 (0,-605.28,0)에 이 프리팹을 연결했다. 실행 후 메인 맵의
개울 승강장에서 E로 진입하고 확장 맵 중앙 승강장에서 복귀한다. 프리팹 선택은 시작 씬을 바꾸지 않는다.
초기 지면 존재 검사 전 Physics.SyncTransforms로 지하 프리팹의 실제 위치를 반영해야 한다.

`Assets/Game/Features/Environment/Prefabs/WillowVillage/PF_WillowVillage.prefab`은 120×120m Terrain과
주택 4채를 포함하는 독립 환경이다. 회전 0/스케일 1로 배치하고 기존 바닥과 중첩하지 않는다.
씬 조명을 사용하며 자동 런타임 스폰/집 소유권 등록은 포함하지 않는다.
입구를 넓힌 Body 메시 오버라이드는 이 맵 전용이다. 공용 Cabin 원본에 역적용하지 않는다.
실제 게임 연결 시 플레이어 이동, HouseDoor 자동 열림, 소유권/네트워크를 별도 검증한다.

> 작성일: 2026-08-27 (2026-08-27 적용 범위 정리)

## 1. 어디에 적용되는가

새 게임 오브젝트/시스템을 완성했을 때, **아래 둘 중 하나라도 해당하면** 2절의 규칙을 따른다.

- **화면에 보이는 것** — 메쉬/UI/이펙트 등 시각 요소를 가진 오브젝트
- **기획이 조정해야 하는 값이 있는 것** — 페이즈 길이, 라운드 수, 속도, 쿨타임 등

반대로 **아래는 대상이 아니다.** 억지로 프리팹으로 만들면 에셋 1개 + `ePrefabId` +
카탈로그 항목 + 간접 참조만 늘고 얻는 게 없다.

- **순수 로직 C# 클래스** (MonoBehaviour가 아닌 것) — 예: `MatchDirector`,
  `MatchParticipant`, `PaintingReview`
- **런타임 데이터로 조립될 수밖에 없는 오브젝트** — 예: `Painting`은 플레이어가 방금 그린
  캔버스를 감싸는 것이라 베이스 프리팹을 만들어도 정작 내용은 여전히 런타임이다

> 팀 저장소에서 `.prefab`은 YAML이라 동시 편집 시 코드보다 병합 충돌이 지저분하다.
> "일단 다 프리팹으로"가 공짜가 아니라는 뜻이다 — 위 기준에 걸릴 때만 만든다.

## 2. 규칙

### 2-1. 시각 요소가 있으면 → Prefab 에셋으로 만든다

씬에만 존재하는 인스턴스나 런타임에 절차적으로만 조립되는 오브젝트로 남겨두지 않는다.
`PrefabUtility.SaveAsPrefabAsset`으로 `.prefab` 파일을 만들고, 필요하면 `ePrefabId` +
`PrefabCatalog`에 등록해 `PrefabFactory.Create()` / `PoolScope.Rent()`로 생성 가능하게
한다 (분류 기준은 `Pool.md` 참고).

프리팹으로 빼면 **Project 창 썸네일에서 눈으로 검증**할 수 있다는 이득이 크다. 실제로
테스트 그림의 물감이 캔버스 두께 안에 파묻혀 있던 버그는 절차적 생성이라 플레이해야만
드러났고, 프리팹이었다면 즉시 보였을 문제였다.

### 2-2. 기획 조정 값이 있으면 → ScriptableObject 설정 에셋으로 뺀다

프리팹보다 이쪽이 낫다. 이 프로젝트가 이미 `PlayerMovementConfig` / `PlayerInputConfig` /
`PlayerAnimationConfig`로 쓰는 패턴이고, 병합 충돌도 프리팹보다 덜하다.

주입은 EntryPoint가 `[SerializeField]`로 들고 있다가 넘기는 방식으로 한다
(`InGameEntryPoint` → `DrawingSliceBootstrap.EnsureBuilt(prefabs, phaseConfig)` →
`PhaseController.Configure(config)`). **설정 에셋이 연결되지 않아도 기본값으로 동작하게**
만든다 — 설정이 없는 테스트 씬에서 시스템이 죽으면 안 된다.

실제 사례: `PhaseController`는 런타임 자가생성 싱글턴이라 직렬화 필드에 접근할 방법이
아예 없었고, 라운드 수나 페이즈 시간을 바꾸려면 코드를 고쳐야 했다(테스트할 때마다
리플렉션으로 값을 꽂아 넣어야 했다). `PhaseConfig.asset`으로 빼서 해결.

### 2-3. 다른 씬에서 불러와도 동작하는지 검증한다

특정 씬에만 있는 오브젝트(씬 전용 싱글턴, 씬 한정 매니저, `GameObject.Find`로 찾는 대상)를
`Awake`/`Start`에서 암묵적으로 기대하고 있지 않은지 확인한다.

검증은 Unity MCP로 **빈 씬을 새로 열어** 해당 Prefab을 인스턴스화하고,

- 누락 스크립트 참조가 0인지
- 초기화 경로(UI라면 `UIBase.Initialize()`)가 예외 없이 통과하는지
- 비어 있는 입력(그림 0개 등)으로도 안전하게 동작하는지
- 콘솔에 에러/경고가 없는지

를 본 뒤 원래 씬으로 복귀하는 방식으로 한다.

### 2-4. 메쉬 에셋을 코드로 다시 굽는다면 CopySerialized 말고 제자리로 채운다

이미 있는 메쉬 에셋의 내용만 바꿔야 할 때가 있다(프리팹이 GUID로 참조 중이라 지웠다
만들면 참조가 끊긴다). 이때 `EditorUtility.CopySerialized` 를 쓰면 **인스펙터에는 정상으로
보이는데 화면에는 아무것도 안 나온다.** 직렬화 데이터만 덮이고 GPU 버퍼는 예전 것이
남기 때문이다. 스크립트로 `vertexCount`·`triangles`·`bounds` 를 읽어도 전부 멀쩡해서
원인을 찾기 어렵다.

에셋 인스턴스를 직접 비우고 다시 채운다.

```csharp
Mesh target = AssetDatabase.LoadAssetAtPath<Mesh>(path);
target.Clear();            // ← 이게 있어야 GPU 버퍼가 다시 만들어진다
target.vertices = verts;
target.uv = uvs;
target.triangles = tris;
target.RecalculateNormals();
target.RecalculateBounds();
EditorUtility.SetDirty(target);
```

연못(`PF_Pond`)의 물·바닥 디스크를 만들면서 실제로 밟았다. 메쉬가 안 보이면
**내장 프리미티브 → 메모리에서 만든 메쉬 → 에셋 메쉬** 순으로 세워 보면 어디서
끊기는지 한 번에 갈린다.

또 하나: 원판을 만들 때 감김 방향이 뒤집히면 노멀이 -Y 가 되어 위에서 볼 때 통째로
컬링된다. `RecalculateNormals` 뒤 평균 노멀의 y 부호를 찍어 보면 바로 안다.

## 3. 왜

### WillowCreek 배치 메모 (2026-09-11)

`Features/Environment/Prefabs/WillowCreek/PF_WillowCreek`는 자체 지형을 포함하는 36×36m
수동 배치용 환경이다. 지형·나무·바위·식생 계층을 나눴으며, 기존 Synty 원본을 수정하는 대신
이 프리팹의 전용 머티리얼로 색을 조정한다. `PF_WillowCreek_Daylight`는 선택 사항으로,
기존 태양과 중복 배치하지 않는다. Volume 효과는 카메라의 URP Post Processing이 필요하다.
환경 본체에는 카메라나 전역 조명이 없고, 기존 게임 씬과 카탈로그에 자동 연결되지 않는다.


- Prefab/설정 에셋 미제작: 다음 작업에서 같은 것을 또 절차적으로 새로 만들게 되거나,
  씬을 벗어나면 재사용이 불가능해진다. 조정 값은 프로그래머만 만질 수 있게 된다.
- 씬 종속성 미검증: 지금 씬에서만 우연히 동작하고, 다른 씬(로비, 다른 인게임 맵)에
  가져다 쓰면 `NullReferenceException`이나 조용한 기능 누락으로 나타난다 — 배포 직전이나
  팀원이 재사용할 때 처음 발견되는 경우가 많다.
