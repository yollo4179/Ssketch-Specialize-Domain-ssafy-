using System;

/// <summary>
/// Entity 한 명의 최근 snapshot을 담는 고정 크기 링 버퍼입니다 (명세 §8의 SnapshotBuffer).
///
/// Jira 기준으로 최근 2~3개만 있으면 보간에 충분합니다. 더 쌓아 두면 지연만 늘고,
/// 어차피 오래된 snapshot으로 그릴 일은 없습니다.
/// </summary>
public sealed class CharacterSnapshotBuffer
{
    /// <summary>보관할 snapshot 수입니다.</summary>
    public const int Capacity = 3;

    private readonly CharacterSnapshot[] _snapshots = new CharacterSnapshot[Capacity];

    /// <summary>다음에 덮어쓸 칸입니다. 가장 오래된 칸이기도 합니다.</summary>
    private int _head;

    public CharacterSnapshotBuffer(ushort entityIdentifier, ulong playerIdentifier)
    {
        EntityIdentifier = entityIdentifier;
        PlayerIdentifier = playerIdentifier;
    }

    public ushort EntityIdentifier { get; }

    /// <summary>이 Entity에 대응하는 PlayerId입니다. 닉네임·스킨 조회에 씁니다.</summary>
    public ulong PlayerIdentifier { get; }

    /// <summary>지금 들고 있는 snapshot 수입니다. 최대 <see cref="Capacity"/>.</summary>
    public int Count { get; private set; }

    public bool HasAny => Count > 0;

    /// <summary>가장 최근 snapshot입니다. 비어 있으면 예외입니다.</summary>
    public CharacterSnapshot Latest
    {
        get
        {
            if (Count == 0)
                throw new InvalidOperationException(
                    $"Entity {EntityIdentifier} has no snapshot yet.");
            return GetFromNewest(0);
        }
    }

    /// <summary>가장 최근 snapshot을 받은 로컬 시각입니다. 비어 있으면 음수입니다.</summary>
    public float LastReceivedAt => Count == 0 ? -1f : GetFromNewest(0).ReceivedAt;

    /// <summary>
    /// 0이 가장 최근입니다. 범위를 벗어나면 false입니다.
    /// </summary>
    public bool TryGetFromNewest(int indexFromNewest, out CharacterSnapshot snapshot)
    {
        if (indexFromNewest < 0 || indexFromNewest >= Count)
        {
            snapshot = default;
            return false;
        }

        snapshot = GetFromNewest(indexFromNewest);
        return true;
    }

    /// <summary>
    /// snapshot 하나를 넣습니다. 호출 전에 최신성 검사를 마쳐야 합니다 —
    /// 버퍼는 순서를 판단하지 않고 들어온 대로 쌓습니다.
    /// </summary>
    public void Push(in CharacterSnapshot snapshot)
    {
        _snapshots[_head] = snapshot;
        _head = (_head + 1) % Capacity;
        if (Count < Capacity) Count++;
    }

    public void Clear()
    {
        Count = 0;
        _head = 0;
    }

    /// <summary>
    /// <paramref name="renderTime"/> 시점을 감싸는 snapshot 두 개와 그 사이 보간 계수를
    /// 찾습니다. 호출자가 <c>지금 - 보간지연</c>을 넘겨줍니다.
    /// </summary>
    /// <remarks>
    /// 정책은 담지 않습니다 — 얼마나 뒤를 그릴지, 외삽을 얼마나 허용할지는 호출자의
    /// 설정값입니다. 여기서는 버퍼가 아는 사실만 돌려줍니다.
    ///
    /// 반환값이 false면 그릴 근거가 없다는 뜻입니다(버퍼가 비었을 때만).
    /// <paramref name="t"/>가 1을 넘으면 renderTime이 가장 최근 snapshot보다 미래라는
    /// 뜻이고, 그때 외삽할지 최신값에 멈출지는 호출자가 정합니다.
    /// </remarks>
    public bool TrySample(
        float renderTime,
        out CharacterSnapshot from,
        out CharacterSnapshot to,
        out float t)
    {
        from = default;
        to = default;
        t = 0f;

        if (Count == 0) return false;

        if (Count == 1)
        {
            from = to = GetFromNewest(0);
            return true;
        }

        // 가장 최근부터 거슬러 올라가며 renderTime을 감싸는 구간을 찾는다.
        for (int newer = 0; newer < Count - 1; newer++)
        {
            CharacterSnapshot candidateTo = GetFromNewest(newer);
            CharacterSnapshot candidateFrom = GetFromNewest(newer + 1);

            if (renderTime < candidateFrom.ReceivedAt) continue;

            from = candidateFrom;
            to = candidateTo;
            t = Normalize(renderTime, candidateFrom.ReceivedAt, candidateTo.ReceivedAt);
            return true;
        }

        // renderTime이 버퍼에 있는 가장 오래된 snapshot보다도 과거다.
        // 보간 지연을 버퍼가 감당하지 못하는 상황이라 가장 오래된 값으로 고정한다.
        from = to = GetFromNewest(Count - 1);
        return true;
    }

    private CharacterSnapshot GetFromNewest(int indexFromNewest)
    {
        // _head는 다음에 쓸 칸이므로 그 바로 앞이 가장 최근이다.
        int index = (_head - 1 - indexFromNewest) % Capacity;
        if (index < 0) index += Capacity;
        return _snapshots[index];
    }

    private static float Normalize(float value, float start, float end)
    {
        float span = end - start;

        // 같은 프레임에 두 snapshot이 들어오면 span이 0이 된다. 나누면 무한대가 되고
        // 그 값이 Vector3.Lerp를 거쳐 Transform까지 흘러간다.
        if (span <= 0f) return 1f;

        float normalized = (value - start) / span;
        return normalized < 0f ? 0f : normalized;
    }
}
