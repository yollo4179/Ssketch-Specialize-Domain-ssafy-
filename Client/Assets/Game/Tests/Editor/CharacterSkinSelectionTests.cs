using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 방 스킨 번호가 캐릭터를 고르는 규칙을 지킵니다.
/// </summary>
/// <remarks>
/// 여기서 지키는 것은 <b>같은 사람이 모든 화면에서 같은 모습</b>이라는 것입니다. 캐릭터를
/// 만드는 곳이 세 군데(로컬 · 호스트 권위 actor · 원격 표시용)라 해석이 갈리면 내 화면의
/// 고양이가 남의 화면에서는 돼지가 됩니다.
///
/// 서버는 <c>skinIdentifier</c> 를 검증하지 않고 그대로 중계하므로(<c>Player::ChangeSkin</c>),
/// 표 밖의 번호가 도착하는 경우까지 여기서 정해 둡니다.
/// </remarks>
public sealed class CharacterSkinSelectionTests
{
    private CharacterSkinCatalog _catalog;

    [SetUp]
    public void SetUp() => _catalog = CreateCatalog(
        ePrefabId.LOCAL_PLAYER_PIG,
        ePrefabId.LOCAL_PLAYER_DOG,
        ePrefabId.LOCAL_PLAYER_CAT);

    [TearDown]
    public void TearDown()
    {
        if (_catalog != null) UnityEngine.Object.DestroyImmediate(_catalog);
    }

    [Test]
    public void 스킨_번호는_표의_순서대로_캐릭터를_고른다()
    {
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_PIG, _catalog.Resolve(0u));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_DOG, _catalog.Resolve(1u));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_CAT, _catalog.Resolve(2u));
    }

    [Test]
    public void 표_밖의_번호는_0번으로_접힌다()
    {
        // 서버가 범위를 막지 않으므로 어떤 uint 든 도착할 수 있습니다. 못 만드는 프리팹을
        // 요구받아 아무도 안 보이는 것보다 기본 캐릭터로 세우는 편이 낫습니다.
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_PIG, _catalog.Resolve(3u));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_PIG, _catalog.Resolve(uint.MaxValue));
    }

    [Test]
    public void 스킨_넘기기는_양쪽_끝에서_돌아온다()
    {
        Assert.AreEqual(1u, _catalog.Step(0u, 1));
        Assert.AreEqual(0u, _catalog.Step(2u, 1), "마지막에서 넘기면 처음으로");
        Assert.AreEqual(2u, _catalog.Step(0u, -1), "처음에서 되돌리면 마지막으로");
    }

    [Test]
    public void 명단의_스킨으로_사람과_엔티티를_모두_찾는다()
    {
        var room = new StubRoomService(Room(
            (playerId: 10UL, entityId: (ushort)101, skinId: 2u),
            (playerId: 20UL, entityId: (ushort)102, skinId: 1u)));
        var resolver = new RoomCharacterResolver(room, _catalog, ePrefabId.LOCAL_PLAYER);

        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_CAT, resolver.ForPlayer(10UL));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_DOG, resolver.ForPlayer(20UL));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_CAT, resolver.ForEntity(101u));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_DOG, resolver.ForEntity(102u));
    }

    [Test]
    public void 명단에_없으면_씬이_들고_있던_캐릭터로_물러난다()
    {
        var resolver = new RoomCharacterResolver(
            new StubRoomService(Room((30UL, (ushort)103, 1u))),
            _catalog,
            ePrefabId.LOCAL_PLAYER);

        Assert.AreEqual(ePrefabId.LOCAL_PLAYER, resolver.ForPlayer(99UL), "모르는 사람");
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER, resolver.ForEntity(999u), "모르는 엔티티");
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER, resolver.ForEntity(0u), "엔티티 번호가 아직 없음");
    }

    [Test]
    public void 표나_명단이_없어도_캐릭터를_세운다()
    {
        // 표를 연결하지 않은 씬에서도 예전처럼 한 캐릭터로 서야 합니다.
        var withoutCatalog = new RoomCharacterResolver(
            new StubRoomService(Room((30UL, (ushort)103, 2u))), null, ePrefabId.LOCAL_PLAYER_PIG);
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_PIG, withoutCatalog.ForPlayer(30UL));

        var withoutRoom = new RoomCharacterResolver(null, _catalog, ePrefabId.LOCAL_PLAYER_PIG);
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_PIG, withoutRoom.ForEntity(103u));
    }

    [Test]
    public void 스킨을_바꾸면_서_있는_캐릭터와_달라진_것을_알아챈다()
    {
        var room = new StubRoomService(Room((30UL, (ushort)103, 0u)));
        var resolver = new RoomCharacterResolver(room, _catalog, ePrefabId.LOCAL_PLAYER);

        Assert.IsFalse(resolver.ShouldReplace(103u, ePrefabId.LOCAL_PLAYER_PIG), "아직 그대로");

        room.Current = Room((30UL, (ushort)103, 2u));
        Assert.IsTrue(resolver.ShouldReplace(103u, ePrefabId.LOCAL_PLAYER_PIG),
            "스킨이 바뀌었으면 서 있던 캐릭터를 갈아끼워야 한다");
    }

    [Test]
    public void 명단을_모를_때는_서_있는_캐릭터를_그대로_둔다()
    {
        // 이것이 핵심이다. "모른다"를 "기본 캐릭터다"로 돌려주면, 방 명단이 잠시
        // 비는 순간 고양이로 서 있던 사람을 기본 캐릭터로 지웠다 세우게 된다.
        var room = new StubRoomService(Room((30UL, (ushort)103, 2u)));
        var resolver = new RoomCharacterResolver(room, _catalog, ePrefabId.LOCAL_PLAYER_PIG);

        Assert.IsTrue(resolver.TryForEntity(103u, out ePrefabId known));
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_CAT, known);
        Assert.IsFalse(resolver.ShouldReplace(103u, ePrefabId.LOCAL_PLAYER_CAT), "같으면 그대로");

        // 명단이 통째로 없는 경우(씬 전환·퇴장)
        room.Current = null;
        Assert.IsFalse(resolver.TryForEntity(103u, out _), "모르는 것을 안다고 하면 안 된다");
        Assert.IsFalse(resolver.ShouldReplace(103u, ePrefabId.LOCAL_PLAYER_CAT),
            "명단을 모르는데 고양이를 기본 캐릭터로 갈아끼웠다");

        // 명단은 있는데 그 사람만 빠진 경우(퇴장 직후)
        room.Current = Room((40UL, (ushort)104, 1u));
        Assert.IsFalse(resolver.ShouldReplace(103u, ePrefabId.LOCAL_PLAYER_CAT),
            "명단에서 빠진 사람을 기본 캐릭터로 갈아끼웠다");
    }

    /// <summary>
    /// 거울은 캐릭터를 먼저 고르므로 <b>반대 방향</b>이 필요합니다 — 그 캐릭터가 몇 번
    /// 스킨인지 알아야 방에 알릴 수 있습니다.
    /// </summary>
    [Test]
    public void 캐릭터에서_스킨_번호를_되찾는다()
    {
        Assert.IsTrue(_catalog.TryResolveIdentifier(ePrefabId.LOCAL_PLAYER_DOG, out uint dog));
        Assert.AreEqual(1u, dog);

        Assert.IsTrue(_catalog.TryResolveIdentifier(ePrefabId.LOCAL_PLAYER_CAT, out uint cat));
        Assert.AreEqual(2u, cat);

        // 되찾은 번호로 다시 풀면 같은 캐릭터여야 왕복이 성립합니다.
        Assert.AreEqual(ePrefabId.LOCAL_PLAYER_DOG, _catalog.Resolve(dog));
    }

    /// <summary>
    /// 표에 없는 캐릭터를 0번으로 접으면 <b>엉뚱한 사람으로 바뀝니다</b>. 모르는 것은
    /// 모른다고 답해야 부르는 쪽이 방에 알리지 않고 넘어갑니다.
    /// </summary>
    [Test]
    public void 표에_없는_캐릭터는_번호를_주지_않는다()
    {
        Assert.IsFalse(_catalog.TryResolveIdentifier(ePrefabId.LOCAL_PLAYER, out uint identifier));
        Assert.AreEqual(0u, identifier);

        Assert.IsFalse(_catalog.TryResolveIdentifier(ePrefabId.NONE, out _));
    }

    /// <summary>같은 캐릭터가 두 번 들어 있으면 앞의 번호를 씁니다. 뒤엣것을 고르면
    /// 모습은 같은데 명단 이름만 다른 상태가 됩니다.</summary>
    [Test]
    public void 중복된_캐릭터는_앞의_번호를_쓴다()
    {
        CharacterSkinCatalog catalog = CreateCatalog(
            ePrefabId.LOCAL_PLAYER_PIG,
            ePrefabId.LOCAL_PLAYER_DOG,
            ePrefabId.LOCAL_PLAYER_PIG);

        try
        {
            Assert.IsTrue(catalog.TryResolveIdentifier(ePrefabId.LOCAL_PLAYER_PIG, out uint pig));
            Assert.AreEqual(0u, pig);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }
    }

    private static CharacterSkinCatalog CreateCatalog(params ePrefabId[] ids)
    {
        var catalog = ScriptableObject.CreateInstance<CharacterSkinCatalog>();
        var definitions = new CharacterSkinDefinition[ids.Length];
        for (int i = 0; i < ids.Length; i++)
        {
            var definition = new CharacterSkinDefinition();
            typeof(CharacterSkinDefinition)
                .GetField("_characterPrefab", System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance)
                .SetValue(definition, ids[i]);
            definitions[i] = definition;
        }
        typeof(CharacterSkinCatalog)
            .GetField("_skins", System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance)
            .SetValue(catalog, definitions);
        return catalog;
    }

    private static RoomSnapshot Room(params (ulong playerId, ushort entityId, uint skinId)[] rows)
    {
        var players = new List<RoomPlayer>();
        foreach ((ulong playerId, ushort entityId, uint skinId) in rows)
            players.Add(new RoomPlayer(playerId, entityId, $"P{playerId}", false, skinId));
        return new RoomSnapshot(1UL, rows[0].playerId, 4,
            RoomState.Waiting, 1, false, "테스트 방", players);
    }

    /// <summary>명단만 돌려주면 되는 자리라 나머지 명령은 쓰지 않습니다.</summary>
    private sealed class StubRoomService : IRoomService
    {
        public StubRoomService(RoomSnapshot current) => Current = current;

        public RoomSnapshot Current { get; set; }

        public event Action<RoomSnapshot, RoomChange> Changed;
        public event Action<GameStartInfo> GameStarted;
        public event Action<RoomExitedInfo> Exited;

        public void Dispose()
        {
            Changed = null;
            GameStarted = null;
            Exited = null;
        }

        public Task<RoomCommandResult> JoinAsync(ulong roomId, string password, TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RoomCommandResult> LeaveAsync(TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RoomCommandResult> SetReadyAsync(bool ready, TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RoomCommandResult> ChangeSkinAsync(uint skinId, TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RoomCommandResult> KickAsync(ulong playerId, TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RoomFindResult> FindRoomByCodeAsync(uint roomCode, TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<RoomCommandResult> StartAsync(TimeSpan timeout,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
