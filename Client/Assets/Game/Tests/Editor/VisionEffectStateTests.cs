using NUnit.Framework;

/// <summary>
/// 시야 방해 회복 규칙 검증입니다 (ITM-014).
///
/// <see cref="VisionEffectState"/>가 UnityEngine에 의존하지 않아 시간을 직접 넘겨
/// 회복 곡선을 그대로 확인할 수 있습니다.
///
/// 핵심은 두 가지입니다 — <b>일정 시간 후 자동으로 회복되는가</b>, 그리고
/// <b>약한 효과가 강한 효과를 지우지 않는가</b>.
/// </summary>
public sealed class VisionEffectStateTests
{
    [Test]
    public void 걸리지_않은_상태에서는_아무_효과가_없다()
    {
        VisionEffectState state = new VisionEffectState();

        Assert.IsFalse(state.HasAnyEffect(0f));
        Assert.AreEqual(0f, state.BlindIntensity(0f));
        Assert.AreEqual(0f, state.SmokeIntensity(0f));
    }

    [Test]
    public void 섬광은_시간이_지나면_스스로_풀린다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplyBlind(2f, 0f);

        Assert.IsTrue(state.IsBlinded(1.9f));
        Assert.IsFalse(state.IsBlinded(2.01f), "일정 시간 후 자동 회복입니다.");
        Assert.AreEqual(0f, state.BlindIntensity(2.01f));
    }

    [Test]
    public void 끝나기_직전에는_서서히_옅어진다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplyBlind(2f, 0f);

        // fade 구간에 들어가기 전에는 최대 세기입니다.
        Assert.AreEqual(1f, state.BlindIntensity(1.0f));

        // 구간에 들어가면 남은 시간에 비례해 옅어집니다 — 갑자기 시야가 돌아오면
        // 맞은 사람이 무슨 일이 있었는지 모른 채 끝납니다.
        float half = state.BlindIntensity(2f - VisionEffectState.FadeOutSeconds * 0.5f);
        Assert.Less(half, 1f);
        Assert.Greater(half, 0f);
    }

    [Test]
    public void 더_긴_섬광은_남은_시간을_늘린다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplyBlind(1f, 0f);
        state.ApplyBlind(3f, 0f);

        Assert.IsTrue(state.IsBlinded(2.5f), "나중에 맞은 긴 효과가 반영되어야 합니다.");
    }

    [Test]
    public void 약한_섬광이_강한_섬광을_지우지_않는다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplyBlind(3f, 0f);
        state.ApplyBlind(0.5f, 0f);

        // 짧은 효과로 덮어쓰면 약한 섬광 한 발로 강한 섬광을 풀 수 있게 됩니다.
        Assert.IsTrue(state.IsBlinded(2.5f));
    }

    [Test]
    public void 연막과_섬광은_서로를_덮어쓰지_않는다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplySmoke(5f, 0f);
        state.ApplyBlind(1f, 0f);

        Assert.IsTrue(state.IsInSmoke(3f), "섬광이 연막 타이머를 건드리면 안 됩니다.");
        Assert.IsFalse(state.IsBlinded(3f), "섬광은 제 시간에 풀려야 합니다.");
    }

    [Test]
    public void 연막을_벗어나면_갱신이_끊겨_회복된다()
    {
        VisionEffectState state = new VisionEffectState();

        // 구름 안에 있는 동안 짧은 효과가 매 프레임 갱신됩니다.
        state.ApplySmoke(0.7f, 0f);
        state.ApplySmoke(0.7f, 0.1f);
        state.ApplySmoke(0.7f, 0.2f);
        Assert.IsTrue(state.IsInSmoke(0.5f));

        // 밖으로 나가 갱신이 끊기면 스스로 옅어집니다 — 벗어났는데 계속 안 보이면
        // 도망칠 방법이 없습니다.
        Assert.IsFalse(state.IsInSmoke(1.0f));
    }

    [Test]
    public void 지속시간이_페이드보다_짧으면_그_시간_전체에_걸쳐_옅어진다()
    {
        VisionEffectState state = new VisionEffectState();
        float shortSeconds = VisionEffectState.FadeOutSeconds * 0.5f;
        state.ApplyBlind(shortSeconds, 0f);

        // 짧은 효과가 시작하자마자 최대 세기에서 뚝 떨어지면 깜빡임처럼 보입니다.
        Assert.AreEqual(1f, state.BlindIntensity(0f), 0.001f);
        Assert.Less(state.BlindIntensity(shortSeconds * 0.5f), 1f);
    }

    [Test]
    public void 지속시간이_0_이하면_무시한다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplyBlind(0f, 0f);
        state.ApplySmoke(-1f, 0f);

        Assert.IsFalse(state.HasAnyEffect(0f));
    }

    [Test]
    public void Clear는_즉시_걷어낸다()
    {
        VisionEffectState state = new VisionEffectState();
        state.ApplyBlind(5f, 0f);
        state.ApplySmoke(5f, 0f);

        state.Clear();

        Assert.IsFalse(state.HasAnyEffect(0f));
    }
}
