using System;
using System.Collections.Generic;

/// <summary>
/// 한 번의 QTE 시도에 쓰이는 키 시퀀스입니다.
///
/// <b>이 값은 클라이언트가 만들지 않습니다.</b> 팀 합의에 따라 시퀀스는 호스트/서버가
/// 발급하고 클라이언트는 받아서 표시·입력만 합니다. 클라이언트가 만들면 화면에 뜨기 전에
/// 정답을 알 수 있어 QTE가 무의미해지기 때문입니다.
///
/// 지금은 아직 와이어 경로가 없어 <see cref="LocalQteChallengeSource"/>가 임시로
/// 만들지만, 이 타입 자체는 서버가 보내는 <c>QteChallengeChange</c>의 필드를 그대로
/// 담을 수 있는 형태로 두었습니다 — <c>attemptId</c>, <c>stepIndex</c>, <c>keys[]</c>,
/// <c>deadlineTick</c>이 각각 <see cref="AttemptId"/>, 단계 인덱스, 단계별 키,
/// <see cref="StageSeconds"/>에 대응합니다.
/// </summary>
public sealed class QteChallenge
{
    private readonly eQteKey[][] _stages;

    public QteChallenge(
        ulong attemptId,
        eQtePurpose purpose,
        float stageSeconds,
        eQteKey[][] stages)
    {
        if (stages == null || stages.Length == 0)
        {
            throw new ArgumentException(
                "QTE 챌린지에는 최소 한 단계가 있어야 합니다.", nameof(stages));
        }

        for (int i = 0; i < stages.Length; i++)
        {
            if (stages[i] == null || stages[i].Length == 0)
            {
                throw new ArgumentException(
                    $"QTE 단계 {i}의 키 시퀀스가 비어 있습니다.", nameof(stages));
            }
        }

        if (stageSeconds <= 0f)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stageSeconds), "QTE 제한 시간은 0보다 커야 합니다.");
        }

        AttemptId = attemptId;
        Purpose = purpose;
        StageSeconds = stageSeconds;
        _stages = stages;
    }

    /// <summary>호스트가 발급한 시도 ID입니다. 와이어의 <c>attemptId</c>와 같습니다.</summary>
    public ulong AttemptId { get; }

    public eQtePurpose Purpose { get; }

    /// <summary>한 단계에 주어지는 시간(초)입니다. 단계마다 다시 채워집니다.</summary>
    public float StageSeconds { get; }

    /// <summary>연속으로 성공해야 하는 단계 수입니다. 탈옥만 3이고 나머지는 1입니다.</summary>
    public int StageCount => _stages.Length;

    /// <summary>단계 하나의 키 시퀀스입니다.</summary>
    public IReadOnlyList<eQteKey> KeysOf(int stageIndex)
    {
        if (stageIndex < 0 || stageIndex >= _stages.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(stageIndex));
        }

        return _stages[stageIndex];
    }
}
