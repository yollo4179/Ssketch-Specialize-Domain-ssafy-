using NUnit.Framework;
using UnityEngine;

public sealed class DuelCombatEscalationTests
{
    private DuelArenaConfig _config;

    [SetUp]
    public void SetUp()
    {
        _config = DuelArenaConfig.CreateDefault();
    }

    [TearDown]
    public void TearDown()
    {
        // 정적이라 끄지 않으면 다음 테스트로 새어 나갑니다. 실제 코드에서 밤 페이즈로
        // 새어 나가는 것과 같은 사고입니다.
        DuelCombatEscalation.Reset();
        Object.DestroyImmediate(_config);
    }

    /// <summary>결투 밖에서는 평소 수치 그대로여야 합니다.</summary>
    [Test]
    public void 결투가_아니면_배율이_1이고_띄우지_않는다()
    {
        Assert.That(DuelCombatEscalation.IsActive, Is.False);
        Assert.That(DuelCombatEscalation.PushScale, Is.EqualTo(1f).Within(.0001f));
        Assert.That(DuelCombatEscalation.LaunchSpeed, Is.Zero);
    }

    [Test]
    public void 결투를_시작하면_시작_수치부터_적용된다()
    {
        DuelCombatEscalation.Begin(_config);

        Assert.That(DuelCombatEscalation.IsActive, Is.True);
        Assert.That(PushSpeed(), Is.EqualTo(_config.PushSpeedStart).Within(.001f));
        Assert.That(
            DuelCombatEscalation.LaunchSpeed,
            Is.EqualTo(_config.LaunchSpeedStart).Within(.001f));
    }

    [Test]
    public void 절반_지나면_시작과_끝의_가운데다()
    {
        DuelCombatEscalation.Begin(_config);
        DuelCombatEscalation.Tick(_config.EscalationSeconds * .5f);

        Assert.That(
            PushSpeed(),
            Is.EqualTo((_config.PushSpeedStart + _config.PushSpeedEnd) * .5f).Within(.01f));
        Assert.That(
            DuelCombatEscalation.LaunchSpeed,
            Is.EqualTo((_config.LaunchSpeedStart + _config.LaunchSpeedEnd) * .5f).Within(.01f));
    }

    /// <summary>가열이 끝난 뒤에도 계속 세지면 한 방에 맵 밖으로 날아갑니다.</summary>
    [Test]
    public void 가열_시간이_지나면_끝_수치에서_멈춘다()
    {
        DuelCombatEscalation.Begin(_config);
        DuelCombatEscalation.Tick(_config.EscalationSeconds * 10f);

        Assert.That(PushSpeed(), Is.EqualTo(_config.PushSpeedEnd).Within(.001f));
        Assert.That(
            DuelCombatEscalation.LaunchSpeed,
            Is.EqualTo(_config.LaunchSpeedEnd).Within(.001f));
        Assert.That(DuelCombatEscalation.Progress, Is.EqualTo(1f).Within(.0001f));
    }

    /// <summary>
    /// 최종 밀침이 걷기(4m/s)의 두 배를 넘어야 맞은 쪽이 걸어 나오는 것을 이깁니다.
    /// 넉백은 피격자 입력 위에 더해지므로, 이 아래면 때려도 제자리입니다.
    /// </summary>
    [Test]
    public void 최종_밀침이_걷기_속도의_두_배를_넘는다()
    {
        DuelCombatEscalation.Begin(_config);
        DuelCombatEscalation.Tick(_config.EscalationSeconds);

        Assert.That(PushSpeed(), Is.GreaterThan(8f));
    }

    /// <summary>
    /// 결투가 끝나면 반드시 꺼져야 합니다. 맨손 타격은 밤 페이즈와 공용이라, 켜진 채
    /// 남으면 밤에 주먹이 점점 세집니다.
    /// </summary>
    [Test]
    public void 결투가_끝나면_평소_수치로_돌아온다()
    {
        DuelCombatEscalation.Begin(_config);
        DuelCombatEscalation.Tick(_config.EscalationSeconds);

        DuelCombatEscalation.Reset();

        Assert.That(DuelCombatEscalation.IsActive, Is.False);
        Assert.That(DuelCombatEscalation.PushScale, Is.EqualTo(1f).Within(.0001f));
        Assert.That(DuelCombatEscalation.LaunchSpeed, Is.Zero);
    }

    [Test]
    public void 설정이_없으면_켜지지_않는다()
    {
        DuelCombatEscalation.Begin(null);

        Assert.That(DuelCombatEscalation.IsActive, Is.False);
        Assert.That(DuelCombatEscalation.PushScale, Is.EqualTo(1f).Within(.0001f));
    }

    private static float PushSpeed() =>
        DuelCombatEscalation.PushScale * BareHandAttack.PushStrength;
}
