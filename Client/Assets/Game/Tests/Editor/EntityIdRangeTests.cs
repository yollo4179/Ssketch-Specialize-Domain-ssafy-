using System;
using NUnit.Framework;

/// <summary>
/// 서버 <c>EntityId</c> enum의 구간 정의를 클라이언트가 같은 뜻으로 읽는지 고정합니다.
/// </summary>
/// <remarks>
/// 서버 정의가 바뀌면 여기가 먼저 깨져야 합니다. 조용히 어긋나면 증상은
/// "가끔 남의 캐릭터가 안 보인다"로 나타나 원인을 찾기 어렵습니다.
/// <code>
/// enum class EntityId : uint16 { Invalid = 0, TestCahracter = 1, CharacterEnd = 999 };
/// </code>
/// </remarks>
public sealed class EntityIdRangeTests
{
    [Test]
    public void 서버_enum과_같은_경계값을_쓴다()
    {
        Assert.AreEqual(0, EntityIdRange.Invalid);
        Assert.AreEqual(1, EntityIdRange.CharacterBegin, "서버 TestCahracter = 1");
        Assert.AreEqual(999, EntityIdRange.CharacterEnd);
        Assert.AreEqual(999, EntityIdRange.CharacterCapacity);
    }

    [TestCase((ushort)0, EntityKind.Invalid)]
    [TestCase((ushort)1, EntityKind.Character)]
    [TestCase((ushort)500, EntityKind.Character)]
    [TestCase((ushort)999, EntityKind.Character)]
    [TestCase((ushort)1000, EntityKind.WorldObject)]
    [TestCase((ushort)4999, EntityKind.WorldObject)]
    [TestCase((ushort)5000, EntityKind.Unknown)]
    [TestCase(ushort.MaxValue, EntityKind.Unknown)]
    public void 구간으로_종류를_판정한다(ushort entityIdentifier, EntityKind expected)
    {
        Assert.AreEqual(expected, EntityIdRange.Classify(entityIdentifier));
    }

    /// <summary>
    /// 서버가 새 구간을 먼저 추가해도 클라이언트는 죽지 않고 무시해야 합니다.
    /// </summary>
    /// <remarks>
    /// 예전엔 1000번대가 그 "아직 없는 구간"이었으나, 공용 오브젝트 작업에서
    /// 1000~4999를 실제로 사용하게 되었습니다. 그래서 이 테스트는 그다음 빈
    /// 구간인 5000번대로 옮겼습니다 — 검증하려는 성질은 그대로입니다.
    /// </remarks>
    [Test]
    public void 아직_정의되지_않은_구간은_Unknown이다()
    {
        Assert.AreEqual(EntityKind.Unknown, EntityIdRange.Classify(5000));
        Assert.IsFalse(EntityIdRange.IsCharacter(5000));
        Assert.IsFalse(EntityIdRange.IsWorldObject(5000));
        Assert.IsTrue(EntityIdRange.IsValid(5000), "0이 아니면 유효한 값이긴 하다.");
    }

    /// <summary>오브젝트 구간의 경계입니다. 캐릭터와 겹치면 서로를 삼킵니다.</summary>
    [Test]
    public void 오브젝트_구간은_캐릭터_바로_다음이다()
    {
        Assert.AreEqual(EntityIdRange.CharacterEnd + 1, EntityIdRange.WorldObjectBegin);
        Assert.AreEqual(4999, EntityIdRange.WorldObjectEnd);

        Assert.IsFalse(EntityIdRange.IsWorldObject(999), "캐릭터를 오브젝트로 본다.");
        Assert.IsTrue(EntityIdRange.IsWorldObject(1000));
        Assert.IsTrue(EntityIdRange.IsWorldObject(4999));
        Assert.IsFalse(EntityIdRange.IsWorldObject(5000));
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
