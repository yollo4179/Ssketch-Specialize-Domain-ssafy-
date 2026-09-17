using NUnit.Framework;

/// <summary>
/// 페이즈가 맡는 시간대와, 그 사이를 컷신이 지나가는 구간을 고정합니다.
/// </summary>
/// <remarks>
/// 하늘은 <b>틀려도 조용합니다</b> — 예외도 로그도 없고, 밤이 조금 밝을 뿐입니다.
/// 실제로 그 상태로 한동안 굴러갔고(밤 페이즈의 앞 30초가 노을이었습니다), 화면을 직접
/// 보기 전에는 아무도 몰랐습니다. 그래서 눈으로 봐야 아는 것 대신 <b>수치로 말할 수 있는
/// 것</b>만이라도 여기서 못박습니다.
/// </remarks>
public sealed class SkyClockTests
{
    /// <summary>
    /// 낮은 해가 높은 동안만 맡습니다. 황금빛(17.8시)·일몰(19.2시)이 낮 구간 안에 들어오면
    /// 그림 그리는 내내 노을이 집니다.
    /// </summary>
    [Test]
    public void 낮은_노을_전에_끝난다()
    {
        SkyClock.SpanFor(GamePhase.Day, out float start, out float end);

        Assert.Less(end, 17.8f, "낮이 황금빛 시간대까지 물고 있습니다.");
        Assert.AreEqual(SkyClock.eSkyPhase.Day, SkyClock.SkyPhaseOf(start));
        Assert.AreEqual(SkyClock.eSkyPhase.Day, SkyClock.SkyPhaseOf(end),
            "낮이 끝나는 순간에도 하늘 사진은 낮이어야 합니다.");
    }

    /// <summary>
    /// 밤은 첫 프레임부터 밤이어야 합니다. 예전에는 밤 페이즈가 17시에 시작해,
    /// 규칙상 밤인데 화면은 30초쯤 저녁이었습니다.
    /// </summary>
    [Test]
    public void 밤은_시작부터_한밤중이다()
    {
        SkyClock.SpanFor(GamePhase.Night, out float start, out float end);

        Assert.GreaterOrEqual(start, SkyClock.NightSkyStartHour,
            "밤이 밤하늘 사진보다 먼저 시작합니다 — 그러면 초저녁부터 밤입니다.");
        Assert.AreEqual(SkyClock.eSkyPhase.Night, SkyClock.SkyPhaseOf(start));
        Assert.AreEqual(SkyClock.eSkyPhase.Night, SkyClock.SkyPhaseOf(end),
            "밤이 끝나는 순간에 이미 하늘이 밝아 있으면 컷신이 보여 줄 것이 없습니다.");
        Assert.Greater(end, start, "밤 구간이 거꾸로면 보간이 하루를 되감습니다.");
    }

    /// <summary>
    /// 평가는 그림을 보는 페이즈라 빛이 필요합니다. 해뜨기(6.6시) 언저리에서 시작해
    /// 아침으로 들어가야 합니다.
    /// </summary>
    [Test]
    public void 아침_평가는_해가_뜨는_동안_진행된다()
    {
        SkyClock.SpanFor(GamePhase.Morning, out float start, out float end);

        Assert.LessOrEqual(start, 6.6f, "평가가 일출 뒤에 시작하면 새벽을 못 봅니다.");
        Assert.Greater(end, 6.6f, "평가가 일출 전에 끝나면 내내 어둡습니다.");
    }

    /// <summary>
    /// 컷신이 지나가는 구간입니다. <b>앞으로만</b> 가야 합니다 — 밤이 끝나는 26시(새벽 2시)
    /// 에서 아침 6시로 갈 때 20시간을 되감으면 해가 거꾸로 뜹니다.
    /// </summary>
    [Test]
    public void 전환_구간은_앞으로만_간다()
    {
        SkyClock.TransitionSpan(GamePhase.Day, GamePhase.Night, out float dayStart, out float dayEnd);
        Assert.Greater(dayEnd, dayStart);

        SkyClock.TransitionSpan(GamePhase.Night, GamePhase.Morning, out float nightStart, out float nightEnd);
        Assert.Greater(nightEnd, nightStart, "밤→아침이 거꾸로 갑니다.");

        SkyClock.TransitionSpan(GamePhase.Morning, GamePhase.Day, out float morningStart, out float morningEnd);
        Assert.Greater(morningEnd, morningStart);
    }

    /// <summary>
    /// 낮→밤 컷신은 <b>세 하늘을 모두</b> 지나야 합니다. 이게 "낮 → 노을 → 밤"의 실체이고,
    /// 하나라도 빠지면 컷신이 그냥 어두워지는 화면이 됩니다.
    /// </summary>
    [Test]
    public void 낮에서_밤_컷신은_낮과_노을과_밤을_지난다()
    {
        SkyClock.TransitionSpan(GamePhase.Day, GamePhase.Night, out float start, out float end);

        bool sawDay = false;
        bool sawDusk = false;
        bool sawNight = false;

        // 컷신이 실제로 걷는 길을 그대로 따라갑니다.
        for (float hour = start; hour <= end; hour += 0.05f)
        {
            switch (SkyClock.SkyPhaseOf(hour))
            {
                case SkyClock.eSkyPhase.Day: sawDay = true; break;
                case SkyClock.eSkyPhase.Dusk: sawDusk = true; break;
                case SkyClock.eSkyPhase.Night: sawNight = true; break;
            }
        }

        Assert.IsTrue(sawDay, "컷신이 낮에서 시작하지 않습니다.");
        Assert.IsTrue(sawDusk, "컷신에 노을이 없습니다 — 이 구간을 위해 만든 컷신입니다.");
        Assert.IsTrue(sawNight, "컷신이 밤에 닿지 못하고 끝납니다.");
    }

    /// <summary>
    /// 밤→아침 컷신은 어둠에서 시작해 여명에 닿습니다. 아침 페이즈가 그 빛에서
    /// 이어받습니다.
    /// </summary>
    [Test]
    public void 밤에서_아침_컷신은_여명에_닿는다()
    {
        SkyClock.TransitionSpan(GamePhase.Night, GamePhase.Morning, out float start, out float end);

        Assert.AreEqual(SkyClock.eSkyPhase.Night, SkyClock.SkyPhaseOf(start),
            "밤→아침 컷신이 밤에서 시작하지 않습니다.");
        Assert.AreEqual(SkyClock.eSkyPhase.Dusk, SkyClock.SkyPhaseOf(end),
            "컷신 끝이 새벽 하늘이 아닙니다.");
    }

    /// <summary>
    /// 같은 시각으로의 전환은 0시간이 아니라 하루입니다. 0으로 두면 컷신이 제자리에서
    /// 아무것도 안 하고 끝납니다.
    /// </summary>
    [Test]
    public void 앞으로만_가는_시간차는_제자리를_하루로_본다()
    {
        Assert.AreEqual(24f, SkyClock.ForwardHours(9f, 9f), 0.001f);
        Assert.AreEqual(4f, SkyClock.ForwardHours(26f, 6f), 0.001f, "26시(=새벽 2시)에서 6시는 4시간입니다.");
        Assert.AreEqual(5f, SkyClock.ForwardHours(16f, 21f), 0.001f);
    }
}
