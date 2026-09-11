using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// S15P21D204-416 계약 테스트입니다. <b>실제 Play 검증이 아닙니다</b> — 배치 규칙이
/// 계약대로 동작하는지만 봅니다.
///
/// 핵심 계약 두 가지:
/// 1. 자리는 <b>Anchor 수만큼</b> 만든다. 참가자가 적어도 마을은 그대로 서고 남는 집은
///    주인이 없다.
/// 2. 참가자가 자리보다 많으면 <b>잘라서 일부만 배치하지 않고 실패</b>한다.
/// </summary>
public sealed class WorldLayoutBuilderTests
{
    private MapLayoutConfig _config;

    [SetUp]
    public void SetUp()
    {
        // 기본값이 곧 실제 맵 설정입니다(집 4채, 링 48m). 에셋을 로드하지 않고
        // 인스턴스를 만들어 기본값 그대로 씁니다.
        _config = ScriptableObject.CreateInstance<MapLayoutConfig>();
    }

    [TearDown]
    public void TearDown()
    {
        if (_config != null) Object.DestroyImmediate(_config);
    }

    private int Capacity => _config.HouseAnglesDeg.Length;

    private static List<string> Labels(int count)
    {
        List<string> labels = new List<string>(count);
        for (int i = 0; i < count; i++) labels.Add("P" + (i + 1));
        return labels;
    }

    [Test]
    public void 참가자가_적어도_자리는_Anchor_수만큼_만든다()
    {
        bool built = WorldLayoutBuilder.TryBuild(
            _config, Labels(2), 1u, out WorldLayout layout, out string error);

        Assert.IsTrue(built, error);
        Assert.AreEqual(Capacity, layout.Count, "마을은 인원과 무관하게 그대로 선다");
        Assert.AreEqual(2, layout.OwnedCount, "주인이 있는 자리는 참가자 수만큼");
        Assert.AreEqual("P1", layout.Bindings[0].OwnerLabel);
        Assert.AreEqual("P2", layout.Bindings[1].OwnerLabel);
        Assert.IsFalse(layout.Bindings[2].HasOwner);
        Assert.AreEqual(1u, layout.Revision);
    }

    [Test]
    public void 정원이_다_차면_모든_자리에_주인이_있다()
    {
        bool built = WorldLayoutBuilder.TryBuild(
            _config, Labels(Capacity), 1u, out WorldLayout layout, out string error);

        Assert.IsTrue(built, error);
        Assert.AreEqual(Capacity, layout.Count);
        Assert.AreEqual(Capacity, layout.OwnedCount);
    }

    /// <summary>
    /// 자리보다 사람이 많으면 <b>잘라서 일부만 배치하지 않고</b> 실패해야 합니다.
    /// 조용히 넘어가면 뒷사람이 집 없이 게임을 시작합니다.
    /// </summary>
    [Test]
    public void 자리보다_사람이_많으면_배치하지_않고_실패한다()
    {
        bool built = WorldLayoutBuilder.TryBuild(
            _config, Labels(Capacity + 1), 1u, out WorldLayout layout, out string error);

        Assert.IsFalse(built);
        Assert.IsNull(layout);
        Assert.IsNotNull(error);
        StringAssert.Contains((Capacity + 1).ToString(), error);
    }

    [Test]
    public void 명단이_비면_실패한다()
    {
        Assert.IsFalse(WorldLayoutBuilder.TryBuild(
            _config, new List<string>(), 1u, out _, out string error));
        Assert.IsNotNull(error);
    }

    [Test]
    public void 설정이_없으면_실패한다()
    {
        Assert.IsFalse(WorldLayoutBuilder.TryBuild(
            null, Labels(2), 1u, out _, out string error));
        Assert.IsNotNull(error);
    }

    [Test]
    public void 집끼리_겹치지_않는다()
    {
        WorldLayoutBuilder.TryBuild(_config, Labels(Capacity), 1u, out WorldLayout layout, out _);

        float required = MapLayoutConfig.HouseFootprintRadius * 2f;
        for (int i = 0; i < layout.Count; i++)
        {
            for (int j = i + 1; j < layout.Count; j++)
            {
                float distance = Vector3.Distance(
                    layout.Bindings[i].HousePosition, layout.Bindings[j].HousePosition);
                Assert.GreaterOrEqual(distance, required, $"집 {i}번과 {j}번이 겹칩니다.");
            }
        }
    }

    /// <summary>집과 이젤은 같은 방향에 서야 합니다 — "내 이젤과 같은 방향의 집이 내 집"
    /// 규칙이 기존 배치의 전제입니다.</summary>
    [Test]
    public void 집과_이젤이_같은_방향에_선다()
    {
        WorldLayoutBuilder.TryBuild(_config, Labels(Capacity), 1u, out WorldLayout layout, out _);

        foreach (HomeBinding binding in layout.Bindings)
        {
            Vector2 house = new Vector2(binding.HousePosition.x, binding.HousePosition.z);
            Vector2 easel = new Vector2(binding.EaselPosition.x, binding.EaselPosition.z);
            Assert.Less(Vector2.Angle(house.normalized, easel.normalized), 0.5f,
                "집과 이젤의 방위각이 다릅니다.");
        }
    }

    [Test]
    public void 같은_설정이면_맵_해시가_같다()
    {
        MapLayoutConfig other = ScriptableObject.CreateInstance<MapLayoutConfig>();
        try
        {
            Assert.AreEqual(
                WorldLayoutBuilder.ComputeMapHash(_config),
                WorldLayoutBuilder.ComputeMapHash(other));
        }
        finally
        {
            Object.DestroyImmediate(other);
        }
    }

    [Test]
    public void 자리_번호로_배정을_찾는다()
    {
        WorldLayoutBuilder.TryBuild(_config, Labels(3), 7u, out WorldLayout layout, out _);

        Assert.IsTrue(layout.TryGetBySlot(2, out HomeBinding binding));
        Assert.AreEqual("P3", binding.OwnerLabel);
        Assert.IsFalse(layout.TryGetBySlot(99, out _));
    }

    [Test]
    public void 소유자_라벨로_내_집을_찾는다()
    {
        WorldLayoutBuilder.TryBuild(_config, Labels(3), 1u, out WorldLayout layout, out _);

        Assert.IsTrue(layout.TryGetByOwner("P2", out HomeBinding binding));
        Assert.AreEqual(1, binding.SlotIndex);

        Assert.IsFalse(layout.TryGetByOwner("없는사람", out _));
        Assert.IsFalse(layout.TryGetByOwner(string.Empty, out _),
            "빈 라벨은 주인 없는 자리와 매칭되면 안 된다");
    }

    /// <summary>밖에서 배열을 고쳐도 적용 중인 Layout이 바뀌면 안 됩니다.</summary>
    [Test]
    public void 생성_뒤_원본_배열을_고쳐도_영향이_없다()
    {
        HomeBinding[] source =
        {
            new HomeBinding(0, "P1", Vector3.zero, Quaternion.identity,
                Vector3.zero, Quaternion.identity),
        };
        WorldLayout layout = new WorldLayout(1u, 0UL, source);

        source[0] = new HomeBinding(0, "바뀜", Vector3.one, Quaternion.identity,
            Vector3.one, Quaternion.identity);

        Assert.AreEqual("P1", layout.Bindings[0].OwnerLabel);
    }
}
