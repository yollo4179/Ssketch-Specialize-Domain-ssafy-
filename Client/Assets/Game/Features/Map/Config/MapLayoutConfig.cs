using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 마을 맵의 배치 수치를 한곳에 모은 설정입니다. 원점(0,0,0)이 마을 중앙이며
/// 모든 반경은 거기서의 거리(m)입니다.
///
/// 이 값들은 서로 독립이 아닙니다 — 설치물끼리 겹치면 안 되고, 나무가 산을 뚫으면
/// 안 되고, 산 사이가 벌어지면 플레이어가 맵 밖으로 나갑니다. 예전에는 이 관계를
/// 각 Bootstrap의 주석으로만 관리했고, 실제로 어긋났습니다(방풍림이 산 안쪽 2m까지
/// 뿌려지고 있었고, 주석의 "나무 스캐터 10~53m"는 코드의 실제 값 10~50과 달랐습니다).
///
/// 그래서 두 가지 규칙을 둡니다.
/// 1. <b>파생 수치는 노출하지 않습니다.</b> 산 링 반경처럼 다른 값에서 계산되는 것은
///    <c>[SerializeField]</c>가 아니라 get 프로퍼티입니다. 사람이 암산할 일이 없습니다.
/// 2. <b>제약은 <see cref="OnValidate"/>가 검사합니다.</b> 인스펙터에서 값을 바꾸는
///    즉시 어긋난 항목이 콘솔 경고로 뜹니다. 밸런스 엑셀 시뮬레이터를 만들지 않는
///    대신 이 검증기가 그 역할을 합니다.
///
/// 자세한 조정 방법은 <c>Client/Docs/BALANCE_TUNING.md</c>를 참고하세요.
/// </summary>
[CreateAssetMenu(fileName = "MapLayoutConfig", menuName = "Game/Map/Map Layout Config")]
public sealed class MapLayoutConfig : ScriptableObject
{
    /// <summary>나무·덤불처럼 링 모양 구역에 흩뿌리는 장식 한 줄의 설정입니다.</summary>
    [Serializable]
    public struct ScatterRingSettings
    {
        [Min(0f)] public float RadiusMin;
        [Min(0f)] public float RadiusMax;
        [Min(0)] public int Count;
        [Min(0.01f)] public float ScaleMin;
        [Min(0.01f)] public float ScaleMax;

        [Tooltip("켜면 집이 서 있는 방향을 비워 접근로와 정면 시야를 막지 않습니다.")]
        public bool AvoidHouseAngles;

        [Tooltip("이 링에 놓는 것 하나가 차지한다고 보는 바닥 반지름(m)입니다. 0이면 "
            + "기본값(1.2)을 씁니다. 바위 무리처럼 큰 것은 키워야 길과 집을 안 덮습니다.")]
        [Min(0f)] public float Footprint;
    }

    /// <summary>바닥에 까는 풀밭 설정입니다. 흩뿌리는 장식(<see cref="ScatterRingSettings"/>)과
    /// 달리 포기마다 GameObject 를 두지 않고 칸별로 메쉬에 구우므로, 개수가 수천 단위입니다.</summary>
    [Serializable]
    public struct GrassFieldSettings
    {
        [Min(0f)] public float RadiusMin;
        [Min(0f)] public float RadiusMax;

        [Tooltip("심을 포기 수입니다. 구워서 렌더러는 칸 수만큼만 생기므로 수천이어도 됩니다.")]
        [Min(0)] public int Count;

        [Min(0.01f)] public float ScaleMin;
        [Min(0.01f)] public float ScaleMax;

        [Tooltip("한 덩어리로 구울 격자 칸의 한 변(m). 작을수록 절두체 컬링이 잘 듣고 "
            + "클수록 드로우 콜이 줄어듭니다.")]
        [Min(1f)] public float ChunkSize;

        [Tooltip("집 중심에서 이만큼은 비웁니다. 그림을 걸고 배달하는 자리라 막히면 곤란합니다.")]
        [Min(0f)] public float HouseClearance;

        [Tooltip("랜드마크 둘레로 비울 여유입니다.")]
        [Min(0f)] public float PropClearance;

        [Tooltip("흙길 가장자리에서 더 비울 여유입니다. 0이면 흙과 풀이 칼로 자른 듯 붙습니다.")]
        [Min(0f)] public float PathClearance;
    }

    /// <summary>사람이 자리를 정해 놓는 랜드마크 하나입니다.
    ///
    /// <para>장식(<see cref="ScatterRingSettings"/>)은 링 안에 무작위로 뿌리지만, 모닥불이나
    /// 급수탑은 위치 자체가 의미입니다. 매번 다른 곳에 나오면 마을로 읽히지 않습니다.</para>
    ///
    /// <para><see cref="Clearance"/>는 이 랜드마크가 차지하는 바닥 반지름입니다. 스캐터가
    /// 이 원 안을 피하고, 검증기가 랜드마크끼리·집과 겹치는지 확인합니다.</para>
    /// </summary>
    [Serializable]
    public struct PlacedProp
    {
        public ePrefabId Prefab;

        [Tooltip("마을 중앙에서의 거리(m).")]
        [Min(0f)] public float Radius;

        [Tooltip("배치 각도(도). 0도가 +X, 반시계 방향입니다.")]
        [Range(0f, 360f)] public float AngleDeg;

        [Tooltip("모델이 바라볼 방향(도). 0이면 원본 방향 그대로입니다.")]
        [Range(0f, 360f)] public float YawDeg;

        [Tooltip("이 랜드마크가 차지하는 바닥 반지름(m). 프리팹 바운즈에서 재어 적습니다 - "
            + "스캐터가 이 안을 비우고, 검증기가 겹침을 잡습니다.")]
        [Min(0.1f)] public float Clearance;
    }

    // ---------------------------------------------------------------- 지면

    [Header("지면")]
    [Tooltip("정사각형 바닥의 한 변 길이(m). 중심이 원점이므로 축 방향 가장자리는 이 값의 절반입니다. "
        + "산의 바깥 면(중심에서 118m)까지 덮어야 산이 허공에 걸치지 않습니다 — 검증기가 봅니다.")]
    [SerializeField, Min(1f)] private float _groundSize = 250f;

    // ---------------------------------------------------------------- 마을 코어

    [Header("마을 코어")]
    [Tooltip("사람이 놓는 설치물(그림 스테이션·콘솔·핵버튼·더미)이 들어가는 구역의 반경. "
        + "이 밖은 자연물과 동물 구역입니다. 두 구역이 겹치면 아래 검증기가 경고합니다.")]
    [SerializeField, Min(0f)] private float _villageCoreRadius = 10f;

    // ---------------------------------------------------------------- 설치물

    [Header("설치물 — 마을 코어 안")]
    [Tooltip("그림 스테이션이 놓이는 링의 반경. 개수와 각도는 집과 같습니다 - "
        + "\"내 스테이션과 같은 방향의 집이 내 집\" 규칙 때문에 독립값이 아닙니다. "
        + "스폰 지점(원점)에서 떨어뜨려, 시작하자마자 캔버스에 파묻히지 않게 합니다.")]
    [SerializeField, Min(0f)] private float _stationRingRadius = 6f;

    [Header("아이템 픽업 — 버튼·콘솔과 떨어진 자리")]
    [Tooltip("무기 픽업이 놓이는 링의 반경입니다. 스테이션 링보다 안쪽에 두어 "
        + "중앙이 비면서도 걸어서 금방 닿는 거리로 잡습니다.")]
    [SerializeField, Min(0f)] private float _itemPickupRadius = 4.5f;

    [Tooltip("픽업이 놓이는 각도입니다. 그림 스테이션(집과 같은 각도)과 핵 버튼에서 "
        + "30도 이상 떨어뜨려 잡습니다 — 설치물 앞에 아이템이 굴러다니면 상호작용 "
        + "프롬프트가 서로를 가립니다. 무기 20종을 이 각도들로 두 바퀴 돌려 놓습니다.")]
    [SerializeField] private float[] _itemPickupAnglesDeg =
        { 30f, 45f, 60f, 120f, 135f, 150f, 210f, 225f, 240f, 330f };

    [Tooltip("각도를 한 바퀴 다 쓰면 반경을 이만큼 키워 다음 바퀴를 놓습니다. "
        + "스테이션 링(6m) 안쪽에 머물도록 작게 잡습니다.")]
    [SerializeField, Min(0.1f)] private float _itemPickupLapStep = 0.9f;

    [SerializeField, Min(0f)] private float _dayNightConsoleRadius = 8f;
    [SerializeField, Range(0f, 360f)] private float _dayNightConsoleAngleDeg = 225f;

    [SerializeField, Min(0f)] private float _nukeButtonRadius = 6f;
    [SerializeField, Range(0f, 360f)] private float _nukeButtonAngleDeg = 300f;

    [Tooltip("날씨 콘솔. 낮/밤 콘솔(225도)과 더미(135도) 사이의 빈 자리인 180도에 둡니다.")]
    [SerializeField, Min(0f)] private float _weatherConsoleRadius = 8f;
    [SerializeField, Range(0f, 360f)] private float _weatherConsoleAngleDeg = 180f;

    [SerializeField, Min(0f)] private float _dummyRadius = 9f;
    [SerializeField] private float[] _dummyAnglesDeg = { 45f, 135f, 315f };

    // ---------------------------------------------------------------- 집

    [Header("집")]
    [Tooltip("집이 서는 링의 반경. House_Medieval 계열은 대각선 반폭이 6~7m 라 "
        + "42m 였을 때 산 안쪽 면(48m)에 처마가 닿았다.")]
    [SerializeField, Min(0f)] private float _houseRingRadius = 48f;
    [SerializeField, Min(1)] private int _houseCount = 4;

    // ---------------------------------------------------------------- 장식 스캐터

    // 배율이 1을 넘는 것은 Synty 자연물이 polyperfect 것보다 한 단계 작기 때문입니다
    // (Tree_Oak 9.7m 자리에 SM_Tree_TallRound_01 6.4m). 그대로 두면 숲이 한 뼘 낮아집니다.
    [Header("장식 스캐터 — 안쪽부터 바깥쪽 순서")]
    [Tooltip("집 방향을 중심으로 비워 둘 각도 폭(± 도).")]
    [SerializeField, Range(0f, 90f)] private float _houseClearanceDeg = 20f;

    [SerializeField] private ScatterRingSettings _smallDecorRing = new ScatterRingSettings
    { RadiusMin = 10f, RadiusMax = 20f, Count = 26, ScaleMin = 0.92f, ScaleMax = 1.6f, AvoidHouseAngles = false };

    [SerializeField] private ScatterRingSettings _innerTreeRing = new ScatterRingSettings
    { RadiusMin = 20f, RadiusMax = 34f, Count = 30, ScaleMin = 1.15f, ScaleMax = 1.7f, AvoidHouseAngles = false };

    [SerializeField] private ScatterRingSettings _outerTreeRing = new ScatterRingSettings
    { RadiusMin = 36f, RadiusMax = 48f, Count = 34, ScaleMin = 1.2f, ScaleMax = 1.75f, AvoidHouseAngles = true };

    [Tooltip("산 바로 앞 방풍림. 예전에는 최대 반경이 50이라 산 안쪽 면(48)을 2m 뚫고 "
        + "들어가 나무 밑동이 산비탈에 파묻혀 있었습니다.")]
    [SerializeField] private ScatterRingSettings _windbreakRing = new ScatterRingSettings
    { RadiusMin = 50f, RadiusMax = 56f, Count = 22, ScaleMin = 1.3f, ScaleMax = 1.8f, AvoidHouseAngles = true };

    [Tooltip("바닥에 깔리는 잔디·자갈·둔덕입니다. 위 네 링과 달리 서 있는 것이 아니라 "
        + "지면에 붙는 것이라, 집 각도를 피하지 않고 넓게 깔아도 동선을 막지 않습니다.")]
    [SerializeField] private ScatterRingSettings _groundDetailRing = new ScatterRingSettings
    { RadiusMin = 10f, RadiusMax = 56f, Count = 80, ScaleMin = 0.9f, ScaleMax = 1.7f, AvoidHouseAngles = false };

    [Tooltip("지형 굴곡을 만드는 큰 바위 무리와 둔덕입니다. 개수가 적고 발자국이 커서 "
        + "나무와 같은 링에 섞을 수 없습니다.")]
    [SerializeField] private ScatterRingSettings _rockFormationRing = new ScatterRingSettings
    {
        RadiusMin = 16f, RadiusMax = 52f, Count = 14,
        ScaleMin = 0.8f, ScaleMax = 1.5f, AvoidHouseAngles = true, Footprint = 7f,
    };

    [Tooltip("바닥에 까는 실제 풀입니다. 텍스처만으로는 눈높이에서 평평해 보여서, "
        + "짧은 포기를 넓게 깔아 결을 만듭니다. 마을 코어(설치물·픽업) 바깥부터 시작합니다.")]
    [SerializeField] private GrassFieldSettings _grassField = new GrassFieldSettings
    {
        RadiusMin = 11f, RadiusMax = 57f, Count = 13000,
        ScaleMin = 0.6f, ScaleMax = 1.0f,
        ChunkSize = 14f, HouseClearance = 8f, PropClearance = 2.5f, PathClearance = 0.6f,
    };

    // ---------------------------------------------------------------- 바닥

    [Header("바닥")]
    [Tooltip("바닥 판에 입힐 머티리얼입니다. 비워 두면 단색 잔디색으로 만듭니다 — "
        + "이 에셋을 못 받은 상태에서도 맵이 뜨긴 해야 하므로 필수가 아닙니다.")]
    [SerializeField] private Material _groundMaterial;
    [Tooltip("지형과 식생을 구운 메인 맵 환경. 없으면 기존 배치표를 사용합니다.")]
    [SerializeField] private GameObject _environmentPrefab;

    [Tooltip("마을 중심에서 집으로 뻗는 흙길에 쓸 머티리얼입니다. 비워 두면 길을 "
        + "만들지 않습니다 — 길은 순수하게 보이기 위한 것이라 없어도 게임은 돌아갑니다.")]
    [SerializeField] private Material _pathMaterial;

    // ---------------------------------------------------------------- 랜드마크

    [Header("랜드마크 — 자리를 사람이 정하는 것")]
    [Tooltip("모닥불·급수탑처럼 위치가 의미를 갖는 오브젝트입니다. Clearance 는 "
        + "프리팹 바운즈에서 잰 바닥 반지름을 적습니다.")]
    [SerializeField] private PlacedProp[] _placedProps =
    {
        // 모닥불은 마을 광장 한가운데. 설치물 링(6~9m)과 스테이션 각도(집과 동일)를 피해
        // 45도 방향의 빈 자리에 둡니다. 통나무 벤치가 둘러싸고 있어 모이는 자리로 읽힙니다.
        new PlacedProp { Prefab = ePrefabId.LANDMARK_CAMPFIRE,
            Radius = 13f, AngleDeg = 45f, YawDeg = 0f, Clearance = 1.8f },

        // 급수탑은 마을 밖 개울 쪽이라는 설정. 집과 각도를 어긋내 정면 시야를 막지 않습니다.
        new PlacedProp { Prefab = ePrefabId.LANDMARK_WATER_TOWER,
            Radius = 30f, AngleDeg = 135f, YawDeg = 200f, Clearance = 3.5f },

        // 풍차는 언덕 위 실루엣 역할이라 가장 멀리. 산 안쪽 면과 겹치지 않게 둡니다.
        new PlacedProp { Prefab = ePrefabId.LANDMARK_WINDMILL,
            Radius = 33f, AngleDeg = 315f, YawDeg = 140f, Clearance = 2.0f },

        // 포장마차는 모닥불 곁에. 광장에 사람이 모이는 자리를 만듭니다.
        new PlacedProp { Prefab = ePrefabId.LANDMARK_WAGON,
            Radius = 15f, AngleDeg = 66f, YawDeg = 250f, Clearance = 2.6f },

        // 연못은 집 각도(0·90·180·270)와 다른 방향의 빈 자리에 둡니다. 테두리 바위가
        // 길을 막으므로 흙길에서도 떨어뜨려야 합니다.
        new PlacedProp { Prefab = ePrefabId.LANDMARK_POND,
            Radius = 33f, AngleDeg = 225f, YawDeg = 0f, Clearance = 8.4f },
    };

    // ---------------------------------------------------------------- 동물

    [Header("동물 — 마을 코어 밖")]
    [SerializeField, Min(0f)] private float _catSpawnRadiusMin = 12f;
    [SerializeField, Min(0f)] private float _catSpawnRadiusMax = 30f;
    [SerializeField, Min(0f)] private float _catRoamRadiusMin = 5f;
    [SerializeField, Min(0f)] private float _catRoamRadiusMax = 9f;

    [SerializeField, Min(0f)] private float _whaleSpawnRadiusMin = 16f;
    [SerializeField, Min(0f)] private float _whaleSpawnRadiusMax = 40f;
    [SerializeField, Min(0f)] private float _whaleRoamRadiusMin = 8f;
    [SerializeField, Min(0f)] private float _whaleRoamRadiusMax = 14f;

    [Tooltip("하늘고래가 떠 있는 높이(m)입니다. 너무 높으면 화면 밖으로 나가 보이지 "
        + "않습니다 — 위아래 흔들림(±1m)까지 더해도 올려다보이는 정도로 잡습니다.")]
    [SerializeField, Min(0f)] private float _whaleHoverHeight = 2.5f;

    // ---------------------------------------------------------------- 산 경계

    [Header("산 경계")]
    [Tooltip("산의 안쪽 면이 놓이는 반경. 플레이어가 실제로 막히는 벽의 위치입니다.")]
    [SerializeField, Min(0f)] private float _mountainInnerEdgeRadius = 58f;

    [Tooltip("산 프리팹 메쉬의 로컬 바운즈 절반 폭(m). 프리팹을 바꾸지 않는 한 실측값 그대로 둡니다.")]
    [SerializeField, Min(0.1f)] private float _mountainHalfWidth = 30f;

    [Tooltip("링에 균등 배치할 산의 개수. 룩을 정하는 값이라 자동 계산하지 않습니다 — "
        + "반경을 조금만 바꿔도 개수가 널뛰면 산 실루엣이 통째로 달라져 조정이 어렵습니다. "
        + "대신 산 사이가 벌어지면 아래 검증기가 경고합니다.")]
    [SerializeField, Min(3)] private int _mountainCount = 14;

    // ---------------------------------------------------------------- 독립값 접근자

    public float GroundSize => _groundSize;
    public float VillageCoreRadius => _villageCoreRadius;

    public float StationRingRadius => _stationRingRadius;
    public float ItemPickupRadius => _itemPickupRadius;
    public float[] ItemPickupAnglesDeg => (float[])_itemPickupAnglesDeg.Clone();

    /// <summary>검증기가 확인하는 픽업 슬롯 수입니다. 무기 카탈로그가 20종이라 그만큼
    /// 놓입니다 — 카탈로그를 여기서 참조하면 설정끼리 얽히므로 개수만 상수로 둡니다.</summary>
    public const int PickupSlotCount = 20;

    /// <summary>집 한 채가 차지하는 바닥 반지름(m)입니다. 가장 큰 Building_Cabin_Big 이
    /// 계단까지 12 x 13.8 이라 대각선 절반이 약 9.1 이고, 문 앞 여유까지 보아 조금 넉넉히
    /// 잡습니다. 랜드마크가 집과 겹치는지 검사할 때 씁니다.</summary>
    public const float HouseFootprintRadius = 9.5f;

    /// <summary>인덱스에 해당하는 픽업 자리를 돌려줍니다. 각도 개수를 넘어가면 링을 한 바퀴 더
    /// 돌면서 반경을 조금씩 키워, 픽업이 늘어나도 서로 겹치지 않습니다.</summary>
    public Vector3 ItemPickupPosition(int index)
    {
        float[] angles = _itemPickupAnglesDeg;
        if (angles == null || angles.Length == 0)
        {
            return PositionOnRing(_itemPickupRadius, index * 30f);
        }

        int lap = index / angles.Length;
        float angle = angles[index % angles.Length];
        return PositionOnRing(_itemPickupRadius + lap * _itemPickupLapStep, angle);
    }
    public float DayNightConsoleRadius => _dayNightConsoleRadius;
    public float DayNightConsoleAngleDeg => _dayNightConsoleAngleDeg;
    public float NukeButtonRadius => _nukeButtonRadius;
    public float NukeButtonAngleDeg => _nukeButtonAngleDeg;
    public float WeatherConsoleRadius => _weatherConsoleRadius;
    public float WeatherConsoleAngleDeg => _weatherConsoleAngleDeg;
    public float DummyRadius => _dummyRadius;
    public IReadOnlyList<float> DummyAnglesDeg => _dummyAnglesDeg;

    public float HouseRingRadius => _houseRingRadius;
    public int HouseCount => _houseCount;
    public float HouseClearanceDeg => _houseClearanceDeg;

    public ScatterRingSettings SmallDecorRing => _smallDecorRing;
    public ScatterRingSettings InnerTreeRing => _innerTreeRing;
    public ScatterRingSettings OuterTreeRing => _outerTreeRing;
    public ScatterRingSettings WindbreakRing => _windbreakRing;
    public ScatterRingSettings GroundDetailRing => _groundDetailRing;
    public ScatterRingSettings RockFormationRing => _rockFormationRing;
    public GrassFieldSettings GrassField => _grassField;

    /// <summary>바닥 머티리얼입니다. 없을 수 있습니다(부르는 쪽이 단색으로 대체).</summary>
    public Material GroundMaterial => _groundMaterial;
    public GameObject EnvironmentPrefab => _environmentPrefab;

    /// <summary>흙길 머티리얼입니다. 없으면 길을 만들지 않습니다.</summary>
    public Material PathMaterial => _pathMaterial;

    public IReadOnlyList<PlacedProp> PlacedProps => _placedProps;

    /// <summary>어떤 자리가 랜드마크와 겹치는지 봅니다. 스캐터가 매 후보마다 부릅니다.</summary>
    public bool OverlapsPlacedProp(Vector3 position, float radius)
    {
        if (_placedProps == null) return false;
        foreach (PlacedProp prop in _placedProps)
        {
            Vector3 center = PositionOnRing(prop.Radius, prop.AngleDeg);
            if (Vector3.Distance(position, center) < prop.Clearance + radius) return true;
        }
        return false;
    }

    public float CatSpawnRadiusMin => _catSpawnRadiusMin;
    public float CatSpawnRadiusMax => _catSpawnRadiusMax;
    public float CatRoamRadiusMin => _catRoamRadiusMin;
    public float CatRoamRadiusMax => _catRoamRadiusMax;

    public float WhaleSpawnRadiusMin => _whaleSpawnRadiusMin;
    public float WhaleSpawnRadiusMax => _whaleSpawnRadiusMax;
    public float WhaleRoamRadiusMin => _whaleRoamRadiusMin;
    public float WhaleRoamRadiusMax => _whaleRoamRadiusMax;
    public float WhaleHoverHeight => _whaleHoverHeight;

    public float MountainInnerEdgeRadius => _mountainInnerEdgeRadius;
    public float MountainHalfWidth => _mountainHalfWidth;
    public int MountainCount => _mountainCount;

    // ---------------------------------------------------------------- 파생값 (노출하지 않음)

    /// <summary>원점에서 지면 가장자리까지의 축 방향 거리입니다.</summary>
    public float GroundHalfExtent => _groundSize * 0.5f;

    /// <summary>산 중심이 놓이는 반경. 중심을 안쪽 면보다 반폭만큼 바깥으로 밀면
    /// 산의 안쪽 면이 정확히 <see cref="MountainInnerEdgeRadius"/>에 걸립니다.</summary>
    public float MountainRingRadius => _mountainInnerEdgeRadius + _mountainHalfWidth;

    /// <summary>산의 바깥쪽 면이 놓이는 반경. 바닥이 여기까지는 깔려 있어야 산이
    /// 허공에 걸치지 않습니다.</summary>
    public float MountainOuterEdgeRadius => MountainRingRadius + _mountainHalfWidth;

    /// <summary>산 하나의 전체 폭(m)입니다.</summary>
    public float MountainWidth => _mountainHalfWidth * 2f;

    /// <summary>이웃한 산 중심 사이의 거리입니다. <see cref="MountainWidth"/>보다 작아야
    /// 서로 겹쳐서 빈틈이 없습니다.</summary>
    public float MountainSpacing => 2f * Mathf.PI * MountainRingRadius / Mathf.Max(1, _mountainCount);

    /// <summary>산 중심 간격이 폭에서 차지하는 비율입니다. 1 이상이면 벽에 구멍이 뚫립니다.</summary>
    public float MountainSpacingRatio => MountainSpacing / Mathf.Max(0.01f, MountainWidth);

    /// <summary>가장 바깥 장식이 뿌려지는 반경입니다.</summary>
    public float OutermostScatterRadius => Mathf.Max(
        Mathf.Max(_smallDecorRing.RadiusMax, _innerTreeRing.RadiusMax),
        Mathf.Max(_outerTreeRing.RadiusMax, _windbreakRing.RadiusMax));

    /// <summary>마을 코어 안에 놓이는 설치물 중 가장 바깥쪽 반경입니다.</summary>
    public float OutermostInstallationRadius => Mathf.Max(
        Mathf.Max(_stationRingRadius, _dayNightConsoleRadius),
        Mathf.Max(Mathf.Max(_nukeButtonRadius, _dummyRadius), _weatherConsoleRadius));

    /// <summary>집이 서 있는 각도입니다. 개수에서 균등 분할로 계산합니다.</summary>
    public float[] HouseAnglesDeg
    {
        get
        {
            float[] angles = new float[Mathf.Max(1, _houseCount)];
            float step = 360f / angles.Length;
            for (int i = 0; i < angles.Length; i++) angles[i] = i * step;
            return angles;
        }
    }

    /// <summary>반경과 각도(도)로 지면 위 좌표를 구합니다. 직교좌표를 손으로 계산해
    /// 하드코딩하면 반경만 바꾸려 해도 사인/코사인을 다시 계산해야 합니다.</summary>
    public static Vector3 PositionOnRing(float radius, float angleDeg)
    {
        float radians = angleDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(radians) * radius, 0f, Mathf.Sin(radians) * radius);
    }

    // ---------------------------------------------------------------- 검증

    /// <summary>
    /// 수치 사이의 제약을 검사해 어긋난 항목을 사람이 읽을 수 있는 문장으로 돌려줍니다.
    /// 인스펙터에서 값을 바꿀 때마다 <see cref="OnValidate"/>가 호출해 콘솔에 띄웁니다.
    /// </summary>
    public List<string> Validate()
    {
        List<string> issues = new List<string>();

        if (OutermostInstallationRadius > _villageCoreRadius)
            issues.Add($"설치물이 마을 코어를 벗어납니다 — 가장 바깥 설치물 " +
                       $"{OutermostInstallationRadius:0.##}m > 코어 {_villageCoreRadius:0.##}m. " +
                       $"코어를 넓히거나 설치물을 안으로 당기세요.");

        CheckSpawnOutsideCore(issues, "고양이", _catSpawnRadiusMin);
        CheckSpawnOutsideCore(issues, "고래", _whaleSpawnRadiusMin);

        CheckRange(issues, "고양이 스폰", _catSpawnRadiusMin, _catSpawnRadiusMax);
        CheckRange(issues, "고양이 배회", _catRoamRadiusMin, _catRoamRadiusMax);
        CheckRange(issues, "고래 스폰", _whaleSpawnRadiusMin, _whaleSpawnRadiusMax);
        CheckRange(issues, "고래 배회", _whaleRoamRadiusMin, _whaleRoamRadiusMax);

        CheckScatterRing(issues, "작은 장식", _smallDecorRing);
        CheckScatterRing(issues, "안쪽 나무", _innerTreeRing);
        CheckScatterRing(issues, "바깥 나무", _outerTreeRing);
        CheckScatterRing(issues, "방풍림", _windbreakRing);

        if (OutermostScatterRadius > _mountainInnerEdgeRadius)
            issues.Add($"장식이 산을 뚫고 들어갑니다 — 가장 바깥 장식 " +
                       $"{OutermostScatterRadius:0.##}m > 산 안쪽 면 {_mountainInnerEdgeRadius:0.##}m. " +
                       $"나무 밑동이 산비탈에 파묻힙니다.");


        // 픽업이 설치물 바로 앞에 놓이면 상호작용 프롬프트가 서로를 가린다. 예전에는
        // 첫 바퀴만 검사했는데, 바퀴가 늘면 반경이 커져 스테이션 링에 다가가므로
        // 실제로 놓을 슬롯을 전부 확인한다.
        float[] pickupAngles = _itemPickupAnglesDeg ?? new float[0];
        if (pickupAngles.Length > 0)
        {
            List<(float radius, float angle, string name)> obstacles =
                new List<(float, float, string)>
                {
                    (_dayNightConsoleRadius, _dayNightConsoleAngleDeg, "낮/밤 콘솔"),
                    (_nukeButtonRadius, _nukeButtonAngleDeg, "핵 버튼"),
                    (_weatherConsoleRadius, _weatherConsoleAngleDeg, "날씨 콘솔"),
                };

            // 그림 스테이션은 집과 같은 각도에 선다(DrawingSliceBootstrap).
            foreach (float houseAngle in HouseAnglesDeg)
            {
                obstacles.Add((_stationRingRadius, houseAngle, "그림 스테이션"));
            }

            for (int i = 0; i < PickupSlotCount; i++)
            {
                Vector3 pickup = ItemPickupPosition(i);
                foreach ((float radius, float angle, string name) obstacle in obstacles)
                {
                    float distance = Vector3.Distance(
                        pickup, PositionOnRing(obstacle.radius, obstacle.angle));
                    if (distance < 2.5f)
                    {
                        issues.Add($"아이템 픽업 {i}번({pickupAngles[i % pickupAngles.Length]:0}도, " +
                                   $"{pickup.magnitude:0.##}m)이 {obstacle.name}에서 " +
                                   $"{distance:0.##}m밖에 안 떨어져 있습니다. 2.5m 이상 띄우세요.");
                    }
                }
            }
        }

        // 랜드마크는 사람이 좌표를 적으므로 겹치기 쉽다. 여기서 전수 검사한다.
        if (_placedProps != null)
        {
            for (int i = 0; i < _placedProps.Length; i++)
            {
                PlacedProp a = _placedProps[i];
                Vector3 pa = PositionOnRing(a.Radius, a.AngleDeg);

                if (a.Radius - a.Clearance < _villageCoreRadius && a.Radius < _villageCoreRadius + a.Clearance)
                    issues.Add($"랜드마크 {a.Prefab}가 마을 코어를 침범합니다 — " +
                               $"{a.Radius:0.##}m ± {a.Clearance:0.##}m vs 코어 {_villageCoreRadius:0.##}m. " +
                               $"설치물과 겹칩니다.");

                if (a.Radius + a.Clearance > _mountainInnerEdgeRadius)
                    issues.Add($"랜드마크 {a.Prefab}가 산을 뚫습니다 — " +
                               $"{a.Radius + a.Clearance:0.##}m > 산 안쪽 면 {_mountainInnerEdgeRadius:0.##}m.");

                foreach (float houseAngle in HouseAnglesDeg)
                {
                    float distance = Vector3.Distance(pa, PositionOnRing(_houseRingRadius, houseAngle));
                    if (distance < a.Clearance + HouseFootprintRadius)
                        issues.Add($"랜드마크 {a.Prefab}가 집과 겹칩니다 — 거리 {distance:0.##}m < " +
                                   $"필요 {(a.Clearance + HouseFootprintRadius):0.##}m.");
                }

                for (int j = i + 1; j < _placedProps.Length; j++)
                {
                    PlacedProp b = _placedProps[j];
                    float distance = Vector3.Distance(pa, PositionOnRing(b.Radius, b.AngleDeg));
                    if (distance < a.Clearance + b.Clearance)
                        issues.Add($"랜드마크 {a.Prefab}와 {b.Prefab}가 겹칩니다 — " +
                                   $"거리 {distance:0.##}m < 필요 {(a.Clearance + b.Clearance):0.##}m.");
                }
            }
        }

        if (_houseRingRadius >= _mountainInnerEdgeRadius)
            issues.Add($"집이 산에 겹칩니다 — 집 링 {_houseRingRadius:0.##}m ≥ " +
                       $"산 안쪽 면 {_mountainInnerEdgeRadius:0.##}m.");

        if (_houseRingRadius <= _villageCoreRadius)
            issues.Add($"집이 마을 코어 안에 있습니다 — 집 링 {_houseRingRadius:0.##}m ≤ " +
                       $"코어 {_villageCoreRadius:0.##}m. 설치물과 겹칩니다.");

        if (_mountainInnerEdgeRadius > GroundHalfExtent)
            issues.Add($"산 벽이 지면 밖에 있습니다 — 산 안쪽 면 {_mountainInnerEdgeRadius:0.##}m > " +
                       $"지면 가장자리 {GroundHalfExtent:0.##}m. 벽에 닿기 전에 바닥이 끝나 " +
                       $"플레이어가 허공으로 떨어집니다.");

        // 안쪽 면만 보면 산이 바닥 가장자리에 걸터앉아도 통과한다. 플레이어는 못 나가니
        // 기능은 멀쩡하지만, 위에서 보면 산 바깥쪽 절반이 허공에 떠 있다.
        if (MountainOuterEdgeRadius > GroundHalfExtent)
            issues.Add($"산이 바닥 밖으로 걸쳐 있습니다 — 산 바깥 면 {MountainOuterEdgeRadius:0.##}m > " +
                       $"지면 가장자리 {GroundHalfExtent:0.##}m. 지면 크기를 " +
                       $"{Mathf.CeilToInt(MountainOuterEdgeRadius * 2f)}m 이상으로 키우세요.");

        if (MountainSpacingRatio >= 1f)
            issues.Add($"산 사이에 빈틈이 생깁니다 — 중심 간격 {MountainSpacing:0.##}m ≥ " +
                       $"산 폭 {MountainWidth:0.##}m. 개수를 " +
                       $"{Mathf.CeilToInt(2f * Mathf.PI * MountainRingRadius / MountainWidth) + 1}개 " +
                       $"이상으로 늘리세요.");

        return issues;
    }

    private void CheckSpawnOutsideCore(List<string> issues, string label, float spawnMin)
    {
        if (spawnMin < _villageCoreRadius)
            issues.Add($"{label} 스폰이 마을 코어를 침범합니다 — 하한 {spawnMin:0.##}m < " +
                       $"코어 {_villageCoreRadius:0.##}m. 설치물 위에 스폰될 수 있습니다.");
    }

    private static void CheckRange(List<string> issues, string label, float min, float max)
    {
        if (min > max) issues.Add($"{label} 범위가 뒤집혀 있습니다 — 최소 {min:0.##} > 최대 {max:0.##}.");
    }

    private static void CheckScatterRing(List<string> issues, string label, ScatterRingSettings ring)
    {
        if (ring.RadiusMin > ring.RadiusMax)
            issues.Add($"{label} 링 반경이 뒤집혀 있습니다 — 최소 {ring.RadiusMin:0.##} > 최대 {ring.RadiusMax:0.##}.");
        if (ring.ScaleMin > ring.ScaleMax)
            issues.Add($"{label} 링 스케일이 뒤집혀 있습니다 — 최소 {ring.ScaleMin:0.##} > 최대 {ring.ScaleMax:0.##}.");
    }

    private void OnValidate()
    {
        List<string> issues = Validate();
        if (issues.Count == 0) return;

        // 값을 바꾸는 즉시 인스펙터 옆 콘솔에 뜬다. 로그를 클릭하면 이 에셋이 선택된다.
        LogPrinter.LogWarning($"[MapLayoutConfig] 배치 제약 {issues.Count}건이 어긋났습니다:\n· "
            + string.Join("\n· ", issues), this);
    }
}
