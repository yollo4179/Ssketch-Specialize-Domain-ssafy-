using NUnit.Framework;

/// <summary>
/// 그림 소유권 판정 규칙 테스트입니다.
/// </summary>
/// <remarks>
/// 여기서 보는 것은 <b>클라이언트가 내리는 판단</b>뿐입니다 — 빛기둥을 켤지, 어느
/// 그림인지. "남의 집에 들어가면 그 집 주인 것이 된다"는 규칙 자체는 서버
/// (<c>DrawingState::EnterArtworkHouse</c>)에 있고 우리가 시험할 수 있는 것이 아닙니다.
/// </remarks>
public sealed class ArtworkOwnershipRuleTests
{
    private const ulong Me = 11UL;
    private const ulong Rival = 22UL;
    private const ulong Bystander = 33UL;

    private static ArtworkOwnershipRecord Artwork(
        ulong originalOwner, ulong currentOwner, ulong carrier = 0UL, ulong house = 0UL) =>
        new ArtworkOwnershipRecord(1000UL, originalOwner, currentOwner, carrier, house);

    // --------------------------------------------------- 그림 찾기(창작자 기준)

    [Test]
    public void 그림은_창작자로_찾는다()
    {
        ArtworkOwnershipSnapshot snapshot = new ArtworkOwnershipSnapshot(1u, 0, new[]
        {
            new ArtworkOwnershipRecord(500UL, Me, Rival, 0UL, 0UL),
            new ArtworkOwnershipRecord(501UL, Rival, Rival, 0UL, 0UL),
        });

        Assert.IsTrue(snapshot.TryFindByOriginalOwner(Me, out ArtworkOwnershipRecord mine));
        Assert.AreEqual(500UL, mine.ArtworkIdentifier);
    }

    /// <summary>
    /// 소유자로 찾으면 안 되는 이유를 못박아 둡니다.
    /// </summary>
    /// <remarks>
    /// 도난이 일어나면 소유자가 바뀌므로, 소유자를 열쇠로 쓰면 <b>정확히 도난당한
    /// 순간에 그림을 잃어버립니다</b> — 빛기둥이 켜져야 할 바로 그때입니다.
    /// </remarks>
    [Test]
    public void 창작자는_도난당해도_그대로다()
    {
        ArtworkOwnershipSnapshot stolen = new ArtworkOwnershipSnapshot(1u, 0, new[]
        {
            // 내가 그렸는데 지금은 라이벌 것이고 라이벌이 들고 있습니다.
            new ArtworkOwnershipRecord(500UL, Me, Rival, Rival, 0UL),
        });

        Assert.IsTrue(stolen.TryFindByOriginalOwner(Me, out ArtworkOwnershipRecord record));
        Assert.AreEqual(Rival, record.CurrentOwnerPlayerIdentifier);
    }

    [Test]
    public void 없는_창작자와_0은_못_찾는다()
    {
        ArtworkOwnershipSnapshot snapshot = new ArtworkOwnershipSnapshot(1u, 0, new[]
        {
            Artwork(Me, Me),
        });

        Assert.IsFalse(snapshot.TryFindByOriginalOwner(Bystander, out _));
        Assert.IsFalse(snapshot.TryFindByOriginalOwner(0UL, out _));
    }

    // ------------------------------------------------------------- 빛기둥 조건

    [Test]
    public void 밖에_떨어져_있으면_켠다()
    {
        Assert.IsTrue(ArtworkOwnershipSnapshot.IsLyingOutside(
            Artwork(Me, currentOwner: Me, carrier: 0UL, house: 0UL)));
    }

    /// <summary>
    /// 남의 그림이어도 똑같이 켭니다.
    /// </summary>
    /// <remarks>
    /// "밖에 떨어져 있다"는 그림 자체의 상태입니다. 주인에게만 보이면 남이 흘린 그림을
    /// 주우러 갈 단서가 사라지고, 같은 상태의 그림이 사람마다 다르게 보입니다.
    /// </remarks>
    [Test]
    public void 남의_그림이라도_밖에_떨어져_있으면_켠다()
    {
        Assert.IsTrue(ArtworkOwnershipSnapshot.IsLyingOutside(
            Artwork(Rival, currentOwner: Rival, carrier: 0UL, house: 0UL)));
    }

    [Test]
    public void 남이_들고_있으면_켜지_않는다()
    {
        Assert.IsFalse(ArtworkOwnershipSnapshot.IsLyingOutside(
            Artwork(Me, currentOwner: Me, carrier: Rival)));
    }

    [Test]
    public void 주인이_들고_있어도_켜지_않는다()
    {
        Assert.IsFalse(ArtworkOwnershipSnapshot.IsLyingOutside(
            Artwork(Me, currentOwner: Me, carrier: Me)));
    }

    /// <summary>
    /// 집 안에 놓인 그림은 떨어져 있는 것이 아닙니다.
    /// </summary>
    /// <remarks>
    /// 배달이 끝난 그림까지 기둥을 세우면 매 라운드 집집마다 기둥이 서서, "주우러 가라"는
    /// 신호가 아니라 그냥 배경이 됩니다.
    /// </remarks>
    [Test]
    public void 집_안에_있으면_켜지_않는다()
    {
        Assert.IsFalse(ArtworkOwnershipSnapshot.IsLyingOutside(
            Artwork(Me, currentOwner: Me, carrier: 0UL, house: Me)));
    }

    [Test]
    public void 남의_집에_들어가_소유권이_넘어가도_켜지_않는다()
    {
        Assert.IsFalse(ArtworkOwnershipSnapshot.IsLyingOutside(
            Artwork(Me, currentOwner: Rival, carrier: 0UL, house: Rival)));
    }

    // ------------------------------------------------------------------ 기타

    [Test]
    public void 빈_소유권은_아무것도_못_찾는다()
    {
        Assert.AreEqual(0, ArtworkOwnershipSnapshot.Empty.Artworks.Count);
        Assert.IsFalse(ArtworkOwnershipSnapshot.Empty.TryFindByOriginalOwner(Me, out _));
    }
}
