using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 기절 게이지 규칙 검증입니다 (기획서 §4.1 "일정 횟수 이상 공격에 성공할 경우").
///
/// 핵심은 세 가지입니다 — <b>몇 대에 기절하는가</b>,
/// <b>깨어난 뒤 절반에서 다시 시작하는가</b>, <b>시간이 지나면 줄어드는가</b>.
/// </summary>
public sealed class StunGaugeTests
{
    [Test]
    public void 권위_기절_동기화는_더_짧은_시간과_종료도_반영한다()
    {
        GameObject actor = new GameObject("AuthoritativeStunTestActor");
        try
        {
            actor.AddComponent<CapsuleCollider>();
            Rigidbody body = actor.AddComponent<Rigidbody>();
            body.isKinematic = true;
            StunnableActor stunnable = actor.AddComponent<StunnableActor>();

            stunnable.SynchronizeAuthoritativeStun(0.6f);
            Assert.IsTrue(stunnable.IsIncapacitated);
            Assert.AreEqual(0.6f, stunnable.StunRemaining, 0.001f);

            stunnable.SynchronizeAuthoritativeStun(0.2f);
            Assert.AreEqual(0.2f, stunnable.StunRemaining, 0.001f,
                "권위 스냅샷의 더 짧은 남은 시간을 거부했습니다.");

            stunnable.SynchronizeAuthoritativeStun(0f);
            Assert.IsFalse(stunnable.IsIncapacitated,
                "Host가 종료한 기절이 로컬 타이머에 남았습니다.");
        }
        finally
        {
            Object.DestroyImmediate(actor);
        }
    }

    [Test]
    public void 기절_종료는_플래그가_아니라_Host_tick으로_판정한다()
    {
        HostCharacterState state = new HostCharacterState(
            Vector3.zero, 0f, Vector3.zero, Vector3.zero,
            HostCharacterFlags.Stunned, HostMovementMode.Stunned, 1f,
            stunUntilTick: 105u,
            nextJumpTick: 0u,
            stateRevision: 1u,
            lastResolvedInputTick: 100u,
            lastEffectIdentifier: 0u,
            carriedPaintingEntityIdentifier: 0u);

        Assert.IsTrue(state.IsStunnedAt(104u));
        Assert.IsFalse(state.IsStunnedAt(105u));
        Assert.IsFalse(state.IsStunnedAt(106u),
            "만료 뒤에도 과거 Stunned 플래그 때문에 기절이 유지됩니다.");
    }

    [Test]
    public void 확정_수치가_설계와_일치한다()
    {
        Assert.AreEqual(100f, StunGauge.Max, "가득 = 100");
        Assert.AreEqual(50f, StunGauge.ResetAfterStun, "기절 해제 후 50에서 재시작");
        Assert.AreEqual(1f, StunGauge.DecayPerSecond, "초당 1씩 감소");
        Assert.AreEqual(10f, StunGauge.BareHandImpact, "맨손 10");
    }

    [Test]
    public void 처음에는_비어_있다()
    {
        StunGauge gauge = new StunGauge();

        Assert.AreEqual(0f, gauge.Value);
        Assert.IsFalse(gauge.IsFull);
    }

    [Test]
    public void 맨손은_열_대에_기절시킨다()
    {
        StunGauge gauge = new StunGauge();

        for (int i = 0; i < 9; i++)
        {
            Assert.IsFalse(
                gauge.AddImpact(StunGauge.BareHandImpact),
                $"{i + 1}대째에는 아직 기절하지 않아야 합니다.");
        }

        Assert.IsTrue(gauge.AddImpact(StunGauge.BareHandImpact), "10대째에 기절합니다.");
        Assert.IsTrue(gauge.IsFull);
    }

    [Test]
    public void 야구방망이와_권총은_일곱_대에_기절시킨다()
    {
        StunGauge gauge = new StunGauge();

        // 15 x 6 = 90 이므로 여섯 대로는 부족합니다.
        for (int i = 0; i < 6; i++)
        {
            Assert.IsFalse(gauge.AddImpact(15f));
        }

        Assert.IsTrue(gauge.AddImpact(15f), "일곱 대째에 기절합니다.");
    }

    [Test]
    public void 스턴건류는_한_방에_기절시킨다()
    {
        StunGauge gauge = new StunGauge();

        Assert.IsTrue(gauge.AddImpact(100f), "누적량 100이면 즉시 기절입니다.");
    }

    [Test]
    public void 가득_찬_뒤_또_맞아도_기절이_겹치지_않는다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(100f);

        // 기절 중에 계속 맞는다고 기절이 겹쳐 걸리면 최대 3초 규칙(§7.3)을 넘습니다.
        Assert.IsFalse(gauge.AddImpact(100f));
        Assert.AreEqual(StunGauge.Max, gauge.Value, "100을 넘지 않습니다.");
    }

    [Test]
    public void 기절이_풀리면_0이_아니라_절반에서_시작한다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(100f);

        gauge.OnStunEnded();

        // 0으로 돌리면 깨어난 사람을 다시 눕히는 데 처음과 같은 노력이 들어,
        // 한 번 도망치면 사실상 무적이 됩니다.
        Assert.AreEqual(StunGauge.ResetAfterStun, gauge.Value);
        Assert.IsFalse(gauge.IsFull);
    }

    [Test]
    public void 깨어난_직후에는_절반의_타격으로_다시_기절한다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(100f);
        gauge.OnStunEnded();

        // 50에서 시작하므로 맨손 다섯 대면 다시 눕습니다.
        for (int i = 0; i < 4; i++)
        {
            Assert.IsFalse(gauge.AddImpact(StunGauge.BareHandImpact));
        }

        Assert.IsTrue(gauge.AddImpact(StunGauge.BareHandImpact));
    }

    [Test]
    public void 시간이_지나면_줄어든다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(30f);

        gauge.Decay(10f);

        Assert.AreEqual(20f, gauge.Value, 0.001f, "초당 1씩 줄어듭니다.");
    }

    [Test]
    public void 줄어들어도_0_아래로_가지_않는다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(5f);

        gauge.Decay(100f);

        Assert.AreEqual(0f, gauge.Value);
    }

    [Test]
    public void 깨어난_뒤_50초가_지나면_완전히_비워진다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(100f);
        gauge.OnStunEnded();

        gauge.Decay(StunGauge.ResetAfterStun / StunGauge.DecayPerSecond);

        Assert.AreEqual(0f, gauge.Value, 0.001f);
    }

    [Test]
    public void 타격과_시간이_0_이하면_무시한다()
    {
        StunGauge gauge = new StunGauge();

        Assert.IsFalse(gauge.AddImpact(0f));
        Assert.IsFalse(gauge.AddImpact(-5f));
        gauge.AddImpact(10f);
        gauge.Decay(0f);
        gauge.Decay(-5f);

        Assert.AreEqual(10f, gauge.Value);
    }

    [Test]
    public void Clear는_완전히_비운다()
    {
        StunGauge gauge = new StunGauge();
        gauge.AddImpact(100f);

        gauge.Clear();

        Assert.AreEqual(0f, gauge.Value);
        Assert.IsFalse(gauge.IsFull);
    }

    [Test]
    public void Ratio는_0에서_1_사이다()
    {
        StunGauge gauge = new StunGauge();
        Assert.AreEqual(0f, gauge.Ratio);

        gauge.AddImpact(50f);
        Assert.AreEqual(0.5f, gauge.Ratio, 0.001f);

        gauge.AddImpact(50f);
        Assert.AreEqual(1f, gauge.Ratio, 0.001f);
    }
}
