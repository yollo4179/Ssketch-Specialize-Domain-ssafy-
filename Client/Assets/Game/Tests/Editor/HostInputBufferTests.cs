using NUnit.Framework;

public sealed class HostInputBufferTests
{
    [Test]
    public void ResolveTick_AcceptsOutOfOrderInputs_AndConsumesExactTickOnce()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        HostInputCommand tick11 = Command(11, moveX: 11);
        HostInputCommand tick10 = Command(10, moveX: 10);

        Assert.That(buffer.Insert(tick11), Is.EqualTo(HostInputInsertResult.Accepted));
        Assert.That(buffer.Insert(tick10), Is.EqualTo(HostInputInsertResult.Accepted));

        HostResolvedInput first = buffer.ResolveTick(10);
        HostResolvedInput second = buffer.ResolveTick(11);

        Assert.That(first.Source, Is.EqualTo(HostInputResolutionSource.Received));
        Assert.That(first.Command.MoveX, Is.EqualTo(10));
        Assert.That(second.Source, Is.EqualTo(HostInputResolutionSource.Received));
        Assert.That(second.Command.MoveX, Is.EqualTo(11));
        Assert.That(buffer.Count, Is.Zero);
        Assert.That(buffer.LastResolvedTick, Is.EqualTo(11));
    }

    [Test]
    public void Insert_SameTickSameContentIsDuplicate_DifferentContentIsConflict()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        HostInputCommand original = Command(1, moveX: 10);

        Assert.That(buffer.Insert(original), Is.EqualTo(HostInputInsertResult.Accepted));
        Assert.That(buffer.Insert(original), Is.EqualTo(HostInputInsertResult.Duplicate));
        Assert.That(
            buffer.Insert(Command(1, moveX: 20)),
            Is.EqualTo(HostInputInsertResult.RejectedConflict));
        Assert.That(buffer.Count, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.Duplicates, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.Conflicts, Is.EqualTo(1));
    }

    [Test]
    public void ResolveTick_MissingInputHoldsTwice_ThenBecomesNeutral_WithoutEdges()
    {
        HostInputBuffer buffer = new HostInputBuffer(heldFallbackTicks: 2);
        HostInputCommand received = Command(
            20,
            moveX: 64,
            held: HostHeldButtons.Sprint,
            pressed: HostPressedButtons.Jump);
        Assert.That(buffer.Insert(received), Is.EqualTo(HostInputInsertResult.Accepted));

        HostResolvedInput exact = buffer.ResolveTick(20);
        HostResolvedInput held1 = buffer.ResolveTick(21);
        HostResolvedInput held2 = buffer.ResolveTick(22);
        HostResolvedInput neutral = buffer.ResolveTick(23);

        Assert.That(exact.Command.JumpPressed, Is.True);
        Assert.That(held1.Source, Is.EqualTo(HostInputResolutionSource.HeldFallback));
        Assert.That(held2.Source, Is.EqualTo(HostInputResolutionSource.HeldFallback));
        Assert.That(held1.Command.MoveX, Is.EqualTo(64));
        Assert.That(held1.Command.IsSprinting, Is.True);
        Assert.That(held1.Command.PressedButtons, Is.EqualTo(HostPressedButtons.None));
        Assert.That(held2.Command.PressedButtons, Is.EqualTo(HostPressedButtons.None));
        Assert.That(neutral.Source, Is.EqualTo(HostInputResolutionSource.NeutralFallback));
        Assert.That(neutral.Command.MoveX, Is.Zero);
        Assert.That(neutral.Command.HeldButtons, Is.EqualTo(HostHeldButtons.None));
        Assert.That(neutral.Command.PressedButtons, Is.EqualTo(HostPressedButtons.None));
    }

    [Test]
    public void Insert_ResolvedPastInputIsRejectedAndNeverReplayed()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        buffer.ResolveTick(100);
        buffer.ResolveTick(101);

        Assert.That(
            buffer.Insert(Command(100)),
            Is.EqualTo(HostInputInsertResult.RejectedStale));
        Assert.That(
            buffer.Insert(Command(101)),
            Is.EqualTo(HostInputInsertResult.RejectedStale));
        Assert.That(buffer.Count, Is.Zero);
    }

    [Test]
    public void Insert_StaleInputForReceivedTickIsCountedAsDuplicateStale()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        HostInputCommand received = Command(10, moveX: 20);
        Assert.That(buffer.Insert(received), Is.EqualTo(HostInputInsertResult.Accepted));
        Assert.That(buffer.ResolveTick(10).Source, Is.EqualTo(HostInputResolutionSource.Received));

        Assert.That(buffer.Insert(received), Is.EqualTo(HostInputInsertResult.RejectedStale));

        Assert.That(buffer.Diagnostics.Stale, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.StaleDuplicate, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.StaleAfterFallback, Is.Zero);
        Assert.That(buffer.Diagnostics.StaleUnclassified, Is.Zero);
    }

    [Test]
    public void Insert_FirstLateInputAfterFallbackIsSeparatedFromItsRetransmission()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        Assert.That(buffer.Insert(Command(20, moveX: 20)), Is.EqualTo(HostInputInsertResult.Accepted));
        buffer.ResolveTick(20);
        Assert.That(
            buffer.ResolveTick(21).Source,
            Is.EqualTo(HostInputResolutionSource.HeldFallback));

        Assert.That(
            buffer.Insert(Command(21, moveX: 21)),
            Is.EqualTo(HostInputInsertResult.RejectedStale));
        Assert.That(
            buffer.Insert(Command(21, moveX: 21)),
            Is.EqualTo(HostInputInsertResult.RejectedStale));

        Assert.That(buffer.Diagnostics.Stale, Is.EqualTo(2));
        Assert.That(buffer.Diagnostics.StaleAfterFallback, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.StaleDuplicate, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.StaleUnclassified, Is.Zero);
    }

    [Test]
    public void Insert_StaleOlderThanFallbackHistoryIsCountedAsUnclassified()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        buffer.ResolveTick(0);
        for (uint tick = 1; tick <= 4098; tick++) buffer.ResolveTick(tick);

        Assert.That(buffer.Insert(Command(1)), Is.EqualTo(HostInputInsertResult.RejectedStale));

        Assert.That(buffer.Diagnostics.Stale, Is.EqualTo(1));
        Assert.That(buffer.Diagnostics.StaleAfterFallback, Is.Zero);
        Assert.That(buffer.Diagnostics.StaleDuplicate, Is.Zero);
        Assert.That(buffer.Diagnostics.StaleUnclassified, Is.EqualTo(1));
    }

    [Test]
    public void ResolveTick_RequiresContinuousResolvedBoundary()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        buffer.ResolveTick(4);

        Assert.Throws<System.InvalidOperationException>(() => buffer.ResolveTick(6));
        Assert.That(buffer.LastResolvedTick, Is.EqualTo(4));
    }

    [Test]
    public void ResolveTick_WrapsFromUIntMaxToZero()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        Assert.That(
            buffer.Insert(Command(uint.MaxValue)),
            Is.EqualTo(HostInputInsertResult.Accepted));
        Assert.That(
            buffer.Insert(Command(0)),
            Is.EqualTo(HostInputInsertResult.Accepted));

        Assert.That(buffer.ResolveTick(uint.MaxValue).Source,
            Is.EqualTo(HostInputResolutionSource.Received));
        Assert.That(buffer.ResolveTick(0).Source,
            Is.EqualTo(HostInputResolutionSource.Received));
        Assert.That(buffer.LastResolvedTick, Is.Zero);
    }

    [Test]
    public void Insert_RejectsUnknownButtonsAndInvalidFireShotPair()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        HostInputCommand unknown = new HostInputCommand(
            1, 0, 0, 0, 0,
            (HostHeldButtons)0x8000,
            HostPressedButtons.None);
        HostInputCommand fireWithoutShot = Command(
            2, pressed: HostPressedButtons.Fire);

        Assert.That(buffer.Insert(unknown),
            Is.EqualTo(HostInputInsertResult.RejectedInvalid));
        Assert.That(buffer.Insert(fireWithoutShot),
            Is.EqualTo(HostInputInsertResult.RejectedInvalid));
    }

    [Test]
    public void InsertBatch_DoesNotDiscardFutureInputWhenAnotherEntryIsStale()
    {
        HostInputBuffer buffer = new HostInputBuffer();
        buffer.ResolveTick(10);

        HostInputBatchResult result = buffer.InsertBatch(new[]
        {
            Command(9),
            Command(11, moveX: 50),
        });

        Assert.That(result.Accepted, Is.EqualTo(1));
        Assert.That(result.Rejected, Is.EqualTo(1));
        Assert.That(buffer.ResolveTick(11).Command.MoveX, Is.EqualTo(50));
    }

    private static HostInputCommand Command(
        uint tick,
        sbyte moveX = 0,
        HostHeldButtons held = HostHeldButtons.None,
        HostPressedButtons pressed = HostPressedButtons.None) =>
        new HostInputCommand(tick, moveX, 0, 1234, 0, held, pressed);
}
