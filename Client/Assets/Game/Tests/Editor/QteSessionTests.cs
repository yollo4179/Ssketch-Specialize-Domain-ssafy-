using System.Collections.Generic;
using NUnit.Framework;

/// <summary>
/// QTE 규칙 검증입니다. <see cref="QteSession"/>이 UnityEngine에 의존하지 않으므로
/// 프레임 없이 시간을 직접 넘겨 규칙을 그대로 확인할 수 있습니다.
///
/// 확인하는 규칙은 전부 확정 사항입니다 — 자물쇠 5초 / 도어락 3초 / 8키 중 10자 /
/// 실패 시 처음부터 / 탈옥 3회 연속.
/// </summary>
public sealed class QteSessionTests
{
    private static QteChallenge SingleStage(params eQteKey[] keys)
    {
        return new QteChallenge(
            attemptId: 1,
            purpose: eQtePurpose.Padlock,
            stageSeconds: SecurityRules.PadlockSeconds,
            stages: new[] { keys });
    }

    private static QteChallenge ThreeStages()
    {
        return new QteChallenge(
            attemptId: 2,
            purpose: eQtePurpose.Jailbreak,
            stageSeconds: SecurityRules.JailbreakSeconds,
            stages: new[]
            {
                new[] { eQteKey.Q, eQteKey.W },
                new[] { eQteKey.A, eQteKey.S },
                new[] { eQteKey.D, eQteKey.F },
            });
    }

    [Test]
    public void 확정_수치가_규칙표와_일치한다()
    {
        Assert.AreEqual(10, SecurityRules.SequenceLength, "시퀀스 길이는 10자입니다.");
        Assert.AreEqual(8, QteKeys.PoolSize, "키 풀은 q w e r a s d f 8개입니다.");
        Assert.AreEqual(5f, SecurityRules.SecondsFor(eQtePurpose.Padlock), "CHS-016 자물쇠 5초");
        Assert.AreEqual(3f, SecurityRules.SecondsFor(eQtePurpose.Doorlock), "CHS-017 도어락 3초");
        Assert.AreEqual(3f, SecurityRules.SecondsFor(eQtePurpose.Jailbreak), "PEN-007 탈옥 3초");
        Assert.AreEqual(1, SecurityRules.StageCountFor(eQtePurpose.Padlock));
        Assert.AreEqual(1, SecurityRules.StageCountFor(eQtePurpose.Doorlock));
        Assert.AreEqual(3, SecurityRules.StageCountFor(eQtePurpose.Jailbreak), "PEN-007 3회 연속");
    }

    [Test]
    public void 도어락이_자물쇠보다_어렵다()
    {
        // 난이도 서열은 "탈옥 > 도어락 > 자물쇠"이며, 길이가 같으므로 시간으로만 갈립니다.
        Assert.Less(
            SecurityRules.SecondsFor(eQtePurpose.Doorlock),
            SecurityRules.SecondsFor(eQtePurpose.Padlock));
    }

    [Test]
    public void 억지로_열기도_잠금_종류별로_시간이_다르다()
    {
        // CHS-018 확정 — 자물쇠 1초, 도어락 2초.
        Assert.AreEqual(1f, DoorLockKinds.ForceOpenSecondsFor(eDoorLockKind.Padlock));
        Assert.AreEqual(2f, DoorLockKinds.ForceOpenSecondsFor(eDoorLockKind.Doorlock));

        // 잠금장치가 없으면 기다릴 것이 없습니다.
        Assert.AreEqual(0f, DoorLockKinds.ForceOpenSecondsFor(eDoorLockKind.None));
    }

    [Test]
    public void 등급이_높은_잠금장치가_두_경로_모두에서_더_버틴다()
    {
        // 도어락은 QTE 제한 시간이 더 짧아(어렵고) 억지로 열기는 더 오래 걸립니다.
        // 한쪽만 강하면 "조용히 뚫기"와 "시끄럽게 뚫기" 중 한쪽이 항상 유리해집니다.
        Assert.Less(
            SecurityRules.SecondsFor(eQtePurpose.Doorlock),
            SecurityRules.SecondsFor(eQtePurpose.Padlock),
            "도어락 QTE가 더 어려워야 합니다.");

        Assert.Greater(
            DoorLockKinds.ForceOpenSecondsFor(eDoorLockKind.Doorlock),
            DoorLockKinds.ForceOpenSecondsFor(eDoorLockKind.Padlock),
            "도어락을 억지로 여는 데 더 오래 걸려야 합니다.");
    }

    [Test]
    public void 순서대로_모두_누르면_성공한다()
    {
        QteSession session = new QteSession();
        session.Begin(SingleStage(eQteKey.Q, eQteKey.W), 0f);

        Assert.AreEqual(eQtePressResult.Correct, session.Press(eQteKey.Q, 0.1f));
        Assert.AreEqual(eQtePressResult.Completed, session.Press(eQteKey.W, 0.2f));
        Assert.AreEqual(eQteSessionState.Succeeded, session.State);
    }

    [Test]
    public void 틀리면_처음부터_다시_시작한다()
    {
        QteSession session = new QteSession();
        session.Begin(SingleStage(eQteKey.Q, eQteKey.W, eQteKey.E), 0f);

        session.Press(eQteKey.Q, 0.1f);
        session.Press(eQteKey.W, 0.2f);
        Assert.AreEqual(2, session.InputIndex);

        Assert.AreEqual(eQtePressResult.Wrong, session.Press(eQteKey.F, 0.3f));

        Assert.AreEqual(0, session.InputIndex, "CHS-016: 실패하면 처음부터입니다.");
        Assert.AreEqual(1, session.RestartCount);
        Assert.AreEqual(eQteSessionState.Running, session.State, "실패해도 판이 끝나지는 않습니다.");
    }

    [Test]
    public void 실패하면_제한시간도_다시_채워진다()
    {
        QteSession session = new QteSession();
        session.Begin(SingleStage(eQteKey.Q, eQteKey.W), 0f);

        session.Press(eQteKey.F, 4.0f);

        // 처음부터 다시라면 남은 시간도 처음 값이어야 합니다. 그러지 않으면 한 번
        // 틀린 순간 사실상 재시도가 불가능해집니다.
        Assert.AreEqual(
            SecurityRules.PadlockSeconds,
            session.RemainingSeconds(4.0f),
            0.001f);
    }

    [Test]
    public void 제한시간을_넘기면_처음부터_다시_시작한다()
    {
        QteSession session = new QteSession();
        session.Begin(SingleStage(eQteKey.Q, eQteKey.W), 0f);
        session.Press(eQteKey.Q, 0.1f);

        Assert.IsTrue(session.Tick(SecurityRules.PadlockSeconds + 0.01f));
        Assert.AreEqual(0, session.InputIndex);
        Assert.AreEqual(1, session.RestartCount);
        Assert.AreEqual(eQteSessionState.Running, session.State);
    }

    [Test]
    public void 시간이_지난_뒤의_정답_입력은_인정하지_않는다()
    {
        QteSession session = new QteSession();
        session.Begin(SingleStage(eQteKey.Q), 0f);

        // Tick보다 Press가 먼저 호출돼도 결과가 같아야 합니다.
        eQtePressResult result = session.Press(eQteKey.Q, SecurityRules.PadlockSeconds + 0.5f);

        Assert.AreEqual(eQtePressResult.Wrong, result);
        Assert.AreEqual(eQteSessionState.Running, session.State);
        Assert.AreEqual(1, session.RestartCount);
    }

    [Test]
    public void 탈옥은_세_단계를_연속으로_통과해야_한다()
    {
        QteSession session = new QteSession();
        session.Begin(ThreeStages(), 0f);

        Assert.AreEqual(eQtePressResult.Correct, session.Press(eQteKey.Q, 0.1f));
        Assert.AreEqual(eQtePressResult.StageCleared, session.Press(eQteKey.W, 0.2f));
        Assert.AreEqual(1, session.StageIndex);

        Assert.AreEqual(eQtePressResult.Correct, session.Press(eQteKey.A, 0.3f));
        Assert.AreEqual(eQtePressResult.StageCleared, session.Press(eQteKey.S, 0.4f));
        Assert.AreEqual(2, session.StageIndex);

        Assert.AreEqual(eQtePressResult.Correct, session.Press(eQteKey.D, 0.5f));
        Assert.AreEqual(eQtePressResult.Completed, session.Press(eQteKey.F, 0.6f));
        Assert.AreEqual(eQteSessionState.Succeeded, session.State);
    }

    [Test]
    public void 탈옥은_마지막_단계에서_틀려도_첫_단계로_돌아간다()
    {
        QteSession session = new QteSession();
        session.Begin(ThreeStages(), 0f);

        session.Press(eQteKey.Q, 0.1f);
        session.Press(eQteKey.W, 0.2f);
        session.Press(eQteKey.A, 0.3f);
        session.Press(eQteKey.S, 0.4f);
        Assert.AreEqual(2, session.StageIndex);

        session.Press(eQteKey.Q, 0.5f);

        // PEN-007: "한 번이라도 실패하면 처음부터" — 단계가 아니라 챌린지 전체입니다.
        Assert.AreEqual(0, session.StageIndex);
        Assert.AreEqual(0, session.InputIndex);
    }

    [Test]
    public void 각_단계는_제한시간을_새로_받는다()
    {
        QteSession session = new QteSession();
        session.Begin(ThreeStages(), 0f);

        session.Press(eQteKey.Q, 1.0f);
        session.Press(eQteKey.W, 2.9f);

        // 2단계는 2.9초 시점에 시작했으므로 그 순간 남은 시간이 3초 전부여야 합니다.
        Assert.AreEqual(
            SecurityRules.JailbreakSeconds,
            session.RemainingSeconds(2.9f),
            0.001f);
    }

    [Test]
    public void 취소하면_입력을_더_받지_않는다()
    {
        QteSession session = new QteSession();
        session.Begin(SingleStage(eQteKey.Q), 0f);

        session.Cancel();

        Assert.AreEqual(eQteSessionState.Cancelled, session.State);
        Assert.AreEqual(eQtePressResult.Ignored, session.Press(eQteKey.Q, 0.1f));
    }

    [Test]
    public void 발급된_시퀀스는_확정_길이와_키_풀을_지킨다()
    {
        LocalQteChallengeSource source = new LocalQteChallengeSource(seed: 12345);

        QteChallenge padlock = source.Issue(eQtePurpose.Padlock);
        Assert.AreEqual(1, padlock.StageCount);
        Assert.AreEqual(SecurityRules.PadlockSeconds, padlock.StageSeconds);

        QteChallenge jailbreak = source.Issue(eQtePurpose.Jailbreak);
        Assert.AreEqual(SecurityRules.JailbreakStageCount, jailbreak.StageCount);

        for (int stage = 0; stage < jailbreak.StageCount; stage++)
        {
            IReadOnlyList<eQteKey> keys = jailbreak.KeysOf(stage);
            Assert.AreEqual(SecurityRules.SequenceLength, keys.Count);

            for (int i = 0; i < keys.Count; i++)
            {
                Assert.IsTrue(
                    QteKeys.IsDefined((byte)keys[i]),
                    "키 풀 밖의 값이 나왔습니다: " + keys[i]);
            }
        }
    }

    [Test]
    public void 서로_다른_시도는_다른_attemptId를_받는다()
    {
        LocalQteChallengeSource source = new LocalQteChallengeSource(seed: 7);

        QteChallenge first = source.Issue(eQtePurpose.Padlock);
        QteChallenge second = source.Issue(eQtePurpose.Padlock);

        Assert.AreNotEqual(first.AttemptId, second.AttemptId);
    }
}
