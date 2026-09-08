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

    [Test]
    public void 호스트_버퍼는_30Hz에서_80ms_과거를_보간할_상태를_보존한다()
    {
        HostSnapshotBuffer buffer = new HostSnapshotBuffer(2u);
        for (int i = 0; i < 4; i++)
        {
            HostCharacterState state = HostState(
                new Vector3(i, 0f, 0f),
                Vector3.right,
                HostCharacterFlags.Grounded);
            buffer.TryPush(new HostCharacterSnapshot(
                (uint)(100 + i),
                0.9f + i / 30f,
                state));
        }

        Assert.IsTrue(buffer.TrySample(
            0.92f,
            out HostCharacterSnapshot from,
            out HostCharacterSnapshot to,
            out float t));
        Assert.AreEqual(100u, from.HostTick);
        Assert.AreEqual(101u, to.HostTick);
        Assert.Greater(t, 0f);
        Assert.Less(t, 1f);
    }

    [Test]
    public void 접지_상태의_음수_Y속도는_지형_아래로_외삽하지_않는다()
    {
        HostCharacterState grounded = HostState(
            new Vector3(2f, 0f, 3f),
            new Vector3(4f, -2.3f, 0f),
            HostCharacterFlags.Grounded);

        Vector3 extrapolated =
            HostAuthorityRemoteCharacter.CalculateExtrapolatedPosition(grounded, 0.15f);

        Assert.AreEqual(0f, extrapolated.y, 0.0001f);
        Assert.AreEqual(2.6f, extrapolated.x, 0.0001f);
    }

    [Test]
    public void 수평_Move가_접지를_지워도_수직속도가_3000틱_동안_누적되지_않는다()
    {
        float velocity = -2f;
        for (int tick = 0; tick < 3002; tick++)
        {
            velocity = CharacterMotor.CalculateVerticalVelocity(
                velocity,
                groundedBeforeHorizontalMove: true,
                groundedAfterHorizontalMove: false,
                groundedVelocity: -2f,
                gravity: -20f,
                deltaTime: 1f / 60f);
        }

        Assert.Greater(velocity, -3f);
        Assert.Less(velocity, -2f);
    }

    [Test]
    public void 공중_낙하속도는_종단속도를_넘지_않는다()
    {
        float velocity = 0f;
        for (int tick = 0; tick < 10_000; tick++)
        {
            velocity = CharacterMotor.CalculateVerticalVelocity(
                velocity,
                groundedBeforeHorizontalMove: false,
                groundedAfterHorizontalMove: false,
                groundedVelocity: -2f,
                gravity: -20f,
                deltaTime: 1f / 60f);
        }

        Assert.AreEqual(-CharacterMotor.MaximumFallSpeed, velocity, 0.0001f);
    }

    [Test]
    public void 오른쪽_이동은_몸을_오른쪽으로_돌리고_전진_애니메이션이_된다()
    {
        float yaw = CharacterMotor.CalculateFacingYaw(
            0f,
            Vector3.right,
            0.001f,
            100f,
            1f / 60f);
        Vector2 animationInput =
            RemoteAnimatorDriver.ToFacingRelativeInput(Vector3.right * 4f, yaw);

        Assert.AreEqual(90f, yaw, 0.001f);
        Assert.AreEqual(0f, animationInput.x, 0.001f);
        Assert.AreEqual(1f, animationInput.y, 0.001f);
    }

    private static HostCharacterState HostState(
        Vector3 position,
        Vector3 motorVelocity,
        HostCharacterFlags flags) =>
        new HostCharacterState(
            position,
            0f,
            motorVelocity,
            Vector3.zero,
            flags,
            HostMovementMode.Normal,
            1f,
            0u,
            0u,
            0u,
            0u,
            0u,
            0u);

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
