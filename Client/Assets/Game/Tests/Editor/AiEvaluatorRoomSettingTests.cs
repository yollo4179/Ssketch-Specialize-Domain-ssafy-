using NUnit.Framework;

/// <summary>
/// 방을 만들 때 고른 "인공지능 평가자"는 <b>그 방에서만</b> 켜집니다. 다른 사람의 방에
/// 들어가거나 방 ID 를 모르면 꺼진 것으로 봅니다(사람 평균만 씀).
/// </summary>
public sealed class AiEvaluatorRoomSettingTests
{
    [TearDown]
    public void TearDown() => AiEvaluatorRoomSetting.Clear();

    [Test]
    public void 켜고_만든_방에서만_켜진다()
    {
        AiEvaluatorRoomSetting.Remember(roomId: 10, enabled: true);

        Assert.IsTrue(AiEvaluatorRoomSetting.IsEnabledFor(10));
        Assert.IsFalse(AiEvaluatorRoomSetting.IsEnabledFor(11), "다른 방에서 켜졌다");
        Assert.IsFalse(AiEvaluatorRoomSetting.IsEnabledFor(0), "방 ID 를 모르는데 켜졌다");
    }

    [Test]
    public void 끄고_만들면_꺼진다()
    {
        AiEvaluatorRoomSetting.Remember(roomId: 10, enabled: false);

        Assert.IsFalse(AiEvaluatorRoomSetting.IsEnabledFor(10));
    }

    [Test]
    public void 새_방을_만들면_이전_방_설정은_잊는다()
    {
        AiEvaluatorRoomSetting.Remember(roomId: 10, enabled: true);
        AiEvaluatorRoomSetting.Remember(roomId: 20, enabled: false);

        Assert.IsFalse(AiEvaluatorRoomSetting.IsEnabledFor(10));
        Assert.IsFalse(AiEvaluatorRoomSetting.IsEnabledFor(20));
    }

    [Test]
    public void 아무것도_기억하지_않으면_꺼져_있다()
    {
        Assert.IsFalse(AiEvaluatorRoomSetting.IsEnabledFor(10));
    }
}
