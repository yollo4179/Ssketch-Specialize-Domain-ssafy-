using System;

/// <summary>
/// <b>임시 구현입니다.</b> 네트워크 경로가 붙기 전까지만 씁니다.
///
/// 실제 계약은 "키 시퀀스는 호스트/서버가 생성한다"이고, 클라이언트가 만드는 시퀀스는
/// 치팅을 막지 못합니다. 그래서 이 클래스는 <b>조작감과 연출을 검증하기 위한 것</b>이지
/// 보안 경계가 아닙니다. 서버 발급 경로가 생기면 통째로 교체하십시오.
/// </summary>
public sealed class LocalQteChallengeSource : IQteChallengeSource
{
    private readonly Random _random;
    private ulong _nextAttemptId = 1;

    public LocalQteChallengeSource(int seed)
    {
        _random = new Random(seed);
    }

    public LocalQteChallengeSource()
        : this(Environment.TickCount)
    {
    }

    public QteChallenge Issue(eQtePurpose purpose)
    {
        int stageCount = SecurityRules.StageCountFor(purpose);
        eQteKey[][] stages = new eQteKey[stageCount][];

        for (int stage = 0; stage < stageCount; stage++)
        {
            eQteKey[] keys = new eQteKey[SecurityRules.SequenceLength];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = QteKeys.Pool[_random.Next(QteKeys.PoolSize)];
            }

            stages[stage] = keys;
        }

        return new QteChallenge(
            _nextAttemptId++,
            purpose,
            SecurityRules.SecondsFor(purpose),
            stages);
    }
}
