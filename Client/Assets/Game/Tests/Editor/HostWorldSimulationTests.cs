using System.Collections.Generic;
using NUnit.Framework;

public sealed class HostWorldSimulationTests
{
    [Test]
    public void Step_SimulatesActorsByEntityId_ThenPhysics_ThenCaptures()
    {
        List<string> order = new List<string>();
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 7);
        FakeActor actor20 = new FakeActor(20, order);
        FakeActor actor10 = new FakeActor(10, order);
        world.RegisterActor(actor20);
        world.RegisterActor(actor10);
        world.TickPreparing += tick => order.Add($"prepare:{tick}");

        HostWorldSnapshotFrame snapshot = world.Step(_ => order.Add("physics"));

        CollectionAssert.AreEqual(new[]
        {
            "prepare:7",
            "simulate:10",
            "simulate:20",
            "physics",
            "capture:10",
            "capture:20",
        }, order);
        Assert.That(snapshot.HostTick, Is.EqualTo(7));
        Assert.That(snapshot.Actors.Count, Is.EqualTo(2));
        Assert.That(snapshot.Actors[0].EntityIdentifier, Is.EqualTo(10));
        Assert.That(snapshot.Actors[1].EntityIdentifier, Is.EqualTo(20));
        Assert.That(snapshot.Actors[0].LastResolvedInputTick, Is.EqualTo(7));
    }

    [Test]
    public void Step_ManyQueuedInputsStillSimulatesActorOnlyOncePerTick()
    {
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 30);
        FakeActor actor = new FakeActor(1, new List<string>());
        world.RegisterActor(actor);

        HostInputBatchResult batch = world.SubmitInputBatch(1, new[]
        {
            Command(30), Command(31), Command(32), Command(33),
        });
        Assert.That(batch.Accepted, Is.EqualTo(4));

        world.Step();
        Assert.That(actor.SimulateCount, Is.EqualTo(1));
        Assert.That(actor.LastInput.Command.InputTick, Is.EqualTo(30));

        world.Step();
        Assert.That(actor.SimulateCount, Is.EqualTo(2));
        Assert.That(actor.LastInput.Command.InputTick, Is.EqualTo(31));
    }

    [Test]
    public void SubmitInput_DuplicateLocalLoopbackDoesNotCauseSecondSimulation()
    {
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1);
        FakeActor actor = new FakeActor(1, new List<string>());
        world.RegisterActor(actor);
        HostInputCommand input = Command(1, HostPressedButtons.Jump);

        Assert.That(world.SubmitInput(1, input),
            Is.EqualTo(HostInputInsertResult.Accepted));
        Assert.That(world.SubmitInput(1, input),
            Is.EqualTo(HostInputInsertResult.Duplicate));

        world.Step();

        Assert.That(actor.SimulateCount, Is.EqualTo(1));
        Assert.That(actor.JumpCount, Is.EqualTo(1));
    }

    [Test]
    public void Step_MissingInputNeverRepeatsJumpEdge()
    {
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 50);
        FakeActor actor = new FakeActor(1, new List<string>());
        world.RegisterActor(actor);
        world.SubmitInput(1, Command(50, HostPressedButtons.Jump));

        world.Step();
        world.Step();
        world.Step();

        Assert.That(actor.SimulateCount, Is.EqualTo(3));
        Assert.That(actor.JumpCount, Is.EqualTo(1));
    }

    [Test]
    public void TickCompleted_ObservesAlreadyCapturedImmutableFrame()
    {
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 3);
        FakeActor actor = new FakeActor(1, new List<string>());
        world.RegisterActor(actor);
        HostWorldSnapshotFrame observed = null;
        world.TickCompleted += frame => observed = frame;

        HostWorldSnapshotFrame returned = world.Step();

        Assert.That(observed, Is.SameAs(returned));
        Assert.That(observed.HostTick, Is.EqualTo(3));
        Assert.That(world.NextTick, Is.EqualTo(4));
    }

    [Test]
    public void UnregisterActor_RemovesDepartedEntityFromFollowingSnapshot()
    {
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 10);
        FakeActor host = new FakeActor(1, new List<string>());
        FakeActor departedGuest = new FakeActor(2, new List<string>());
        world.RegisterActor(host);
        world.RegisterActor(departedGuest);

        Assert.That(world.UnregisterActor(2), Is.True);

        HostWorldSnapshotFrame snapshot = world.Step();

        Assert.That(world.ActorCount, Is.EqualTo(1));
        Assert.That(snapshot.Actors.Count, Is.EqualTo(1));
        Assert.That(snapshot.Actors[0].EntityIdentifier, Is.EqualTo(1));
        Assert.That(departedGuest.SimulateCount, Is.Zero);
    }

    private static HostInputCommand Command(
        uint tick,
        HostPressedButtons pressed = HostPressedButtons.None) =>
        new HostInputCommand(tick, 0, 0, 0, 0,
            HostHeldButtons.None, pressed,
            pressed == HostPressedButtons.Fire ? 1u : 0u);

    private sealed class FakeActor : IHostAuthoritativeActor
    {
        private readonly List<string> _order;

        public FakeActor(uint entityIdentifier, List<string> order)
        {
            EntityIdentifier = entityIdentifier;
            _order = order;
        }

        public uint EntityIdentifier { get; }
        public uint StateRevision => 0;
        public int SimulateCount { get; private set; }
        public int JumpCount { get; private set; }
        public HostResolvedInput LastInput { get; private set; }

        public void Simulate(in HostResolvedInput input, float fixedDeltaTime)
        {
            _order.Add($"simulate:{EntityIdentifier}");
            SimulateCount++;
            LastInput = input;
            if (input.Command.JumpPressed) JumpCount++;
        }

        public CharacterMotorState CaptureMotorState()
        {
            _order.Add($"capture:{EntityIdentifier}");
            return default;
        }
    }
}
