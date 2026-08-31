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
    }

    // ---------------------------------------------------------------- 지면

    [Header("지면")]
    [Tooltip("정사각형 바닥의 한 변 길이(m). 중심이 원점이므로 축 방향 가장자리는 이 값의 절반입니다.")]
    [SerializeField, Min(1f)] private float _groundSize = 110f;

    // ---------------------------------------------------------------- 마을 코어

    [Header("마을 코어")]
    [Tooltip("사람이 놓는 설치물(그림 스테이션·콘솔·핵버튼·더미)이 들어가는 구역의 반경. "
        + "이 밖은 자연물과 동물 구역입니다. 두 구역이 겹치면 아래 검증기가 경고합니다.")]
    [SerializeField, Min(0f)] private float _villageCoreRadius = 10f;

    // ---------------------------------------------------------------- 설치물

    [Header("설치물 — 마을 코어 안")]
    [Tooltip("그림 스테이션이 놓이는 링의 반경. 개수와 각도는 집과 같습니다 — "
        + "\"내 스테이션과 같은 방향의 집이 내 집\" 규칙 때문에 독립값이 아닙니다.")]
    [SerializeField, Min(0f)] private float _stationRingRadius = 3.2f;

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
    [SerializeField, Min(0f)] private float _houseRingRadius = 42f;
    [SerializeField, Min(1)] private int _houseCount = 4;

    // ---------------------------------------------------------------- 장식 스캐터

    [Header("장식 스캐터 — 안쪽부터 바깥쪽 순서")]
    [Tooltip("집 방향을 중심으로 비워 둘 각도 폭(± 도).")]
    [SerializeField, Range(0f, 90f)] private float _houseClearanceDeg = 20f;

    [SerializeField] private ScatterRingSettings _smallDecorRing = new ScatterRingSettings
    { RadiusMin = 10f, RadiusMax = 20f, Count = 26, ScaleMin = 0.8f, ScaleMax = 1.4f, AvoidHouseAngles = false };

    [SerializeField] private ScatterRingSettings _innerTreeRing = new ScatterRingSettings
    { RadiusMin = 20f, RadiusMax = 34f, Count = 30, ScaleMin = 0.85f, ScaleMax = 1.25f, AvoidHouseAngles = false };

    [SerializeField] private ScatterRingSettings _outerTreeRing = new ScatterRingSettings
    { RadiusMin = 36f, RadiusMax = 48f, Count = 34, ScaleMin = 0.9f, ScaleMax = 1.3f, AvoidHouseAngles = true };

    [Tooltip("산 바로 앞 방풍림. 예전에는 최대 반경이 50이라 산 안쪽 면(48)을 2m 뚫고 "
        + "들어가 나무 밑동이 산비탈에 파묻혀 있었습니다.")]
    [SerializeField] private ScatterRingSettings _windbreakRing = new ScatterRingSettings
    { RadiusMin = 44f, RadiusMax = 48f, Count = 22, ScaleMin = 0.95f, ScaleMax = 1.35f, AvoidHouseAngles = false };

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

    // ---------------------------------------------------------------- 산 경계

    [Header("산 경계")]
    [Tooltip("산의 안쪽 면이 놓이는 반경. 플레이어가 실제로 막히는 벽의 위치입니다.")]
    [SerializeField, Min(0f)] private float _mountainInnerEdgeRadius = 48f;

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

    public float CatSpawnRadiusMin => _catSpawnRadiusMin;
    public float CatSpawnRadiusMax => _catSpawnRadiusMax;
    public float CatRoamRadiusMin => _catRoamRadiusMin;
    public float CatRoamRadiusMax => _catRoamRadiusMax;

    public float WhaleSpawnRadiusMin => _whaleSpawnRadiusMin;
    public float WhaleSpawnRadiusMax => _whaleSpawnRadiusMax;
    public float WhaleRoamRadiusMin => _whaleRoamRadiusMin;
    public float WhaleRoamRadiusMax => _whaleRoamRadiusMax;

    public float MountainInnerEdgeRadius => _mountainInnerEdgeRadius;
    public float MountainHalfWidth => _mountainHalfWidth;
    public int MountainCount => _mountainCount;

    // ---------------------------------------------------------------- 파생값 (노출하지 않음)

    /// <summary>원점에서 지면 가장자리까지의 축 방향 거리입니다.</summary>
    public float GroundHalfExtent => _groundSize * 0.5f;

    /// <summary>산 중심이 놓이는 반경. 중심을 안쪽 면보다 반폭만큼 바깥으로 밀면
    /// 산의 안쪽 면이 정확히 <see cref="MountainInnerEdgeRadius"/>에 걸립니다.</summary>
    public float MountainRingRadius => _mountainInnerEdgeRadius + _mountainHalfWidth;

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
        Debug.LogWarning($"[MapLayoutConfig] 배치 제약 {issues.Count}건이 어긋났습니다:\n· "
            + string.Join("\n· ", issues), this);
    }
}
