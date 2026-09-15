using UnityEngine;

/// <summary>
/// 결투장(동점일 때 장외패로 가리는 공간)의 배치 수치입니다.
///
/// 최종 점수가 동점이면 우승자를 조용히 정하지 않고 데스매치로 가립니다
/// (<see cref="MatchDirector.RequiresDeathmatch"/>). 그 데스매치가 벌어지는 곳입니다.
///
/// <b>대기 마당·개울 숲과 같은 자리 규칙을 씁니다.</b> 마을과 같은 XZ 원점을 쓰되 y만
/// 내려서(<see cref="OriginY"/>) 마을의 산·나무·길 계산과 간섭하지 않습니다. 지하는 이미
/// 300m 간격으로 자리가 잡혀 있습니다 — 대기 마당 -300m, 버드나무 마을 -600m, 개울 숲
/// -900m. 그래서 결투장은 그 아래 <b>-1200m</b> 입니다.
///
/// <b>버드나무 마을(-600m)이 지금 꺼져 있어도 그 자리를 물려받지 않습니다.</b> 누가 그
/// 맵을 다시 켜는 순간 결투장에서 떨어진 사람이 그 바닥에 착지해, <b>아무도 장외로
/// 잡히지 않는 채 판이 끝나지 않습니다</b>. 그런 고장은 화면상 정상으로 보여서 원인을
/// 찾기 어렵습니다 — 빈 자리를 쓰는 값이 300m 더 내려가는 것뿐이라면 내려가는 편이
/// 쌉니다.
///
/// <b>둘레를 막지 않습니다.</b> 대기 마당은 산으로 둘러싸 빠져나가지 못하게 했지만,
/// 결투장은 <b>밀려나 떨어지는 것이 승부</b>라 가장자리가 낭떠러지여야 합니다. 대신
/// 가장자리를 눈으로 알 수 있게 테두리 바위를 <b>바닥 안쪽에</b> 둘러 둡니다 — 벽이
/// 아니라 표시입니다.
///
/// 설정 에셋을 연결하지 않아도 <see cref="CreateDefault"/>의 코드 기본값으로 동작합니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-2).
/// </summary>
[CreateAssetMenu(fileName = "DuelArenaConfig", menuName = "Game/Map/Duel Arena Config")]
public sealed class DuelArenaConfig : ScriptableObject
{
    [Header("위치")]
    [Tooltip("마을(y=0)에서 얼마나 아래에 결투장을 둘지. 지하는 300m 간격으로 대기 마당"
        + "(-300) · 버드나무 마을(-600, 지금은 꺼져 있음) · 개울 숲(-900)이 잡고 있어 "
        + "그 아래입니다. 겹치면 떨어진 사람이 그 맵 바닥에 착지해 장외가 성립하지 "
        + "않습니다 — 꺼진 맵도 누가 다시 켜면 같은 일이 납니다.")]
    [SerializeField] private float _originY = -1200f;

    [Header("무대")]
    [Tooltip("싸우는 원판의 반지름(m). 너무 넓으면 밀어내기가 성립하지 않고, 너무 좁으면 "
        + "시작하자마자 떨어집니다.")]
    [SerializeField, Min(4f)] private float _platformRadius = 14f;

    [Tooltip("원판의 두께(m). 옆에서 봤을 때 바닥이 판처럼 보이게 하는 값입니다.")]
    [SerializeField, Min(0.2f)] private float _platformThickness = 1.5f;

    [Tooltip("가장자리를 알리는 테두리 바위의 개수. 벽이 아니라 표시라 촘촘할 필요는 "
        + "없습니다 — 사이로 밀려 떨어지는 것이 정상입니다.")]
    [SerializeField, Min(0)] private int _rimRockCount = 16;

    [Tooltip("테두리 바위를 원판 가장자리에서 얼마나 안쪽에 둘지(m). 0 이면 가장자리에 "
        + "걸쳐 서고, 값이 크면 안쪽으로 들어와 실제로 싸우는 면적이 줄어듭니다.")]
    [SerializeField, Min(0f)] private float _rimRockInset = 0.8f;

    [Tooltip("테두리 바위 한 개의 목표 높이(m). 원본 Synty 바위는 0.3m 자갈이라 "
        + "그대로 놓으면 보이지 않습니다. 빌더가 원본 크기에서 배율을 역산하므로 "
        + "에셋을 바꿔도 높이는 유지됩니다. 캐릭터 키(1.65m)보다 낮게 두어 "
        + "밀려서 넘어갈 수 있게 합니다 — 벽이 되면 장외가 안 나옵니다.")]
    [SerializeField, Min(0.1f)] private float _rimRockHeight = 1.1f;

    [Header("시작 위치")]
    [Tooltip("참가자를 세울 링의 반지름(m). 원판 반지름보다 작아야 합니다 — "
        + "OnValidate 가 검사합니다.")]
    [SerializeField, Min(1f)] private float _spawnRingRadius = 9f;

    [Header("장외 판정")]
    [Tooltip("이 높이보다 아래로 내려가면 장외로 봅니다(결투장 원점 기준 상대값, 음수). "
        + "원판 두께보다 충분히 아래여야 발이 잠깐 빠지는 것으로 탈락하지 않습니다.")]
    [SerializeField] private float _eliminationDepth = -8f;

    [Tooltip("원격 캐릭터의 위치를 모르는 채로 몇 초까지 봐줄지. 방을 잠깐 나가거나 "
        + "스킨을 갈아끼우는 동안 한두 프레임 비는데, 그 순간을 장외로 세면 멀쩡히 "
        + "서 있던 사람이 집니다. 반대로 아예 안 세면 나가 버린 사람 때문에 판이 "
        + "끝나지 않습니다.")]
    [SerializeField, Min(0f)] private float _missingGraceSeconds = 3f;

    [Tooltip("승부가 난 뒤 결과를 보여 주고 엔딩으로 넘어가기까지의 시간(초). "
        + "0 이면 떨어지는 순간 화면이 넘어가 아무도 결과를 못 봅니다.")]
    [SerializeField, Min(0f)] private float _resultHoldSeconds = 2.5f;

    public float OriginY => _originY;
    public Vector3 Origin => new Vector3(0f, _originY, 0f);
    public float PlatformRadius => _platformRadius;
    public float PlatformThickness => _platformThickness;
    public int RimRockCount => _rimRockCount;
    public float RimRockInset => _rimRockInset;
    public float RimRockHeight => _rimRockHeight;
    public float SpawnRingRadius => _spawnRingRadius;
    public float EliminationDepth => _eliminationDepth;
    public float MissingGraceSeconds => _missingGraceSeconds;
    public float ResultHoldSeconds => _resultHoldSeconds;

    /// <summary>장외로 보는 절대 높이입니다. 사람이 암산하지 않게 여기서 더합니다.</summary>
    public float EliminationY => _originY + _eliminationDepth;

    /// <summary>
    /// 걸어 내려온 사람이 서는 자리입니다. <see cref="TeleportNetworkConfig"/>의
    /// <c>duelarena</c> 도착 좌표와 같은 자리여야 합니다 — 떨어진 사람을 받아 주는
    /// 곳도 여기입니다.
    /// </summary>
    public Vector3 ArrivalPoint =>
        Origin + new Vector3(0f, _platformThickness * 0.5f + 0.2f, 4f);

    /// <summary>테두리 바위가 실제로 서는 반지름입니다.</summary>
    public float RimRockRadius => Mathf.Max(0f, _platformRadius - _rimRockInset);

    /// <summary>참가자 한 명의 시작 위치입니다. 원 둘레에 고르게 세우고 중앙을 보게 합니다.</summary>
    public Vector3 SpawnPoint(int slotIndex, int slotCount)
    {
        if (slotCount <= 0) slotCount = 1;

        float angle = Mathf.PI * 2f * (slotIndex % slotCount) / slotCount;
        return Origin + new Vector3(
            Mathf.Cos(angle) * _spawnRingRadius,
            _platformThickness * 0.5f,
            Mathf.Sin(angle) * _spawnRingRadius);
    }

    public static DuelArenaConfig CreateDefault() => CreateInstance<DuelArenaConfig>();

    private void OnValidate()
    {
        if (_spawnRingRadius >= _platformRadius)
        {
            Debug.LogWarning(
                $"[DuelArena] 시작 링({_spawnRingRadius}m)이 원판({_platformRadius}m) 밖입니다. "
                + "시작하자마자 떨어집니다.", this);
        }

        if (_eliminationDepth >= -_platformThickness)
        {
            Debug.LogWarning(
                $"[DuelArena] 장외 높이({_eliminationDepth}m)가 원판 두께({_platformThickness}m) "
                + "안쪽입니다. 원판 위에 서 있는 사람이 탈락으로 잡힙니다.", this);
        }

        if (_rimRockInset >= _platformRadius)
        {
            Debug.LogWarning(
                $"[DuelArena] 테두리 바위 안쪽 여백({_rimRockInset}m)이 원판 반지름보다 큽니다.",
                this);
        }
    }
}
