using UnityEngine;

/// <summary>
/// 결투장(동점일 때 장외패로 가리는 무대)의 배치 수치입니다.
///
/// 최종 점수가 동점이면 우승자를 조용히 정하지 않고 데스매치로 가립니다
/// (<see cref="MatchDirector.RequiresDeathmatch"/>). 그 데스매치가 벌어지는 곳입니다.
///
/// <b>무대는 개울 숲 대기방과 같은 지형입니다.</b> 처음에는 돌 원판을 따로 구웠는데,
/// 그 지형이 원래 허공에 뜬 40×40m 섬이고 가장자리가 끊기는 것을 막이로 가려 둔 것뿐이라
/// 막이만 걷으면 그대로 무대가 됩니다(<see cref="DuelArenaBootstrap"/>). 지형 y 범위는
/// -2.43 ~ 3.50 이고 반경 20m 까지 사방이 딛힙니다.
///
/// <b>지하 300m 간격 규칙을 씁니다.</b> 마을과 같은 XZ 원점을 쓰되 y 만 내려
/// (<see cref="OriginY"/>) 마을 계산과 간섭하지 않습니다. 대기 마당 -300m · 버드나무
/// 마을 -600m · 개울 숲 -900m 아래인 -1200m 입니다.
///
/// 설정 에셋을 연결하지 않아도 <see cref="CreateDefault"/>의 코드 기본값으로 동작합니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-2).
/// </summary>
[CreateAssetMenu(fileName = "DuelArenaConfig", menuName = "Game/Map/Duel Arena Config")]
public sealed class DuelArenaConfig : ScriptableObject
{
    [Header("위치")]
    [Tooltip("마을(y=0)에서 얼마나 아래에 결투장을 둘지. 지하는 300m 간격으로 대기 마당"
        + "(-300) · 버드나무 마을(-600) · 개울 숲(-900)이 잡고 있어 그 아래입니다. "
        + "특히 개울 숲과 같은 지형을 쓰므로 그쪽과 겹치면 안 됩니다.")]
    [SerializeField] private float _originY = -1200f;

    [Header("무대")]
    [Tooltip("결투용으로 축소한 전용 지형입니다. 비어 있으면 기존 개울 숲 지형을 사용합니다.")]
    [SerializeField] private GameObject _environmentPrefab;

    [Tooltip("무대로 보는 반경(m). 섬 지형이 사방으로 딛히는 거리에서 잰 값입니다. "
        + "이 안에 있는 승강장·그물을 결투 중에 닫습니다.")]
    [SerializeField, Min(4f)] private float _arenaRadius = 20f;

    [Header("시작 위치")]
    [Tooltip("참가자를 세울 링의 반지름(m). 무대 반경보다 넉넉히 작아야 합니다 — "
        + "시작하자마자 가장자리면 첫 밀침에 끝납니다.")]
    [SerializeField, Min(1f)] private float _spawnRingRadius = 9f;

    [Header("장외 판정")]
    [Tooltip("이 높이보다 아래로 내려가면 장외로 봅니다(결투장 원점 기준 상대값, 음수). "
        + "지형 최저점(-2.43m)보다 충분히 아래여야 개울에 발이 잠기는 것으로 탈락하지 "
        + "않습니다.")]
    [SerializeField] private float _eliminationDepth = -8f;

    [Tooltip("원격 캐릭터의 위치를 모르는 채로 몇 초까지 봐줄지. 방을 잠깐 나가거나 "
        + "스킨을 갈아끼우는 동안 한두 프레임 비는데, 그 순간을 장외로 세면 멀쩡히 "
        + "서 있던 사람이 집니다. 반대로 아예 안 세면 나가 버린 사람 때문에 판이 "
        + "끝나지 않습니다.")]
    [SerializeField, Min(0f)] private float _missingGraceSeconds = 3f;

    [Tooltip("승부가 난 뒤 결과를 보여 주고 엔딩으로 넘어가기까지의 시간(초). "
        + "0 이면 떨어지는 순간 화면이 넘어가 아무도 결과를 못 봅니다.")]
    [SerializeField, Min(0f)] private float _resultHoldSeconds = 2.5f;

    [Header("결투 가열")]
    [Tooltip("시작 수치에서 끝 수치까지 올라가는 데 걸리는 시간(초). 이 시간이 지나면 "
        + "끝 수치로 고정됩니다.")]
    [SerializeField, Min(1f)] private float _escalationSeconds = 60f;

    [Tooltip("결투 시작 시점의 맨손 밀침 속도(m/s). 저항하지 않는 상대는 "
        + "P²/(2×감쇠 4) 만큼 밀리므로 평소 값 1.2 는 0.18m, 2.5 는 0.78m 입니다 — "
        + "비틀거리는 것이 눈에 보이되 승부를 가르지는 않는 크기입니다. 4 는 2m 라 "
        + "시작부터 확 밀려 가열이 드러나지 않았습니다. 반대로 8 이상에서 시작하면 "
        + "첫 대부터 걸어 나오는 상대까지 밀려 가열이 의미를 잃습니다.")]
    [SerializeField, Min(0f)] private float _pushSpeedStart = 2.5f;

    [Tooltip("가열이 끝났을 때의 맨손 밀침 속도(m/s). 걷기(4m/s)로 버티는 상대를 "
        + "밀어내려면 8 을, 달려서(7m/s) 버티는 상대까지 밀려면 14 를 넘어야 합니다. "
        + "저항하지 않는 상대는 P²/(2×감쇠 4) 만큼 날아가는데, 14 는 24m 라 무대 "
        + "반경 20m 를 한 방에 넘겨서 11(약 15m)로 낮췄습니다. 8 아래로 내리면 "
        + "걸어 나오는 것만으로 상쇄돼 가열이 무의미해집니다.")]
    [SerializeField, Min(0f)] private float _pushSpeedEnd = 11f;

    [Tooltip("결투 시작 시점에 기절시킨 상대를 위로 띄우는 속도(m/s). 중력이 -20 "
        + "이므로 체공은 이 값의 1/10 초, 정점은 값²/40 m 입니다(4 면 0.4초·0.8m). "
        + "0 이면 띄우지 않고 평소처럼 제자리에서 기절합니다.")]
    [SerializeField, Min(0f)] private float _launchSpeedStart = 4f;

    [Tooltip("가열이 끝났을 때 기절시킨 상대를 띄우는 속도(m/s). 9 면 0.9초 체공에 "
        + "정점 2.0m 입니다. 띄워 둔 동안에는 공중 가속(8m/s²)이 낮고 착지까지 "
        + "조작이 막혀, 그 사이 수평 밀침이 고스란히 거리로 바뀝니다. 체공이 길수록 "
        + "그 거리가 늘어나므로 밀침과 함께 보고 조정하십시오.")]
    [SerializeField, Min(0f)] private float _launchSpeedEnd = 9f;

    [Header("결투 분위기")]
    [SerializeField] private Material _moodSkybox;
    public Material MoodSkybox => _moodSkybox;
    [Tooltip("결투 동안의 환경광입니다. 낮게 잡을수록 그늘이 깊어집니다.")]
    [SerializeField] private Color _moodAmbient = new Color(0.10f, 0.08f, 0.12f);

    [Tooltip("결투 동안의 안개 색입니다. 섬 가장자리가 안개에 묻혀 낭떠러지가 더 "
        + "아득해 보입니다.")]
    [SerializeField] private Color _moodFogColor = new Color(0.14f, 0.10f, 0.13f);

    [Tooltip("안개 농도(ExponentialSquared). 너무 짙으면 상대가 안 보여 밀어내기가 "
        + "성립하지 않습니다.")]
    [SerializeField, Range(0f, 0.2f)] private float _moodFogDensity = 0.035f;

    [Tooltip("결투 동안의 햇빛 색입니다. 붉게 기울이면 노을 직전처럼 읽힙니다.")]
    [SerializeField] private Color _moodSunColor = new Color(0.85f, 0.42f, 0.34f);

    [Tooltip("결투 동안의 햇빛 세기. 0 이면 형체만 보입니다.")]
    [SerializeField, Min(0f)] private float _moodSunIntensity = 0.55f;

    [Tooltip("결투 동안 흐를 음악입니다. <b>비워 두면 화면만 바뀌고 소리는 그대로</b>"
        + "입니다 — 저장소에 올라와 있는 음원이 마을 분위기뿐이라 기본값이 비어 있습니다.")]
    [SerializeField] private AudioClip _moodMusic;

    [SerializeField, Range(0f, 1f)] private float _moodMusicVolume = 0.6f;

    public float OriginY => _originY;
    public Vector3 Origin => new Vector3(0f, _originY, 0f);
    public float ArenaRadius => _arenaRadius;
    public GameObject EnvironmentPrefab => _environmentPrefab;
    public float SpawnRingRadius => _spawnRingRadius;
    public float EliminationDepth => _eliminationDepth;
    public float MissingGraceSeconds => _missingGraceSeconds;
    public float ResultHoldSeconds => _resultHoldSeconds;
    public float EscalationSeconds => _escalationSeconds;
    public float PushSpeedStart => _pushSpeedStart;
    public float PushSpeedEnd => _pushSpeedEnd;
    public float LaunchSpeedStart => _launchSpeedStart;
    public float LaunchSpeedEnd => _launchSpeedEnd;
    public Color MoodAmbient => _moodAmbient;
    public Color MoodFogColor => _moodFogColor;
    public float MoodFogDensity => _moodFogDensity;
    public Color MoodSunColor => _moodSunColor;
    public float MoodSunIntensity => _moodSunIntensity;
    public AudioClip MoodMusic => _moodMusic;
    public float MoodMusicVolume => _moodMusicVolume;

    /// <summary>장외로 보는 절대 높이입니다. 사람이 암산하지 않게 여기서 더합니다.</summary>
    public float EliminationY => _originY + _eliminationDepth;

    /// <summary>
    /// 걸어 내려온 사람이 서는 자리, 그리고 떨어진 사람을 받아 주는 자리입니다.
    /// </summary>
    /// <remarks>
    /// <b>높이는 여기서 정하지 않습니다.</b> 무대가 평평한 원판이던 시절에는 두께로
    /// 계산할 수 있었지만, 지금은 기복 있는 지형이라 같은 XZ 라도 발밑 높이가 다릅니다
    /// (반경 2m 만 나가도 -1.70 ~ -0.42). 설정은 <b>어느 XZ 인지</b>만 정하고,
    /// 실제 높이는 <see cref="DuelArenaBootstrap"/> 가 그 자리에 레이를 쏴서 찾습니다.
    /// </remarks>
    public Vector3 ArrivalPoint => Origin;

    /// <summary>
    /// 참가자 한 명의 시작 XZ 입니다. 원 둘레에 고르게 세웁니다.
    /// </summary>
    /// <remarks>
    /// 돌려주는 y 는 <see cref="Origin"/> 높이일 뿐 <b>발밑이 아닙니다</b> — 위와 같은
    /// 이유로 부르는 쪽이 지형에 내려놓아야 합니다.
    /// </remarks>
    public Vector3 SpawnPoint(int slotIndex, int slotCount)
    {
        if (slotCount <= 0) slotCount = 1;

        float angle = Mathf.PI * 2f * (slotIndex % slotCount) / slotCount;
        return Origin + new Vector3(
            Mathf.Cos(angle) * _spawnRingRadius, 0f, Mathf.Sin(angle) * _spawnRingRadius);
    }

    public static DuelArenaConfig CreateDefault() => CreateInstance<DuelArenaConfig>();

    private void OnValidate()
    {
        if (_spawnRingRadius >= _arenaRadius)
        {
            LogPrinter.LogWarning(
                $"[DuelArena] 시작 링({_spawnRingRadius}m)이 무대 반경({_arenaRadius}m) "
                + "밖입니다. 시작하자마자 떨어집니다.", this);
        }

        // 걷기 4m/s 의 두 배입니다. 이 아래에서는 맞은 쪽이 걸어 나오는 것만으로
        // 밀림이 상쇄돼, 때려도 제자리인 구간이 됩니다.
        if (_pushSpeedEnd < 8f)
        {
            LogPrinter.LogWarning(
                $"[DuelArena] 최종 밀침({_pushSpeedEnd}m/s)이 걷기 속도의 2배(8m/s)에 "
                + "미치지 않습니다. 맞은 쪽이 걸어 나오면 밀려나지 않습니다.", this);
        }

        if (_pushSpeedEnd < _pushSpeedStart || _launchSpeedEnd < _launchSpeedStart)
        {
            LogPrinter.LogWarning(
                "[DuelArena] 가열 끝 수치가 시작 수치보다 작습니다. 시간이 갈수록 "
                + "약해집니다.", this);
        }

        // 섬 지형의 최저점은 -2.43m 입니다. 그보다 위를 기준으로 삼으면 개울에 발이
        // 잠기거나 낮은 골에 내려선 사람이 탈락으로 잡힙니다.
        if (_eliminationDepth > -4f)
        {
            LogPrinter.LogWarning(
                $"[DuelArena] 장외 높이({_eliminationDepth}m)가 지형 최저점(-2.43m)에 "
                + "너무 가깝습니다. 낮은 골에 선 사람이 탈락으로 잡힐 수 있습니다.", this);
        }
    }
}
