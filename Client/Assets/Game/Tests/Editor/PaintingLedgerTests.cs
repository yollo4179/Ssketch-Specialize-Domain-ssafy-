using NUnit.Framework;

/// <summary>
/// 그림 원장 규칙 검증입니다 (CHS-028).
///
/// <see cref="PaintingLedger"/>가 UnityEngine에 의존하지 않아 프레임 없이 그대로
/// 돌릴 수 있습니다. 여기서 확인하는 것은 결국 두 가지입니다 —
/// <b>경쟁 요청이 한 명에게만 성공하는가</b>, 그리고
/// <b>점수 귀속이 현재 위치가 아니라 마지막 유효 집을 따르는가</b>.
/// </summary>
public sealed class PaintingLedgerTests
{
    private const uint Alice = 1;
    private const uint Bob = 2;
    private const uint AliceHouse = 1;

    /// <summary>집의 전시 슬롯 번호입니다. <c>House.DisplaySlotId</c>와 같은 값이지만
    /// 여기서는 리터럴을 씁니다 — 이 테스트가 UnityEngine 없이 돌아야 하기 때문입니다.</summary>
    private const uint DisplaySlot = 1;
    private const uint BobHouse = 2;

    private static PaintingLedger LedgerWithAlicePainting(out uint paintingId)
    {
        PaintingLedger ledger = new PaintingLedger();
        PaintingRecord record = ledger.Register(Alice);
        paintingId = record.PaintingId;

        // 처음에는 창작자 집에 걸려 있는 상태로 둡니다.
        ledger.Place(paintingId, 0, AliceHouse, DisplaySlot, Alice);
        return ledger;
    }

    [Test]
    public void 등록하면_ID와_초기상태를_받는다()
    {
        PaintingLedger ledger = new PaintingLedger();
        PaintingRecord record = ledger.Register(Alice);

        Assert.AreNotEqual(0u, record.PaintingId, "0은 '없음'이므로 발급되면 안 됩니다.");
        Assert.AreEqual(Alice, record.CreatorActorId);
        Assert.AreEqual(ePaintingState.InHome, record.State);
        Assert.AreEqual(0u, record.CarrierActorId);
    }

    [Test]
    public void 발급된_ID는_서로_다르다()
    {
        PaintingLedger ledger = new PaintingLedger();
        Assert.AreNotEqual(
            ledger.Register(Alice).PaintingId,
            ledger.Register(Bob).PaintingId);
    }

    [Test]
    public void 창작자는_자기_그림을_홀드_없이_바로_든다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.Carry(id, Alice));
        Assert.AreEqual(ePaintingState.Carried, ledger.Find(id).State);
        Assert.AreEqual(Alice, ledger.Find(id).CarrierActorId);
    }

    [Test]
    public void 남의_그림도_홀드_없이_바로_들_수_있다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.Carry(id, Bob));
        Assert.AreEqual(ePaintingState.Carried, ledger.Find(id).State);
        Assert.AreEqual(Bob, ledger.Find(id).CarrierActorId);
    }

    [TestCase(Alice)]
    [TestCase(Bob)]
    public void 그림을_들면_소유권과_무관하게_이동속도가_70퍼센트가_된다(uint carrier)
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.Carry(id, carrier));
        Assert.AreEqual(7000, ledger.Find(id).MoveSpeedRateBp);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.Drop(id, carrier));
        Assert.AreEqual(10000, ledger.Find(id).MoveSpeedRateBp);
    }

    [Test]
    public void 홀드를_마친_사람만_훔쳐_간다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.BeginTheft(id, Bob));
        Assert.AreEqual(ePaintingCommitResult.Success, ledger.Carry(id, Bob));
        Assert.AreEqual(Bob, ledger.Find(id).CarrierActorId);
    }

    [Test]
    public void 홀드는_한_명만_점유한다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.BeginTheft(id, Bob));

        // 늦게 온 쪽은 홀드를 시작조차 하지 못합니다 — 각자 타이머를 돌리다 먼저 채운
        // 쪽이 가져가면 화면에 보이는 진행률이 아무 의미가 없어집니다.
        Assert.AreEqual(ePaintingCommitResult.DeniedByState, ledger.BeginTheft(id, 3));
    }

    [Test]
    public void 이미_들려_있는_그림은_뺏을_수_없다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        ledger.Carry(id, Alice);

        Assert.AreEqual(ePaintingCommitResult.DeniedByState, ledger.Carry(id, Bob));
        Assert.AreEqual(ePaintingCommitResult.DeniedByState, ledger.BeginTheft(id, Bob));
        Assert.AreEqual(Alice, ledger.Find(id).CarrierActorId);
    }

    [Test]
    public void 운반자가_아니면_놓을_수_없다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        ledger.Carry(id, Alice);

        Assert.AreEqual(ePaintingCommitResult.NotOwner, ledger.Drop(id, Bob));
        Assert.AreEqual(ePaintingState.Carried, ledger.Find(id).State);
    }

    [Test]
    public void 홀드를_취소하면_원래_상태로_돌아간다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        ledger.BeginTheft(id, Bob);
        Assert.AreEqual(ePaintingCommitResult.Success, ledger.CancelTheft(id, Bob));

        Assert.AreEqual(ePaintingState.InHome, ledger.Find(id).State);
        Assert.AreEqual(0u, ledger.Find(id).CarrierActorId);

        // 취소했으면 다른 사람이 곧바로 시도할 수 있어야 합니다.
        Assert.AreEqual(ePaintingCommitResult.Success, ledger.BeginTheft(id, 3));
    }

    [Test]
    public void 떨어진_그림은_홀드_없이_제3자가_줍는다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        ledger.BeginTheft(id, Bob);
        ledger.Carry(id, Bob);
        ledger.Drop(id, Bob);

        // CHS-011: 떨어진 그림은 제3자가 주워 갈 수 있습니다.
        Assert.AreEqual(ePaintingState.Dropped, ledger.Find(id).State);
        Assert.AreEqual(ePaintingCommitResult.Success, ledger.Carry(id, 3));
    }

    [Test]
    public void 점수_귀속은_현재_위치가_아니라_마지막_유효_집이다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        ledger.BeginTheft(id, Bob);
        ledger.Carry(id, Bob);
        ledger.Drop(id, Bob);

        // CHS-007 · EXC-004: 들고 도망치다 떨어뜨려도 마지막으로 있던 집이 기준입니다.
        // "현재 carrier가 점수 소유자"로 단순화하면 안 되는 지점입니다.
        Assert.AreEqual(ePaintingState.Dropped, ledger.Find(id).State);
        Assert.AreEqual(AliceHouse, ledger.ResolveScoringHouseId(id));
    }

    [Test]
    public void 집에_배치해야_귀속이_바뀐다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        ledger.BeginTheft(id, Bob);
        ledger.Carry(id, Bob);
        ledger.Place(id, Bob, BobHouse, DisplaySlot, Bob);

        Assert.AreEqual(BobHouse, ledger.ResolveScoringHouseId(id));
        Assert.AreEqual(ePaintingState.InHome, ledger.Find(id).State);
    }

    [Test]
    public void 훔친_상태로_들고_있으면_누적_시간이_쌓인다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        ledger.BeginTheft(id, Bob);
        ledger.Carry(id, Bob);

        ledger.AccumulateStolenHold(id, 1.2f);
        ledger.AccumulateStolenHold(id, 1.0f);

        // CHS-021: 도둑 확정 기준은 누적 2초입니다.
        Assert.GreaterOrEqual(ledger.Find(id).StolenHoldSeconds, 2f);
    }

    [Test]
    public void 창작자가_들고_있으면_누적하지_않는다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        ledger.Carry(id, Alice);

        ledger.AccumulateStolenHold(id, 5f);

        Assert.AreEqual(0f, ledger.Find(id).StolenHoldSeconds);
    }

    [Test]
    public void 창작자_집에_돌아오면_누적이_지워진다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        ledger.BeginTheft(id, Bob);
        ledger.Carry(id, Bob);
        ledger.AccumulateStolenHold(id, 3f);

        // 되찾아 온 그림을 들고 있다가 검거되면 안 됩니다.
        ledger.Place(id, Bob, AliceHouse, DisplaySlot, Alice);

        Assert.AreEqual(0f, ledger.Find(id).StolenHoldSeconds);
    }

    [Test]
    public void 평가_동결_후에는_옮길_수_없다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.LockForEvaluation(id));
        Assert.AreEqual(ePaintingCommitResult.DeniedByState, ledger.Carry(id, Alice));
        Assert.AreEqual(ePaintingCommitResult.DeniedByState, ledger.BeginTheft(id, Bob));
    }

    [Test]
    public void 외력에_튕기면_떨어진_상태가_된다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        Assert.AreEqual(ePaintingCommitResult.Success, ledger.KnockLoose(id));
        Assert.AreEqual(ePaintingState.Dropped, ledger.Find(id).State);

        // 튕겨 나가도 귀속 근거는 남습니다.
        Assert.AreEqual(AliceHouse, ledger.ResolveScoringHouseId(id));
    }

    [Test]
    public void 변경마다_revision이_오른다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);
        uint before = ledger.Find(id).Revision;

        ledger.Carry(id, Alice);

        Assert.Greater(ledger.Find(id).Revision, before);
    }

    [Test]
    public void 없는_그림에_대한_명령은_거부된다()
    {
        PaintingLedger ledger = new PaintingLedger();

        Assert.AreEqual(ePaintingCommitResult.UnknownPainting, ledger.Carry(999, Alice));
        Assert.AreEqual(ePaintingCommitResult.UnknownPainting, ledger.Drop(999, Alice));
        Assert.AreEqual(ePaintingCommitResult.UnknownPainting, ledger.BeginTheft(999, Alice));
    }

    [Test]
    public void 늦게_확인된_창작자를_한_번만_채운다()
    {
        PaintingLedger ledger = new PaintingLedger();
        PaintingRecord record = ledger.Register(0);

        // 참가자 목록이 늦게 만들어지는 경우입니다. 0으로 두면 자기 그림이 남의 것으로
        // 판정되어 들 때마다 절도 홀드가 걸립니다.
        ledger.ResolveCreator(record.PaintingId, Alice);
        Assert.AreEqual(Alice, record.CreatorActorId);

        // 한 번 정해지면 바뀌지 않습니다 — 훔쳐 가도 창작자는 그대로입니다.
        ledger.ResolveCreator(record.PaintingId, Bob);
        Assert.AreEqual(Alice, record.CreatorActorId);
    }

    [Test]
    public void 확정될_때마다_변경_이벤트가_온다()
    {
        PaintingLedger ledger = LedgerWithAlicePainting(out uint id);

        int changes = 0;
        ledger.Changed += _ => changes++;

        ledger.Carry(id, Alice);
        ledger.Drop(id, Alice);

        Assert.AreEqual(2, changes, "표현 계층이 이 이벤트로 씬을 맞춥니다.");
    }
}
