using System;
using NUnit.Framework;

/// <summary>
/// 2304 / 2305 의 바이트 배치를 못박습니다.
///
/// 왕복 테스트만 있으면 <b>클라이언트가 혼자 틀린 규격으로 일관되게 동작해도 통과</b>하기
/// 때문에, C++ 서버와 맞출 값은 고정 바이트 배열로 적어 둡니다
/// (<c>PacketGoldenTests.cs</c>와 같은 이유).
///
/// 기대값의 근거는 저장소에 올리지 않는
/// <c>Client/Docs/Project/Dev/AiVerdictLocal/PACKET_DESIGN.md</c> §4 입니다.
/// <b>아직 팀 계약이 아닙니다</b> — C++ 쪽과 확정되면 그 표를 <c>PACKET_SPEC.md</c>로
/// 옮기고 이 파일의 주석도 그쪽을 가리켜야 합니다.
/// </summary>
public sealed class AiVerdictPacketTests
{
    private MessageRegistry _registry;
    private PacketEncoder _encoder;

    [SetUp]
    public void SetUp()
    {
        _registry = MessageRegistry.CreateDefault();
        _encoder = new PacketEncoder(NetworkLimits.Default);
    }

    /// <summary>판정 한 건. 문자열은 hex 를 읽을 수 있게 ASCII 로 둡니다.</summary>
    private static AiVerdictEntry Entry() =>
        new AiVerdictEntry(100UL, 8, matched: true, eAiJudgeSource.Gms, "ok", "cat");

    // ------------------------------------------------------------ 골든 벡터

    [Test]
    public void Golden_HostAiVerdictRequest()
    {
        // 헤더 4 (size 0x1F=31, id 2304=0x0900)
        //   고정부 6 : gameLoopId 1 · round 1 · count 1
        //   항목 16  : targetPlayerId 100 · score 8 · flags 01(matched)
        //              · source 01(gms) · reserved 00 · commentLen 2 · seenLen 3
        //   문자열   : "ok" "cat"
        AssertBytes(
            "1F 00 00 09  01 00 00 00  01 01  "
            + "64 00 00 00 00 00 00 00  08 01 01 00  02 00  03 00  6F 6B  63 61 74",
            new HostAiVerdictRequest(1u, 1, new[] { Entry() }), 1u);
    }

    [Test]
    public void Golden_AiVerdictNotification()
    {
        // 브로드캐스트라 sequence 는 0 이고, 고정부에 revision 4바이트가 더 붙습니다.
        AssertBytes(
            "23 00 01 09  01 00 00 00  01 01  07 00 00 00  "
            + "64 00 00 00 00 00 00 00  08 01 01 00  02 00  03 00  6F 6B  63 61 74",
            new AiVerdictNotification(1u, 1, 7u, new[] { Entry() }), 0u);
    }

    [Test]
    public void 항목_고정부는_16바이트다()
    {
        byte[] frame = Frame(new HostAiVerdictRequest(1u, 1,
            new[] { new AiVerdictEntry(100UL, 8, true, eAiJudgeSource.Gms) }), 1u);

        // 헤더 4 + 고정부 6 + 항목 고정부 16, 문자열은 비어 있음
        Assert.AreEqual(4 + 6 + 16, frame.Length);
    }

    // ------------------------------------------------------------ 왕복

    [Test]
    public void 한국어_판정이_왕복된다()
    {
        var sent = new AiVerdictNotification(42u, 3, 9u, new[]
        {
            new AiVerdictEntry(1001UL, 8, true, eAiJudgeSource.Gms,
                "고양이의 특징과 잠자는 모습이 잘 드러났어요.", "고양이 얼굴과 잠자는 기호"),
            new AiVerdictEntry(1002UL, 0, false, eAiJudgeSource.Coverage, string.Empty, string.Empty),
        });

        var codec = new AiVerdictNotificationCodec();
        AiVerdictNotification received = codec.Decode(codec.Encode(sent));

        Assert.AreEqual(42u, received.GameLoopId);
        Assert.AreEqual(3, received.CurrentRound);
        Assert.AreEqual(9u, received.Revision);
        Assert.AreEqual(2, received.Verdicts.Count);

        Assert.AreEqual(1001UL, received.Verdicts[0].TargetPlayerIdentifier);
        Assert.AreEqual(8, received.Verdicts[0].Score);
        Assert.IsTrue(received.Verdicts[0].Matched);
        Assert.AreEqual(eAiJudgeSource.Gms, received.Verdicts[0].Source);
        Assert.AreEqual("고양이 얼굴과 잠자는 기호", received.Verdicts[0].Seen);
        StringAssert.Contains("잠자는 모습", received.Verdicts[0].Comment);

        Assert.AreEqual(0, received.Verdicts[1].Score);
        Assert.IsFalse(received.Verdicts[1].Matched);
        Assert.AreEqual(eAiJudgeSource.Coverage, received.Verdicts[1].Source,
            "칠한 넓이로 낸 값인지 화면이 구분할 수 있어야 한다");
    }

    // ------------------------------------------------------------ 거부 규칙

    [Test]
    public void 점수_상한을_넘으면_거부한다()
    {
        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1,
                new[] { new AiVerdictEntry(100UL, 11, true, eAiJudgeSource.Gms) })));
    }

    [Test]
    public void 판정이_하나도_없으면_거부한다()
    {
        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1, Array.Empty<AiVerdictEntry>())));
    }

    [Test]
    public void 상한보다_많으면_거부한다()
    {
        var many = new AiVerdictEntry[AiVerdictProtocol.MaximumVerdictCount + 1];
        for (int i = 0; i < many.Length; i++)
            many[i] = new AiVerdictEntry((ulong)(i + 1), 5, true, eAiJudgeSource.Gms);

        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1, many)));
    }

    [Test]
    public void 같은_그림이_두_번_들어오면_거부한다()
    {
        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1, new[]
            {
                new AiVerdictEntry(100UL, 5, true, eAiJudgeSource.Gms),
                new AiVerdictEntry(100UL, 7, true, eAiJudgeSource.Gms),
            })));
    }

    [Test]
    public void 대상이_0이면_거부한다()
    {
        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1,
                new[] { new AiVerdictEntry(0UL, 5, true, eAiJudgeSource.Gms) })));
    }

    [Test]
    public void 라운드_0은_거부한다()
    {
        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 0, new[] { Entry() })));
    }

    [Test]
    public void 정의되지_않은_판정기_종류는_거부한다()
    {
        Assert.Throws<ProtocolViolationException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1,
                new[] { new AiVerdictEntry(100UL, 5, true, (eAiJudgeSource)99) })));
    }

    [Test]
    public void 모르는_flags_비트는_거부한다()
    {
        byte[] payload = new AiVerdictNotificationCodec()
            .Encode(new AiVerdictNotification(1u, 1, 1u, new[] { Entry() }));

        // 고정부 10 + 항목 offset 9 = flags 자리. 정의되지 않은 비트를 세운다.
        payload[10 + 9] = 0x80;

        Assert.Throws<ProtocolViolationException>(
            () => new AiVerdictNotificationCodec().Decode(payload));
    }

    [Test]
    public void reserved가_0이_아니면_거부한다()
    {
        byte[] payload = new AiVerdictNotificationCodec()
            .Encode(new AiVerdictNotification(1u, 1, 1u, new[] { Entry() }));

        payload[10 + 11] = 0x01;                                // 항목 offset 11 = reserved

        Assert.Throws<ProtocolViolationException>(
            () => new AiVerdictNotificationCodec().Decode(payload));
    }

    [Test]
    public void 한_줄_평이_와이어_한도를_넘으면_거부한다()
    {
        // 한글 41자 = 123바이트 > 120. 프록시가 이미 잘라 보내므로 여기 오면 버그다.
        string tooLong = new string('평', 41);

        Assert.Throws<ArgumentException>(() => new HostAiVerdictRequestCodec()
            .Encode(new HostAiVerdictRequest(1u, 1,
                new[] { new AiVerdictEntry(100UL, 5, true, eAiJudgeSource.Gms, tooLong) })));
    }

    // ------------------------------------------------------------ 도우미

    private byte[] Frame(INetworkMessage message, uint sequence)
    {
        PacketId id = _registry.GetId(message.GetType());
        return _encoder.Encode(new PacketEnvelope(id, _registry.Serialize(message), sequence));
    }

    private void AssertBytes(string expectedHex, INetworkMessage message, uint sequence)
    {
        Assert.AreEqual(ToHex(ParseHex(expectedHex)), ToHex(Frame(message, sequence)),
            message.GetType().Name + " 의 바이트가 PACKET_DESIGN.md §4와 다르다.");
    }

    private static byte[] ParseHex(string hex)
    {
        string[] tokens = hex.Split(new[] { ' ', '\n', '\r', '\t' },
            StringSplitOptions.RemoveEmptyEntries);
        byte[] bytes = new byte[tokens.Length];
        for (int i = 0; i < tokens.Length; i++)
            bytes[i] = Convert.ToByte(tokens[i], 16);
        return bytes;
    }

    private static string ToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace('-', ' ');
}
