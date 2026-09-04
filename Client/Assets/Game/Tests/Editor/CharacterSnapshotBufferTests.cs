using NUnit.Framework;
using UnityEngine;

/// <summary>
/// snapshot 버퍼와 wrap-around 비교 테스트입니다.
///
/// 이 둘은 원격 캐릭터가 부드럽게 움직이는지를 좌우하면서도 Unity 객체가 전혀 필요 없는
/// 순수 로직이라, 씬 없이 여기서 고정합니다.
/// </summary>
public sealed class CharacterSnapshotBufferTests
{
    private static CharacterSnapshot Snapshot(uint serverTick, float receivedAt, float x) =>
        new CharacterSnapshot(serverTick, receivedAt,
            new CharacterState(new Vector3(x, 0f, 0f), 0f, Vector3.zero,
                CharacterStateFlags.Grounded, CharacterActionState.None, 0, 0u));

    private static CharacterSnapshotBuffer Filled()
    {
        CharacterSnapshotBuffer buffer = new CharacterSnapshotBuffer(7, 700UL);
        for (int i = 1; i <= 4; i++) buffer.Push(Snapshot((uint)i, i * 0.1f, i));
        return buffer;
    }

    [Test]
    public void 처음에는_비어_있다()
    {
        CharacterSnapshotBuffer buffer = new CharacterSnapshotBuffer(1, 1UL);

        Assert.IsFalse(buffer.HasAny);
        Assert.AreEqual(0, buffer.Count);
        Assert.IsFalse(buffer.TrySample(0f, out _, out _, out _));
    }

    [Test]
    public void 용량을_넘으면_가장_오래된_것이_밀려난다()
    {
        CharacterSnapshotBuffer buffer = Filled();

        Assert.AreEqual(CharacterSnapshotBuffer.Capacity, buffer.Count);
        Assert.AreEqual(4u, buffer.Latest.ServerTick);
        Assert.IsTrue(buffer.TryGetFromNewest(2, out CharacterSnapshot oldest));
        Assert.AreEqual(2u, oldest.ServerTick, "1번이 아직 남아 있다.");
        Assert.IsFalse(buffer.TryGetFromNewest(3, out _));
    }

    [Test]
    public void 두_snapshot_사이를_보간_계수로_돌려준다()
    {
        CharacterSnapshotBuffer buffer = Filled();

        Assert.IsTrue(buffer.TrySample(0.25f,
            out CharacterSnapshot from, out CharacterSnapshot to, out float t));

        Assert.AreEqual(2u, from.ServerTick);
        Assert.AreEqual(3u, to.ServerTick);
        Assert.AreEqual(0.5f, t, 0.001f);
    }

    /// <summary>
    /// 보간 지연이 버퍼가 담은 시간보다 길면 그릴 근거가 없습니다. 이때 순간이동시키지
    /// 않고 가장 오래된 값에 붙여 둡니다.
    /// </summary>
    [Test]
    public void 버퍼보다_과거를_요청하면_가장_오래된_값에_고정한다()
    {
        CharacterSnapshotBuffer buffer = Filled();

        buffer.TrySample(0.05f, out CharacterSnapshot from, out CharacterSnapshot to, out _);

        Assert.AreEqual(2u, from.ServerTick);
        Assert.AreEqual(2u, to.ServerTick);
    }

    /// <summary>
    /// 다음 snapshot이 늦으면 renderTime이 최신값을 지나갑니다. 버퍼는 t &gt; 1로 그 사실만
    /// 알리고, 외삽할지 멈출지는 호출자가 정합니다.
    /// </summary>
    [Test]
    public void 버퍼보다_미래를_요청하면_외삽_신호를_준다()
    {
        CharacterSnapshotBuffer buffer = Filled();

        buffer.TrySample(0.5f, out _, out CharacterSnapshot to, out float t);

        Assert.AreEqual(4u, to.ServerTick);
        Assert.Greater(t, 1f);
    }

    [Test]
    public void snapshot이_하나뿐이면_그_값을_돌려준다()
    {
        CharacterSnapshotBuffer buffer = new CharacterSnapshotBuffer(1, 1UL);
        buffer.Push(Snapshot(1u, 1f, 5f));

        Assert.IsTrue(buffer.TrySample(99f,
            out CharacterSnapshot from, out CharacterSnapshot to, out _));
        Assert.AreEqual(5f, from.State.Position.x, 0.001f);
        Assert.AreEqual(5f, to.State.Position.x, 0.001f);
    }

    /// <summary>
    /// 한 프레임에 두 snapshot이 들어오면 두 시각이 같아집니다. 나누면 무한대가 나오고
    /// 그 값이 Lerp를 거쳐 Transform까지 흘러갑니다.
    /// </summary>
    [Test]
    public void 같은_시각의_snapshot_두_개에도_보간_계수가_유한하다()
    {
        CharacterSnapshotBuffer buffer = new CharacterSnapshotBuffer(1, 1UL);
        buffer.Push(Snapshot(1u, 1f, 1f));
        buffer.Push(Snapshot(2u, 1f, 2f));

        buffer.TrySample(1f, out _, out _, out float t);

        Assert.IsFalse(float.IsNaN(t));
        Assert.IsFalse(float.IsInfinity(t));
    }

    [Test]
    public void Clear하면_비워진다()
    {
        CharacterSnapshotBuffer buffer = Filled();

        buffer.Clear();

        Assert.IsFalse(buffer.HasAny);
        Assert.IsFalse(buffer.TrySample(0.25f, out _, out _, out _));
    }

    // ------------------------------------------------------ wrap-around

    [Test]
    public void uint_tick_비교는_wrap_around를_견딘다()
    {
        Assert.IsTrue(SequenceComparison.IsNewer(5u, 4u));
        Assert.IsFalse(SequenceComparison.IsNewer(4u, 5u));
        Assert.IsFalse(SequenceComparison.IsNewer(5u, 5u), "같은 값은 새롭지 않다.");
        Assert.IsTrue(SequenceComparison.IsNewer(1u, uint.MaxValue), "한 바퀴 돈 직후.");
        Assert.IsFalse(SequenceComparison.IsNewer(uint.MaxValue, 1u));
    }

    [Test]
    public void ushort_sequence_비교는_wrap_around를_견딘다()
    {
        Assert.IsTrue(SequenceComparison.IsNewer((ushort)5, (ushort)4));
        Assert.IsFalse(SequenceComparison.IsNewer((ushort)4, (ushort)5));
        Assert.IsTrue(SequenceComparison.IsNewer((ushort)1, ushort.MaxValue));
    }
}
