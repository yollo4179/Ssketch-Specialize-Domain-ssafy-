using System;
using NUnit.Framework;

/// <summary>
/// 서버 <c>EntityId</c> enum의 구간 정의를 클라이언트가 같은 뜻으로 읽는지 고정합니다.
/// </summary>
/// <remarks>
/// 서버 정의가 바뀌면 여기가 먼저 깨져야 합니다. 조용히 어긋나면 증상은
/// "가끔 남의 캐릭터가 안 보인다"로 나타나 원인을 찾기 어렵습니다.
/// <code>
/// enum class EntityId : uint16 { Invalid = 0, TestCharacter = 1, CharacterEnd = 999 };
/// </code>
/// </remarks>
public sealed class EntityIdRangeTests
{
    [Test]
    public void 서버_enum과_같은_경계값을_쓴다()
    {
        Assert.AreEqual(0, EntityIdRange.Invalid);
        Assert.AreEqual(1, EntityIdRange.CharacterBegin, "서버 TestCharacter = 1");
        Assert.AreEqual(999, EntityIdRange.CharacterEnd);
        Assert.AreEqual(999, EntityIdRange.CharacterCapacity);
    }

    [TestCase((ushort)0, EntityKind.Invalid)]
    [TestCase((ushort)1, EntityKind.Character)]
    [TestCase((ushort)500, EntityKind.Character)]
    [TestCase((ushort)999, EntityKind.Character)]
    [TestCase((ushort)1000, EntityKind.Unknown)]
    [TestCase(ushort.MaxValue, EntityKind.Unknown)]
    public void 구간으로_종류를_판정한다(ushort entityIdentifier, EntityKind expected)
    {
        Assert.AreEqual(expected, EntityIdRange.Classify(entityIdentifier));
    }

    /// <summary>
    /// 서버가 NPC 구간(1000~)을 먼저 추가해도 클라이언트는 죽지 않고 무시해야 합니다.
    /// </summary>
    [Test]
    public void 아직_정의되지_않은_구간은_Unknown이다()
    {
        Assert.AreEqual(EntityKind.Unknown, EntityIdRange.Classify(1000));
        Assert.IsFalse(EntityIdRange.IsCharacter(1000));
        Assert.IsTrue(EntityIdRange.IsValid(1000), "0이 아니면 유효한 값이긴 하다.");
    }

    // ------------------------------------------------------- 임시 규칙

    [Test]
    public void PlayerId_0으로는_EntityId를_만들_수_없다()
    {
        Assert.IsFalse(EntityIdRange.TryDeriveInterimCharacterId(0UL, out ushort id));
        Assert.AreEqual(EntityIdRange.Invalid, id);
    }

    [TestCase(1UL, 2UL, 3UL, 4UL)]
    [TestCase(998UL, 999UL, 1000UL, 65536UL)]
    public void 어떤_PlayerId도_캐릭터_구간_안에_들어간다(params ulong[] playerIdentifiers)
    {
        foreach (ulong playerIdentifier in playerIdentifiers)
        {
            Assert.IsTrue(
                EntityIdRange.TryDeriveInterimCharacterId(playerIdentifier, out ushort id),
                $"PlayerId {playerIdentifier}");
            Assert.IsTrue(EntityIdRange.IsCharacter(id),
                $"PlayerId {playerIdentifier} -> EntityId {id}는 구간 밖이다.");
        }
    }

    [Test]
    public void 작은_PlayerId는_그대로_매핑된다()
    {
        for (ulong playerIdentifier = 1; playerIdentifier <= 4; playerIdentifier++)
        {
            EntityIdRange.TryDeriveInterimCharacterId(playerIdentifier, out ushort id);
            Assert.AreEqual((ushort)playerIdentifier, id);
        }
    }

    /// <summary>
    /// 순수 함수라 모든 클라이언트가 같은 값을 얻습니다. 참가자 목록 index로 매기면
    /// 한 명이 나갈 때 뒷사람 번호가 밀려 원격 캐릭터끼리 정체가 뒤바뀝니다.
    /// </summary>
    [Test]
    public void 같은_PlayerId는_언제_물어도_같은_EntityId다()
    {
        EntityIdRange.TryDeriveInterimCharacterId(7UL, out ushort first);
        EntityIdRange.TryDeriveInterimCharacterId(7UL, out ushort second);

        Assert.AreEqual(first, second);
    }

    // --------------------------------------------------------- 프리팹 표

    [Test]
    public void 종류별_프리팹_표는_모르는_종류를_해석하지_않는다()
    {
        NetworkEntityPrefabCatalog catalog =
            NetworkEntityPrefabCatalog.ForCharacters(ePrefabId.LOCAL_PLAYER);

        Assert.IsTrue(catalog.TryResolve(EntityKind.Character, out ePrefabId resolved));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER, resolved);
        Assert.IsFalse(catalog.TryResolve(EntityKind.Unknown, out _));
        Assert.IsFalse(catalog.TryResolve(EntityKind.Invalid, out _));
    }

    [Test]
    public void Invalid나_Unknown_종류에는_프리팹을_붙일_수_없다()
    {
        NetworkEntityPrefabCatalog catalog = new();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => catalog.Register(EntityKind.Invalid, ePrefabId.LOCAL_PLAYER));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => catalog.Register(EntityKind.Unknown, ePrefabId.LOCAL_PLAYER));
    }
}
