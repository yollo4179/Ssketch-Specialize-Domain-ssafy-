using UnityEngine;

/// <summary>
/// 대기 마당(맵 아래에 있는 별도 공간)의 배치 수치입니다.
///
/// <b>Room 기능과 다릅니다.</b> <c>Features/Room</c>은 서버의 방(명단·준비·스킨 번호)을
/// 다루고, 여기는 <b>플레이어가 실제로 걸어 다니는 물리 공간</b>입니다. 이름이 비슷해
/// 헷갈리기 쉬우니 이 문단을 지우지 마십시오.
///
/// 마당은 마을 지하 <see cref="OriginY"/>(기본 -300m)에 있습니다. 마을과 같은 XZ 원점을
/// 쓰되 y만 내려서, 마을의 산·나무·길 계산(<see cref="MapLayoutConfig"/>)과 서로 간섭하지
/// 않습니다. 내려가는 방법은 텔레포트 장치뿐입니다.
///
/// <see cref="MapLayoutConfig"/>와 같은 규칙을 따릅니다 — 파생 수치는 프로퍼티로 두고
/// 사람이 암산하지 않게 하며, 어긋난 값은 <see cref="OnValidate"/>가 콘솔 경고로 잡습니다.
/// 설정 에셋을 연결하지 않아도 <see cref="CreateDefault"/>의 코드 기본값으로 동작합니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-2).
/// </summary>
[CreateAssetMenu(fileName = "WaitingYardConfig", menuName = "Game/Map/Waiting Yard Config")]
public sealed class WaitingYardConfig : ScriptableObject
{
    [Header("위치")]
    [Tooltip("마을(y=0)에서 얼마나 아래에 마당을 둘지. 마을의 산 콜라이더와 겹치지 않을 만큼 "
        + "충분히 내려야 합니다.")]
    [SerializeField] private float _originY = -300f;

    [Header("마당")]
    [Tooltip("평평한 바닥의 반지름(m). 산 중심 링보다 커야 산 밑까지 바닥이 깔려 "
        + "마당 가장자리로 하늘이 비치지 않습니다.")]
    [SerializeField, Min(4f)] private float _groundRadius = 64f;

    [Tooltip("산 안쪽 면까지의 거리(m). 이 안쪽이 실제로 돌아다니는 공간입니다.")]
    [SerializeField, Min(4f)] private float _mountainInnerEdgeRadius = 24f;

    [Tooltip("산 하나의 반쪽 폭(m). 마을과 같은 SM_Terrain_Mountain 을 쓰므로 기본값도 같습니다.")]
    [SerializeField, Min(1f)] private float _mountainHalfWidth = 30f;

    [Tooltip("둘러 세울 산의 개수. 적으면 사이가 벌어져 플레이어가 빠져나갑니다 — "
        + "OnValidate 가 검사합니다.")]
    [SerializeField, Min(3)] private int _mountainCount = 14;

    [Header("화판")]
    [Tooltip("이젤을 놓을 링의 반지름(m).")]
    [SerializeField, Min(1f)] private float _easelRingRadius = 7f;

    [SerializeField, Min(1)] private int _easelCount = 4;

    [Header("거울")]
    [Tooltip("거울을 놓을 링의 반지름(m). 이젤 링보다 커야 서로 가리지 않습니다.")]
    [SerializeField, Min(1f)] private float _mirrorRingRadius = 11f;

    [Tooltip("거울 하나가 바꿔 주는 캐릭터입니다. 개수가 곧 거울 개수입니다.")]
    [SerializeField] private ePrefabId[] _mirrorSkins =
    {
        ePrefabId.LOCAL_PLAYER_CAT,
        ePrefabId.LOCAL_PLAYER_DOG,
        ePrefabId.LOCAL_PLAYER_BUNNY,
        ePrefabId.LOCAL_PLAYER_CHICK,
    };

    [Header("텔레포트 (임시 · 테스트용)")]
    [Tooltip("마을 쪽 승강장을 놓을 자리입니다. 마을 코어(반경 10m) 밖이면서 "
        + "그림 스테이션 링과 겹치지 않는 자리여야 합니다.")]
    [SerializeField] private Vector3 _villagePadPosition = new Vector3(14f, 0f, 0f);

    [Tooltip("마당에 내렸을 때 서는 자리입니다(마당 원점 기준 로컬).")]
    [SerializeField] private Vector3 _yardArrivalLocal = new Vector3(0f, 0f, -15f);

    [Tooltip("마을로 돌아왔을 때 서는 자리입니다. 승강장 위에 그대로 겹치면 다시 "
        + "타지므로 조금 옆으로 둡니다.")]
    [SerializeField] private Vector3 _villageArrivalPosition = new Vector3(16.5f, 0f, 0f);

    public float OriginY => _originY;
    public float GroundRadius => _groundRadius;
    public float MountainInnerEdgeRadius => _mountainInnerEdgeRadius;
    public float MountainHalfWidth => _mountainHalfWidth;
    public int MountainCount => _mountainCount;
    public float EaselRingRadius => _easelRingRadius;
    public int EaselCount => _easelCount;
    public float MirrorRingRadius => _mirrorRingRadius;
    public ePrefabId[] MirrorSkins => _mirrorSkins;
    public Vector3 VillagePadPosition => _villagePadPosition;
    public Vector3 VillageArrivalPosition => _villageArrivalPosition;

    /// <summary>마당의 원점입니다. XZ는 마을과 같고 y만 내려갑니다.</summary>
    public Vector3 Origin => new Vector3(0f, _originY, 0f);

    /// <summary>텔레포트로 마당에 내렸을 때 서는 월드 좌표입니다.</summary>
    public Vector3 YardArrivalPosition => Origin + _yardArrivalLocal;

    /// <summary>산 중심이 놓이는 링의 반지름입니다. 안쪽 면이 정확히
    /// <see cref="MountainInnerEdgeRadius"/>에 걸립니다 — <see cref="MapLayoutConfig"/>와 같은 식.</summary>
    public float MountainRingRadius => _mountainInnerEdgeRadius + _mountainHalfWidth;

    public float MountainWidth => _mountainHalfWidth * 2f;

    /// <summary>산 중심 사이의 거리입니다. <see cref="MountainWidth"/>보다 크면 틈이 생깁니다.</summary>
    public float MountainSpacing =>
        2f * Mathf.PI * MountainRingRadius / Mathf.Max(1, _mountainCount);

    public int MirrorCount => _mirrorSkins != null ? _mirrorSkins.Length : 0;

    /// <summary>설정 에셋을 연결하지 않은 씬에서도 마당이 서도록 코드 기본값 인스턴스를 만듭니다.</summary>
    public static WaitingYardConfig CreateDefault() => CreateInstance<WaitingYardConfig>();

    /// <summary>링 위의 한 점을 마당 원점 기준으로 돌려줍니다. 0도가 +Z입니다
    /// (<see cref="MapLayoutConfig.PositionOnRing"/>과 같은 규약).</summary>
    public Vector3 PositionOnRing(float radius, float angleDeg)
    {
        float radians = angleDeg * Mathf.Deg2Rad;
        return Origin + new Vector3(Mathf.Sin(radians) * radius, 0f, Mathf.Cos(radians) * radius);
    }

    /// <summary>i번째 화판/거울의 각도입니다. 개수로 원을 균등하게 나눕니다.</summary>
    public static float RingAngleDeg(int index, int count) =>
        count <= 0 ? 0f : 360f * index / count;

    private void OnValidate()
    {
        var issues = new System.Collections.Generic.List<string>();

        if (MountainRingRadius > _groundRadius)
            issues.Add($"산이 바닥 밖으로 걸칩니다 — 산 중심 링 {MountainRingRadius:0.##}m > "
                + $"바닥 반지름 {_groundRadius:0.##}m. 마당 가장자리와 산 사이로 하늘이 비칩니다.");

        if (MountainSpacing >= MountainWidth)
            issues.Add($"산 사이가 벌어집니다 — 중심 간격 {MountainSpacing:0.##}m ≥ "
                + $"산 폭 {MountainWidth:0.##}m. 개수를 "
                + $"{Mathf.CeilToInt(2f * Mathf.PI * MountainRingRadius / MountainWidth) + 1}개 "
                + "이상으로 늘리세요.");

        if (_mirrorRingRadius >= _mountainInnerEdgeRadius)
            issues.Add($"거울이 산에 묻힙니다 — 거울 링 {_mirrorRingRadius:0.##}m ≥ "
                + $"산 안쪽 면 {_mountainInnerEdgeRadius:0.##}m.");

        if (_easelRingRadius >= _mirrorRingRadius)
            issues.Add($"화판이 거울보다 바깥입니다 — 화판 링 {_easelRingRadius:0.##}m ≥ "
                + $"거울 링 {_mirrorRingRadius:0.##}m. 서로 가립니다.");

        if (_originY > -50f)
            issues.Add($"마당이 마을에 너무 가깝습니다 — y {_originY:0.##}. 마을 산 콜라이더와 "
                + "겹치지 않도록 충분히 내리세요(기본 -300).");

        if (_mirrorSkins != null)
        {
            for (int i = 0; i < _mirrorSkins.Length; i++)
                if (_mirrorSkins[i] == ePrefabId.NONE)
                    issues.Add($"거울 {i}번에 캐릭터가 지정되지 않았습니다.");
        }

        foreach (string issue in issues) LogPrinter.LogWarning($"[WaitingYardConfig] {issue}", this);
    }
}
