using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// 호스트 권위 기능 서비스 테스트입니다 (<c>GameEventWithNetwork.md</c> §12).
/// </summary>
/// <remarks>
/// 검증하는 것은 wire 바이트가 아니라 <b>행동 의미</b>입니다 — 언제 보내는가, 무엇을
/// 버리는가, 세대가 바뀌면 어떻게 되는가. 바이트는
/// <see cref="HostAuthorityProtocolTests"/>가 고정합니다.
///
/// 가짜 클라이언트는 기존 테스트의 것을 그대로 씁니다
/// (<c>FakeUdpNetworkClient</c>, <c>FakeNetworkClient</c>).
/// </remarks>
public sealed class HostAuthorityServiceTests
{
    private static readonly HostWorldContext World = new HostWorldContext(7u, 1u, 1u);
    private static readonly HostWorldContext NextWorld = new HostWorldContext(7u, 2u, 1u);

    private float _now;
    private FakeUdpNetworkClient _udp;
    private FakeNetworkClient _tcp;
    private HostAuthoritySession _session;
    private FakeRoomService _room;

    [SetUp]
    public void SetUp()
    {
        _now = 100f;
        _udp = new FakeUdpNetworkClient();
        _tcp = new FakeNetworkClient();
        _room = new FakeRoomService();
        _session = new HostAuthoritySession(_tcp, _udp, () => _now, 1f, 2, _room);
    }

    [TearDown]
    public void TearDown() => _session?.Dispose();

    // ------------------------------------------------------------------ 도우미

    private static AuthorityContextNotification Context(HostWorldContext world, uint self = 2u) =>
        new AuthorityContextNotification(world, 11u, self, 60, 30, 30, 1024u, 0UL, 4);

    private static HostCharacterStateRecord Record(
        uint entityIdentifier,
        uint resolvedTick = 0u,
        float positionX = 0f,
        uint lastEffectIdentifier = 0u) =>
        new HostCharacterStateRecord(entityIdentifier, 1u, resolvedTick,
            positionX, 0f, 0f, 0f,
            0f, 0f, 0f, 0f, 0f, 0f,
            HostCharacterFlags.Grounded, HostMovementMode.Normal, 10000,
            0u, 0u, 0u, 0u, 0, 0u, 0u, lastEffectIdentifier, 0u);

    private static WorldSnapshotNotification Snapshot(
        HostWorldContext world, uint hostTick, params HostCharacterStateRecord[] characters) =>
        new WorldSnapshotNotification(world, 1u, hostTick, 0u, 0, 1,
            characters, Array.Empty<HostBodyStateRecord>());

    private static WorldTransactionNotification Transaction(
        HostWorldContext world, uint eventSequence, uint hostTick,
        params WorldChangeRecord[] changes) =>
        new WorldTransactionNotification(world, eventSequence, hostTick, 0u, 0UL, changes);

    private static PlayerInputSample Sample(bool fire = false, bool jump = false) =>
        new PlayerInputSample(new Vector2(1f, 0f), 90f, 0f,
            isSprinting: true, isInteractHeld: false, jumpPressed: jump, firePressed: fire);

    private static HostInputCommand ToHostInput(PlayerInputCommand input) =>
        new HostInputCommand(
            input.InputTick,
            input.MoveX,
            input.MoveZ,
            input.AimYaw,
            input.AimPitch,
            (HostHeldButtons)input.HeldButtons,
            (HostPressedButtons)input.PressedButtons,
            input.ShotIdentifier,
            input.ViewTick,
            input.EquippedObjectEntityIdentifier,
            input.EquipmentRevision,
            input.ViewOriginX,
            input.ViewOriginY,
            input.ViewOriginZ);

    private static PlayerInputCommand MovementCommand(uint inputTick, sbyte moveX = 127) =>
        new PlayerInputCommand(
            inputTick,
            moveX,
            0,
            0,
            0,
            HeldInputButtons.None,
            PressedInputButtons.None,
            0u,
            inputTick);

    /// <summary>
    /// 프로덕션 Bridge와 같은 월드·Entity 검사 뒤 기존 SubmitInput 경로로 전달하는 과정입니다.
    /// 테스트에서는 Update를 호출하지 않고 TickPreparing에서 전용 큐만 처리합니다.
    /// </summary>
    private IDisposable BindGuestInputPreTickPump(
        HostWorldSimulation simulation,
        uint entityIdentifier,
        List<HostInputInsertResult> insertResults,
        int maximumBatchesPerTick = 64)
    {
        IDisposable subscription = _udp.Messages.Subscribe<PlayerInputBatchNotification>(batch =>
        {
            if (!_session.Accepts(batch.World) ||
                batch.ActorEntityIdentifier != entityIdentifier)
            {
                return;
            }

            for (int index = 0; index < batch.Commands.Count; index++)
            {
                insertResults.Add(simulation.SubmitInput(
                    entityIdentifier,
                    ToHostInput(batch.Commands[index])));
            }
        });
        simulation.TickPreparing += _ =>
            _udp.PumpPlayerInputBatches(maximumBatchesPerTick);
        return subscription;
    }

    private static Action<uint> CreateLocalPreTickPipeline(
        PlayerInputStream input,
        HostWorldSimulation world,
        uint entityIdentifier,
        List<HostInputInsertResult> insertResults = null,
        bool submitRelayDuplicate = false)
    {
        return tick =>
        {
            AuthorityInputPreparationResult preparation = input.PrepareAuthorityTick(tick);
            Assert.IsTrue(preparation.HasCommand, $"tick={tick}, status={preparation.Status}");

            HostInputCommand command = ToHostInput(preparation.Command);
            insertResults?.Add(world.SubmitInput(entityIdentifier, command));
            if (insertResults == null)
                world.SubmitInput(entityIdentifier, command);

            if (submitRelayDuplicate)
                insertResults?.Add(world.SubmitInput(entityIdentifier, command));
        };
    }

    /// <summary>권위 구성과 시작 알림을 보내 입력을 낼 수 있는 상태로 만듭니다.</summary>
    private void BeginSimulation(HostWorldContext world, uint startHostTick = 1000u)
    {
        _tcp.Receive(Context(world));
        _tcp.Receive(new SimulationStartedNotification(world, startHostTick, 0u));
    }

    // ================================================================== 세션

    [Test]
    public void 권위_구성을_받기_전에는_어떤_패킷도_받지_않는다()
    {
        Assert.IsFalse(_session.HasWorld);
        Assert.IsFalse(_session.Accepts(World));
        Assert.AreEqual(0u, _session.SelfEntityIdentifier);
    }

    /// <summary>
    /// 세 값을 모두 봅니다. authorityEpoch까지 보는 것은 이전 호스트가 보낸 패킷을
    /// 막기 위해서입니다 — 호스트가 바뀌어도 roomId와 worldEpoch는 그대로입니다.
    /// </summary>
    [Test]
    public void 세대가_다른_패킷은_거부한다()
    {
        _tcp.Receive(Context(World));

        Assert.IsTrue(_session.Accepts(World));
        Assert.IsFalse(_session.Accepts(NextWorld), "worldEpoch가 다른데 받았다.");
        Assert.IsFalse(_session.Accepts(new HostWorldContext(7u, 1u, 2u)),
            "authorityEpoch가 다른데 받았다.");
        Assert.IsFalse(_session.Accepts(new HostWorldContext(8u, 1u, 1u)),
            "roomId가 다른데 받았다.");
    }

    [Test]
    public void 같은_세대를_다시_받아도_상태를_비우지_않는다()
    {
        int worldChanges = 0;
        _session.WorldChanged += _ => worldChanges++;

        _tcp.Receive(Context(World));
        _tcp.Receive(Context(World));

        Assert.AreEqual(1, worldChanges, "재전송으로 상태를 두 번 비웠다.");
    }

    [Test]
    public void 호스트_교체_seed는_현재_context에서만_전달된다()
    {
        int received = 0;
        HostMigrationSeedNotification latest = null;
        _session.MigrationSeedReceived += seed =>
        {
            received++;
            latest = seed;
        };

        _tcp.Receive(new HostMigrationSeedNotification(
            World, 1UL, false, Array.Empty<HostMigrationCharacterSeed>()));
        Assert.AreEqual(0, received, "2502 전에 migration seed를 받았다.");

        _tcp.Receive(Context(World));
        _tcp.Receive(new HostMigrationSeedNotification(
            NextWorld, 2UL, false, Array.Empty<HostMigrationCharacterSeed>()));
        Assert.AreEqual(0, received, "다른 context의 migration seed를 받았다.");

        _tcp.Receive(new HostMigrationSeedNotification(
            World,
            3UL,
            true,
            new[] { new HostMigrationCharacterSeed(2u, 1f, 2f, 3f, 90f) }));
        Assert.AreEqual(1, received);
        Assert.AreEqual(3UL, latest.MigrationIdentifier);
    }

    [Test]
    public void 호스트_교체_복원_완료는_현재_context와_disposition을_보낸다()
    {
        _tcp.Receive(Context(World));

        _session.MarkMigrationReadyAsync(
            9UL,
            HostMigrationRestoreDisposition.SeedApplied).GetAwaiter().GetResult();

        Assert.AreEqual(1, _tcp.Sent.Count);
        Assert.IsInstanceOf<HostMigrationReadyRequest>(_tcp.Sent[0]);
        var request = (HostMigrationReadyRequest)_tcp.Sent[0];
        Assert.AreEqual(World, request.World);
        Assert.AreEqual(9UL, request.MigrationIdentifier);
        Assert.AreEqual(HostMigrationRestoreDisposition.SeedApplied, request.Disposition);
    }

    /// <summary>
    /// 시계 왕복이 아직 없어도 추정 tick은 흘러야 합니다. 얼어붙으면 입력이 한 tick만
    /// 기록되고, 화면에서는 캐릭터가 첫 걸음만 떼고 멈춥니다.
    /// </summary>
    [Test]
    public void 시계가_없어도_시작_tick부터_추정이_흐른다()
    {
        BeginSimulation(World, 1000u);
        Assert.AreEqual(1000u, _session.EstimatedHostTick);

        _now += 1f;
        Assert.GreaterOrEqual(_session.EstimatedHostTick, 1055u,
            "1초가 지났는데 60Hz만큼 흐르지 않았다.");
    }

    [Test]
    public void 방을_나가면_시계_probe를_멈춘다()
    {
        // 2601 은 방에 브로드캐스티돼 이미 나간 사람에게는 오지 않는다. 그래서 퇴장
        // 신호로도 멈춰야 한다 — 멈추지 않으면 1초마다 2505 가 서버에서 거부된다.
        BeginSimulation(World);
        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count);

        _room.Exit();

        _now += 2f;
        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count,
            "방을 나간 뒤에도 시계 probe 를 계속 보냈다.");

        Assert.IsFalse(_session.HasWorld, "퇴장했는데 권위 월드를 잡고 있다.");
        Assert.IsFalse(_session.IsSimulating, "퇴장했는데 시뮬레이션 중으로 남아 있다.");
        Assert.AreEqual(0u, _session.SelfEntityIdentifier,
            "나간 방의 entity 번호를 그대로 들고 있으면 재접속 뒤에도 그 번호로 보낸다.");
    }

    [Test]
    public void 방을_나갔다_다시_들어오면_다시_보낸다()
    {
        BeginSimulation(World);
        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count);

        _room.Exit();
        _now += 2f;
        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count);

        // 새 방에 들어가 권위 구성과 시작을 다시 받으면 정상화되어야 한다.
        BeginSimulation(NextWorld);
        _session.Tick();
        Assert.AreEqual(2, _udp.Sent.Count, "다시 들어왔는데 시계 probe 가 재개되지 않았다.");
        Assert.IsTrue(_session.IsSimulating);
    }

    [Test]
    public void 시계_probe는_주기를_지킨다()
    {
        BeginSimulation(World);

        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count);
        Assert.IsInstanceOf<HostClockProbeRequest>(_udp.Sent[0]);

        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count, "주기 전에 다시 보냈다.");

        _now += 1.1f;
        _session.Tick();
        Assert.AreEqual(2, _udp.Sent.Count, "주기가 지났는데 보내지 않았다.");
    }

    [Test]
    public void 시뮬레이션_종료_뒤에는_시계_probe를_보내지_않는다()
    {
        BeginSimulation(World);
        _session.Tick();
        Assert.AreEqual(1, _udp.Sent.Count);

        _tcp.Receive(new SimulationEndedNotification(
            World, SimulationEndReason.HostStalled));
        _now += 2f;
        _session.Tick();

        Assert.AreEqual(1, _udp.Sent.Count,
            "종료된 권위 context로 시계 probe를 계속 보냈다.");
    }

    /// <summary>
    /// 늦게 도착한 이전 probe의 답으로 시계를 흔들면 tick 추정이 앞뒤로 요동칩니다.
    /// </summary>
    [Test]
    public void 짝이_맞지_않는_시계_응답은_버린다()
    {
        BeginSimulation(World);
        _session.Tick();
        HostClockProbeRequest first = (HostClockProbeRequest)_udp.Sent[0];

        _now += 1.1f;
        _session.Tick();

        // 첫 probe의 답이 뒤늦게 도착했습니다.
        _udp.Receive(new HostClockProbeResponse(World, first.ProbeIdentifier, 2u,
            first.ClientSendMicroseconds, 0UL, 0UL, 900u, 0UL));

        Assert.IsFalse(_session.HasClock);
        Assert.GreaterOrEqual(_session.Diagnostics.ClockRepliesDropped, 1);
    }

    /// <summary>
    /// 왕복 시간은 호스트가 패킷을 들고 있던 시간을 뺀 순수 네트워크 시간입니다.
    /// </summary>
    [Test]
    public void 왕복_측정에서_호스트_보유_시간을_뺀다()
    {
        BeginSimulation(World);
        _session.Tick();
        HostClockProbeRequest probe = (HostClockProbeRequest)_udp.Sent[0];

        // 편도 20ms, 호스트가 5ms 들고 있었다고 가정합니다.
        _now += 0.045f;
        ulong t0 = probe.ClientSendMicroseconds;
        ulong t1 = t0 + 20_000UL;
        ulong t2 = t1 + 5_000UL;
        _udp.Receive(new HostClockProbeResponse(World, probe.ProbeIdentifier, 2u,
            t0, t1, t2, 2000u, t2));

        Assert.IsTrue(_session.HasClock);
        Assert.AreEqual(0.040f, _session.RoundTripSeconds, 0.003f);
    }

    [Test]
    public void 다른_actor거나_역전된_호스트_시계_응답은_버린다()
    {
        BeginSimulation(World);
        _session.Tick();
        HostClockProbeRequest first = (HostClockProbeRequest)_udp.Sent[0];

        _now += 0.02f;
        _udp.Receive(new HostClockProbeResponse(
            World, first.ProbeIdentifier, 99u,
            first.ClientSendMicroseconds, 10UL, 20UL, 1000u, 15UL));
        Assert.IsFalse(_session.HasClock);

        _now += 1.1f;
        _session.Tick();
        HostClockProbeRequest second = (HostClockProbeRequest)_udp.Sent[1];
        _now += 0.02f;
        _udp.Receive(new HostClockProbeResponse(
            World, second.ProbeIdentifier, 2u,
            second.ClientSendMicroseconds, 30UL, 20UL, 1001u, 15UL));

        Assert.IsFalse(_session.HasClock);
        Assert.GreaterOrEqual(_session.Diagnostics.ClockRepliesDropped, 2);
    }

    /// <summary>
    /// 입력이 호스트에 도착했을 때 이미 지나간 tick이면 버려집니다. 목표 tick은
    /// 편도 지연과 여유만큼 앞서 있어야 합니다.
    /// </summary>
    [Test]
    public void 입력_목표_tick은_지연만큼_앞선다()
    {
        BeginSimulation(World);
        _session.Tick();
        HostClockProbeRequest probe = (HostClockProbeRequest)_udp.Sent[0];

        _now += 0.045f;
        ulong t0 = probe.ClientSendMicroseconds;
        _udp.Receive(new HostClockProbeResponse(World, probe.ProbeIdentifier, 2u,
            t0, t0 + 20_000UL, t0 + 25_000UL, 2000u, t0 + 25_000UL));

        uint estimated = _session.EstimatedHostTick;
        uint target = _session.NextInputTick;

        // 편도 20ms는 60Hz에서 2틱, 여기에 고정 여유 2틱입니다.
        Assert.GreaterOrEqual(target, estimated + 3);
        Assert.LessOrEqual(target, estimated + 5);
    }

    [Test]
    public void 새_월드가_오면_시계와_시뮬레이션_상태를_비운다()
    {
        BeginSimulation(World);
        _session.Tick();
        HostClockProbeRequest probe = (HostClockProbeRequest)_udp.Sent[0];
        _now += 0.045f;
        _udp.Receive(new HostClockProbeResponse(World, probe.ProbeIdentifier, 2u,
            probe.ClientSendMicroseconds, 0UL, 0UL, 2000u, 0UL));

        _tcp.Receive(Context(NextWorld));

        Assert.IsFalse(_session.HasClock, "이전 월드의 시계가 남았다.");
        Assert.IsFalse(_session.IsSimulating, "이전 월드의 시뮬레이션이 남았다.");
    }

    [Test]
    public void 이전_세대의_종료_알림은_무시한다()
    {
        BeginSimulation(World);
        _tcp.Receive(Context(NextWorld));
        BeginSimulation(NextWorld, 10u);

        _tcp.Receive(new SimulationEndedNotification(World, SimulationEndReason.HostLeft));
        Assert.IsTrue(_session.IsSimulating, "지나간 세대의 종료로 현재 세션을 끝냈다.");

        SimulationEndReason observed = SimulationEndReason.Unknown;
        _session.Ended += reason => observed = reason;
        _tcp.Receive(new SimulationEndedNotification(NextWorld, SimulationEndReason.HostLeft));

        Assert.IsFalse(_session.IsSimulating);
        Assert.AreEqual(SimulationEndReason.HostLeft, observed);
    }

    [Test]
    public void 권위_구성_전에_Ready를_보내면_예외다()
    {
        Assert.Throws<InvalidOperationException>(() => { _session.MarkReadyAsync(0UL); });
    }

    // ================================================================== 입력

    [Test]
    public void 시뮬레이션_전에는_입력을_기록도_송신도_하지_않는다()
    {
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample());

        Assert.AreEqual(0, input.UnresolvedCount);
        Assert.AreEqual(0, _udp.Sent.Count);
    }

    /// <summary>
    /// 렌더 FPS가 송신 주기보다 높으면 흔히 일어나는 일입니다. 나중 값으로 덮으면
    /// 이미 보낸 batch와 다음 batch의 같은 tick이 서로 다른 내용을 담게 됩니다.
    /// </summary>
    [Test]
    public void 같은_tick의_명령은_불변이다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample());
        uint recorded = input.LastRecordedTick;

        input.Publish(Sample(fire: true));

        Assert.AreEqual(1, input.UnresolvedCount, "같은 tick으로 두 번 기록했다.");
        Assert.AreEqual(recorded, input.LastRecordedTick);
    }

    /// <summary>
    /// 이미 준비한 tick 뒤에 들어온 Jump edge가 다음 유효 tick까지 보존되는지 검증합니다.
    /// </summary>
    [Test]
    public void 같은_tick에_늦게_들어온_점프_edge는_다음_tick에_보존된다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        uint runnerNextTick = 1000u;
        using (input.BindAuthorityTickSource(() => runnerNextTick))
        {
            input.Publish(Sample());
            input.PrepareAuthorityTick(runnerNextTick);
            input.Publish(Sample(jump: true));

            Assert.IsTrue(input.TryGetCommand(1000u, out PlayerInputCommand first));
            Assert.IsFalse(first.HasJump, "이미 준비한 같은 tick 명령을 바꿨다.");

            runnerNextTick = 1001u;
            input.PrepareAuthorityTick(runnerNextTick);

            Assert.IsTrue(input.TryGetCommand(1001u, out PlayerInputCommand next));
            Assert.IsTrue(next.HasJump, "한 프레임짜리 Jump edge를 잃었다.");
        }
    }

    [Test]
    public void 렌더가_밀려_세_tick이_비면_직전_held_입력으로_연속해서_채운다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        PlayerInputSample heldLeft = new PlayerInputSample(
            new Vector2(-1f, 0f), 45f, 0f,
            isSprinting: true, isInteractHeld: true,
            jumpPressed: false, firePressed: false);
        PlayerInputSample released = new PlayerInputSample(
            Vector2.zero, 90f, 0f,
            isSprinting: false, isInteractHeld: false,
            jumpPressed: false, firePressed: false);

        uint firstTick = _session.NextInputTick;
        Assert.AreEqual(1, input.Publish(heldLeft));
        _now += 4.01f / _session.SimulationHz;
        Assert.AreEqual(4, input.Publish(released));

        IReadOnlyList<PlayerInputCommand> commands = input.GetUnresolvedCommands();
        Assert.AreEqual(5, commands.Count);
        for (int i = 1; i <= 3; i++)
        {
            Assert.AreEqual(firstTick + (uint)i, commands[i].InputTick);
            Assert.AreEqual(HostAuthorityProtocol.EncodeMoveAxis(-1f), commands[i].MoveX);
            Assert.IsTrue((commands[i].HeldButtons & HeldInputButtons.Sprint) != 0);
            Assert.IsTrue((commands[i].HeldButtons & HeldInputButtons.InteractHold) != 0);
        }

        Assert.AreEqual(firstTick + 4u, commands[4].InputTick);
        Assert.AreEqual(0, commands[4].MoveX, "현재 목표 tick에는 새로 읽은 released 입력이 들어가야 한다.");
        Assert.AreEqual(HeldInputButtons.None, commands[4].HeldButtons);

        PlayerInputBatchRequest latestBatch =
            (PlayerInputBatchRequest)_udp.Sent[_udp.Sent.Count - 1];
        Assert.AreEqual(5, latestBatch.Commands.Count);
        for (int i = 0; i < latestBatch.Commands.Count; i++)
            Assert.AreEqual(firstTick + (uint)i, latestBatch.Commands[i].InputTick);
    }

    [Test]
    public void backfill_중_Jump와_Fire_edge는_현재_목표_tick에만_한번_기록된다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        uint firstTick = _session.NextInputTick;
        input.Publish(Sample());
        _now += 5.01f / _session.SimulationHz;
        input.Publish(new PlayerInputSample(
            Vector2.zero, 90f, 0f,
            isSprinting: false, isInteractHeld: false,
            jumpPressed: true, firePressed: true,
            isAiming: true));

        IReadOnlyList<PlayerInputCommand> commands = input.GetUnresolvedCommands();
        for (int i = 1; i <= 3; i++)
        {
            Assert.IsFalse(commands[i].HasJump);
            Assert.IsFalse(commands[i].HasFire);
            Assert.AreEqual(0u, commands[i].ShotIdentifier);
        }

        PlayerInputCommand target = commands[4];
        Assert.AreEqual(firstTick + 5u, target.InputTick);
        Assert.IsTrue(target.HasJump);
        Assert.IsTrue(target.HasFire);
        Assert.AreNotEqual(0u, target.ShotIdentifier);
    }

    [Test]
    public void 세_tick보다_긴_공백도_앞쪽_세_tick은_직전_held_입력으로_채운다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        PlayerInputSample heldLeft = new PlayerInputSample(
            new Vector2(-1f, 0f), 45f, 0f,
            isSprinting: true, isInteractHeld: true,
            jumpPressed: false, firePressed: false);

        uint firstTick = _session.NextInputTick;
        input.Publish(heldLeft);
        _now += 5.01f / _session.SimulationHz;
        Assert.AreEqual(4, input.Publish(PlayerInputSample.Empty));

        IReadOnlyList<PlayerInputCommand> commands = input.GetUnresolvedCommands();
        Assert.AreEqual(5, commands.Count);
        Assert.AreEqual(firstTick, commands[0].InputTick);
        for (int i = 1; i <= 3; i++)
        {
            Assert.AreEqual(firstTick + (uint)i, commands[i].InputTick);
            Assert.AreEqual(HostAuthorityProtocol.EncodeMoveAxis(-1f), commands[i].MoveX);
            Assert.IsTrue((commands[i].HeldButtons & HeldInputButtons.Sprint) != 0);
            Assert.IsTrue((commands[i].HeldButtons & HeldInputButtons.InteractHold) != 0);
        }

        Assert.AreEqual(firstTick + 5u, commands[4].InputTick);
        Assert.AreEqual(0, commands[4].MoveX);
        Assert.AreEqual(HeldInputButtons.None, commands[4].HeldButtons);
    }

    [Test]
    public void backfill은_uint_tick_wraparound에서도_연속된다()
    {
        BeginSimulation(World, uint.MaxValue - 3u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample());
        _now += 4.01f / _session.SimulationHz;
        Assert.AreEqual(4, input.Publish(Sample()));

        IReadOnlyList<PlayerInputCommand> commands = input.GetUnresolvedCommands();
        Assert.AreEqual(uint.MaxValue - 1u, commands[0].InputTick);
        Assert.AreEqual(uint.MaxValue, commands[1].InputTick);
        Assert.AreEqual(0u, commands[2].InputTick);
        Assert.AreEqual(1u, commands[3].InputTick);
        Assert.AreEqual(2u, commands[4].InputTick);
    }

    [Test]
    public void 호스트가_fallback으로_이미_확정한_tick은_backfill하지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        uint firstTick = _session.NextInputTick;
        input.Publish(Sample());

        // 다음 두 tick은 호스트가 입력 없이 fallback으로 이미 처리했다고 가정합니다.
        input.MarkResolved(firstTick + 2u);
        _now += 4.01f / _session.SimulationHz;
        Assert.AreEqual(2, input.Publish(Sample()));

        IReadOnlyList<PlayerInputCommand> commands = input.GetUnresolvedCommands();
        Assert.AreEqual(2, commands.Count);
        Assert.AreEqual(firstTick + 3u, commands[0].InputTick);
        Assert.AreEqual(firstTick + 4u, commands[1].InputTick);
    }

    /// <summary>
    /// 물리 호스트는 Update에서 샘플만 보관하고 Runner의 pre-tick에서 정확한 tick 명령을
    /// 한 번만 준비하는지 검증합니다.
    /// </summary>
    [Test]
    public void 호스트_로컬_명령은_Runner_pre_tick에서_한번만_발행된다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        List<PlayerInputCommand> recorded = new List<PlayerInputCommand>();
        input.CommandRecorded += command => recorded.Add(command);

        uint runnerNextTick = 1000u;
        using (input.BindAuthorityTickSource(() => runnerNextTick))
        {
            input.Publish(Sample());
            input.Publish(Sample(fire: true));
            Assert.AreEqual(0, recorded.Count, "Update가 호스트 명령을 미리 확정했다.");

            AuthorityInputPreparationResult first = input.PrepareAuthorityTick(runnerNextTick);
            AuthorityInputPreparationResult duplicate = input.PrepareAuthorityTick(runnerNextTick);
            Assert.AreEqual(AuthorityInputPreparationStatus.Prepared, first.Status);
            Assert.AreEqual(AuthorityInputPreparationStatus.AlreadyPrepared, duplicate.Status);
            Assert.AreEqual(1, recorded.Count, "같은 tick의 명령을 두 번 발행했다.");
            Assert.AreEqual(1000u, recorded[0].InputTick);
            Assert.AreEqual(1000u, recorded[0].ViewTick);
            Assert.IsTrue(recorded[0].HasFire);

            runnerNextTick = 1001u;
            input.PrepareAuthorityTick(runnerNextTick);

            Assert.AreEqual(2, recorded.Count);
            Assert.AreEqual(1001u, recorded[1].InputTick);
            Assert.IsFalse(recorded[1].HasFire, "발사 edge가 다음 tick에 반복됐다.");
        }

        _now += 0.04f;
        input.Publish(Sample());

        Assert.GreaterOrEqual(recorded.Count, 3);
        Assert.Greater(recorded[recorded.Count - 1].InputTick, 1001u,
            "바인딩 해제 뒤에도 Runner tick provider가 남았다.");
    }

    [Test]
    public void 호스트_pre_tick은_한번_읽은_W를_추가_Update없이_6틱_공급한다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(2u);
        world.RegisterActor(actor);

        using (input.BindAuthorityTickSource(() => world.NextTick))
        {
            input.Publish(Sample());
            world.TickPreparing += CreateLocalPreTickPipeline(input, world, actor.EntityIdentifier);
            for (int i = 0; i < 6; i++) world.Step();
        }

        Assert.AreEqual(6, actor.Inputs.Count);
        for (int i = 0; i < actor.Inputs.Count; i++)
        {
            Assert.AreEqual(HostInputResolutionSource.Received, actor.Inputs[i].Source);
            Assert.AreEqual(HostAuthorityProtocol.EncodeMoveAxis(1f), actor.Inputs[i].Command.MoveX);
            Assert.IsTrue((actor.Inputs[i].Command.HeldButtons & HostHeldButtons.Sprint) != 0);
        }
    }

    [Test]
    public void 게스트_입력_전용_큐는_Update없이_pre_tick에서_실제_입력으로_소비된다()
    {
        BeginSimulation(World, 1000u);
        HostWorldSimulation simulation = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(3u);
        List<HostInputInsertResult> insertResults = new List<HostInputInsertResult>();
        simulation.RegisterActor(actor);

        PlayerInputCommand[] commands = new PlayerInputCommand[6];
        for (int index = 0; index < commands.Length; index++)
            commands[index] = MovementCommand(1000u + (uint)index);

        using (BindGuestInputPreTickPump(
                   simulation,
                   actor.EntityIdentifier,
                   insertResults))
        {
            _udp.EnqueuePlayerInputBatch(new PlayerInputBatchNotification(
                World,
                actor.EntityIdentifier,
                commands));

            // 일반 Update/Pump를 호출하지 않아도 각 권위 tick의 Resolve 전에 입력을 준비하는 과정입니다.
            for (int index = 0; index < commands.Length; index++)
                simulation.Step();
        }

        Assert.AreEqual(6, insertResults.Count);
        Assert.That(insertResults, Has.All.EqualTo(HostInputInsertResult.Accepted));
        Assert.AreEqual(6, actor.Inputs.Count);
        Assert.That(actor.Inputs, Has.All.Matches<HostResolvedInput>(
            input => input.Source == HostInputResolutionSource.Received));
    }

    [Test]
    public void 확정한_tick의_게스트_입력은_pre_tick_큐에서도_stale이고_재실행되지_않는다()
    {
        BeginSimulation(World, 1000u);
        HostWorldSimulation simulation = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(3u);
        List<HostInputInsertResult> insertResults = new List<HostInputInsertResult>();
        simulation.RegisterActor(actor);

        using (BindGuestInputPreTickPump(
                   simulation,
                   actor.EntityIdentifier,
                   insertResults))
        {
            simulation.Step();
            _udp.EnqueuePlayerInputBatch(new PlayerInputBatchNotification(
                World,
                actor.EntityIdentifier,
                new[] { MovementCommand(1000u) }));
            simulation.Step();
        }

        CollectionAssert.AreEqual(
            new[] { HostInputInsertResult.RejectedStale },
            insertResults);
        Assert.AreEqual(2, actor.Inputs.Count);
        Assert.AreEqual(1000u, actor.Inputs[0].Command.InputTick);
        Assert.AreEqual(1001u, actor.Inputs[1].Command.InputTick);
        Assert.IsTrue(actor.Inputs[0].UsedFallback);
        Assert.IsTrue(actor.Inputs[1].UsedFallback);
    }

    [Test]
    public void 한_batch의_stale_명령은_거절하고_유효한_미래_명령은_보존한다()
    {
        BeginSimulation(World, 1000u);
        HostWorldSimulation simulation = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(3u);
        List<HostInputInsertResult> insertResults = new List<HostInputInsertResult>();
        simulation.RegisterActor(actor);

        using (BindGuestInputPreTickPump(
                   simulation,
                   actor.EntityIdentifier,
                   insertResults))
        {
            simulation.Step();
            _udp.EnqueuePlayerInputBatch(new PlayerInputBatchNotification(
                World,
                actor.EntityIdentifier,
                new[] { MovementCommand(1000u), MovementCommand(1002u) }));
            simulation.Step();
            simulation.Step();
        }

        CollectionAssert.AreEqual(
            new[]
            {
                HostInputInsertResult.RejectedStale,
                HostInputInsertResult.Accepted
            },
            insertResults);
        Assert.AreEqual(HostInputResolutionSource.Received, actor.Inputs[2].Source);
        Assert.AreEqual(1002u, actor.Inputs[2].Command.InputTick);
    }

    [Test]
    public void 전용_큐는_상한과_반복_Pump를_지키고_이전_월드_입력을_발행하지_않는다()
    {
        BeginSimulation(World, 1000u);
        int acceptedBatches = 0;
        using IDisposable subscription =
            _udp.Messages.Subscribe<PlayerInputBatchNotification>(batch =>
            {
                if (_session.Accepts(batch.World)) acceptedBatches++;
            });

        for (uint index = 0; index < 5u; index++)
        {
            _udp.EnqueuePlayerInputBatch(new PlayerInputBatchNotification(
                World,
                3u,
                new[] { MovementCommand(1000u + index) }));
        }

        PlayerInputBatchPumpResult first = _udp.PumpPlayerInputBatches(2);
        PlayerInputBatchPumpResult second = _udp.PumpPlayerInputBatches(2);
        PlayerInputBatchPumpResult third = _udp.PumpPlayerInputBatches(2);

        Assert.AreEqual(2, first.ProcessedBatches);
        Assert.AreEqual(3, first.RemainingBatches);
        Assert.IsTrue(first.BudgetExhausted);
        Assert.AreEqual(2, second.ProcessedBatches);
        Assert.AreEqual(1, second.RemainingBatches);
        Assert.IsTrue(second.BudgetExhausted);
        Assert.AreEqual(1, third.ProcessedBatches);
        Assert.AreEqual(0, third.RemainingBatches);
        Assert.IsFalse(third.BudgetExhausted);
        Assert.AreEqual(5, acceptedBatches);

        // 같은 항목은 이미 제거됐으므로 기존 Update Pump가 다시 발행하지 않는 상태입니다.
        _udp.Pump();
        Assert.AreEqual(5, acceptedBatches);

        _udp.EnqueuePlayerInputBatch(new PlayerInputBatchNotification(
            World,
            3u,
            new[] { MovementCommand(1006u) }));
        BeginSimulation(NextWorld, 2000u);
        _udp.PumpPlayerInputBatches();

        Assert.AreEqual(5, acceptedBatches, "이전 월드 입력이 새 월드 구독자에게 적용됐다.");
    }

    [Test]
    public void 호스트_pre_tick은_점프_edge를_6틱_중_정확히_한번만_소비한다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(2u);
        world.RegisterActor(actor);

        using (input.BindAuthorityTickSource(() => world.NextTick))
        {
            input.Publish(Sample(jump: true));
            world.TickPreparing += CreateLocalPreTickPipeline(input, world, actor.EntityIdentifier);
            for (int i = 0; i < 6; i++) world.Step();
        }

        Assert.AreEqual(1, actor.JumpCount);
    }

    [Test]
    public void 호스트_pre_tick은_이동_해제_샘플을_다음_tick에_반영한다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(2u);
        world.RegisterActor(actor);

        using (input.BindAuthorityTickSource(() => world.NextTick))
        {
            world.TickPreparing += CreateLocalPreTickPipeline(input, world, actor.EntityIdentifier);
            input.Publish(Sample());
            world.Step();

            input.Publish(PlayerInputSample.Empty);
            world.Step();
        }

        Assert.AreNotEqual(0, actor.Inputs[0].Command.MoveX);
        Assert.AreEqual(0, actor.Inputs[1].Command.MoveX);
        Assert.AreEqual(HostHeldButtons.None, actor.Inputs[1].Command.HeldButtons);
    }

    [Test]
    public void 입력_잠금으로_취소한_점프는_나중_tick에_실행되지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(2u);
        List<InputEdgeTrace> traces = new List<InputEdgeTrace>();
        input.EdgeTraced += trace => traces.Add(trace);
        world.RegisterActor(actor);

        using (input.BindAuthorityTickSource(() => world.NextTick))
        {
            world.TickPreparing += CreateLocalPreTickPipeline(input, world, actor.EntityIdentifier);
            input.Publish(Sample(jump: true));
            input.CancelPendingEdges();
            input.Publish(PlayerInputSample.Empty);
            world.Step();
        }

        Assert.AreEqual(0, actor.JumpCount);
        Assert.AreEqual(1, traces.FindAll(trace =>
            trace.Kind == InputEdgeKind.Jump && trace.Stage == InputEdgeTraceStage.Cancelled).Count);
    }

    [Test]
    public void 소비_전_두_점프는_정책대로_하나로_합쳐지고_한번만_실행된다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(2u);
        List<InputEdgeTrace> traces = new List<InputEdgeTrace>();
        input.EdgeTraced += trace => traces.Add(trace);
        world.RegisterActor(actor);

        using (input.BindAuthorityTickSource(() => world.NextTick))
        {
            world.TickPreparing += CreateLocalPreTickPipeline(input, world, actor.EntityIdentifier);
            input.Publish(Sample(jump: true));
            input.Publish(Sample(jump: true));
            world.Step();
            world.Step();
        }

        Assert.AreEqual(2, traces.FindAll(trace =>
            trace.Kind == InputEdgeKind.Jump && trace.Stage == InputEdgeTraceStage.Captured).Count);
        Assert.AreEqual(1, traces.FindAll(trace =>
            trace.Kind == InputEdgeKind.Jump && trace.Stage == InputEdgeTraceStage.Coalesced).Count);
        Assert.AreEqual(1, traces.FindAll(trace =>
            trace.Kind == InputEdgeKind.Jump && trace.Stage == InputEdgeTraceStage.Attached).Count);
        Assert.AreEqual(1, actor.JumpCount);
    }

    [Test]
    public void 로컬_명령의_중계_Duplicate는_점프를_두번_실행하지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        HostWorldSimulation world = new HostWorldSimulation(firstHostTick: 1000u);
        RecordingInputActor actor = new RecordingInputActor(2u);
        List<HostInputInsertResult> insertResults = new List<HostInputInsertResult>();
        world.RegisterActor(actor);

        using (input.BindAuthorityTickSource(() => world.NextTick))
        {
            world.TickPreparing += CreateLocalPreTickPipeline(
                input,
                world,
                actor.EntityIdentifier,
                insertResults,
                submitRelayDuplicate: true);
            input.Publish(Sample(jump: true));
            world.Step();
        }

        CollectionAssert.AreEqual(
            new[] { HostInputInsertResult.Accepted, HostInputInsertResult.Duplicate },
            insertResults);
        Assert.AreEqual(1, actor.JumpCount);
        Assert.AreEqual(1, actor.Inputs.Count);
    }

    [Test]
    public void 게스트_새_점프_명령은_정기_송신_전에도_즉시_보낸다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        List<InputEdgeTrace> traces = new List<InputEdgeTrace>();
        input.EdgeTraced += trace => traces.Add(trace);

        // 첫 Publish가 다음 30Hz 송신 예약 시각을 잡는 과정입니다.
        input.Publish(Sample());
        int batchesBeforeJump = _udp.Sent.Count;

        // 20ms는 60Hz 입력 tick은 전진하지만 30Hz 정기 송신 예약에는 아직 이른 구간입니다.
        // 새 Jump 명령은 예약을 기다리지 않고 바로 같은 불변 batch에 포함돼야 합니다.
        _now += 0.02f;
        Assert.AreEqual(1, input.Publish(Sample(jump: true)));
        uint jumpTick = input.LastRecordedTick;
        Assert.AreEqual(batchesBeforeJump + 1, _udp.Sent.Count);
        PlayerInputBatchRequest jumpBatch =
            (PlayerInputBatchRequest)_udp.Sent[_udp.Sent.Count - 1];
        Assert.IsTrue(jumpBatch.Commands[jumpBatch.Commands.Count - 1].HasJump);

        uint jumpEventIdentifier = 0;
        int firstSendRequested = 0;
        int resolvedBeforeFirstSend = 0;
        for (int index = 0; index < traces.Count; index++)
        {
            InputEdgeTrace trace = traces[index];
            if (trace.Kind != InputEdgeKind.Jump) continue;
            if (trace.Stage == InputEdgeTraceStage.Attached)
                jumpEventIdentifier = trace.EventIdentifier;
            if (trace.Stage == InputEdgeTraceStage.FirstSendRequested)
            {
                firstSendRequested++;
                Assert.AreEqual(jumpTick, trace.InputTick);
            }
            if (trace.Stage == InputEdgeTraceStage.ResolvedBeforeFirstSend)
                resolvedBeforeFirstSend++;
        }

        Assert.AreNotEqual(0u, jumpEventIdentifier);
        Assert.AreEqual(1, firstSendRequested);
        Assert.AreEqual(0, resolvedBeforeFirstSend);

        // 조기 송신이 기존 예약을 now+interval로 밀지 않았으므로 원래 30Hz 경계에서는
        // 다음 정기 재전송이 그대로 한 번 발생해야 합니다.
        _now += 0.014f;
        input.Publish(Sample());
        Assert.AreEqual(batchesBeforeJump + 2, _udp.Sent.Count);
    }

    [Test]
    public void 게스트_Fire_명령은_점프_전용_조기_송신을_사용하지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample());
        int batchesBeforeFire = _udp.Sent.Count;

        _now += 0.02f;
        Assert.AreEqual(1, input.Publish(Sample(fire: true)));
        Assert.AreEqual(batchesBeforeFire, _udp.Sent.Count,
            "Fire까지 제한 없이 조기 송신 경로에 포함됐다.");

        _now += 0.014f;
        input.Publish(Sample());
        Assert.AreEqual(batchesBeforeFire + 1, _udp.Sent.Count);
        PlayerInputBatchRequest regularBatch =
            (PlayerInputBatchRequest)_udp.Sent[_udp.Sent.Count - 1];
        bool containsFire = false;
        for (int index = 0; index < regularBatch.Commands.Count; index++)
            containsFire |= regularBatch.Commands[index].HasFire;
        Assert.IsTrue(containsFire);
    }

    [Test]
    public void 게스트_점프의_첫_batch_포함은_재전송해도_한번만_기록한다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        List<InputEdgeTrace> traces = new List<InputEdgeTrace>();
        bool firstSendObservedAfterApiInvocation = false;
        input.EdgeTraced += trace =>
        {
            traces.Add(trace);
            if (trace.Stage == InputEdgeTraceStage.FirstSendRequested)
                firstSendObservedAfterApiInvocation = _udp.Sent.Count > 0;
        };

        input.Publish(Sample(jump: true));
        Assert.AreEqual(1, _udp.Sent.Count,
            "조기 송신과 정기 송신 경계가 겹친 Publish에서 같은 batch를 두 번 보냈다.");
        _now += 0.04f;
        input.Publish(Sample());

        int firstSendRequested = 0;
        for (int index = 0; index < traces.Count; index++)
        {
            InputEdgeTrace trace = traces[index];
            if (trace.Kind != InputEdgeKind.Jump ||
                trace.Stage != InputEdgeTraceStage.FirstSendRequested)
            {
                continue;
            }

            firstSendRequested++;
            Assert.AreEqual(PressedInputButtons.Jump, trace.PressedButtons);
            Assert.GreaterOrEqual(trace.FirstSendRequestedAt, trace.CommandCreatedAt);
        }

        Assert.AreEqual(1, firstSendRequested,
            "같은 불변 명령의 재전송을 새 첫 송신으로 다시 집계했다.");
        Assert.IsTrue(firstSendObservedAfterApiInvocation,
            "상세 진단 구독자가 실제 SendAsync 호출보다 먼저 실행됐다.");
    }

    [Test]
    public void 게스트_송신_API가_동기_실패하면_첫_송신으로_표시하지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        List<InputEdgeTrace> traces = new List<InputEdgeTrace>();
        input.EdgeTraced += trace => traces.Add(trace);
        _udp.SendException = new InvalidOperationException("synchronous send failure");
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
            "입력 batch 전송 실패: phase=invoke.*firstTick=.*lastTick=.*count=.*"));

        // 실제 SendAsync 호출 경계에서 예외가 발생한 명령을 송신 완료처럼 표시하지 않는
        // 과정입니다. 이후 확정되면 ResolvedBeforeFirstSend로 원인이 연결돼야 합니다.
        input.Publish(Sample(jump: true));
        uint jumpTick = input.LastRecordedTick;
        input.MarkResolved(jumpTick);

        int firstSendRequested = 0;
        int resolvedBeforeFirstSend = 0;
        for (int index = 0; index < traces.Count; index++)
        {
            if (traces[index].Stage == InputEdgeTraceStage.FirstSendRequested)
                firstSendRequested++;
            if (traces[index].Stage == InputEdgeTraceStage.ResolvedBeforeFirstSend)
                resolvedBeforeFirstSend++;
        }

        Assert.AreEqual(1, input.Diagnostics.InputSendFailures);
        Assert.AreEqual(0, _udp.Sent.Count);
        Assert.AreEqual(0, firstSendRequested);
        Assert.AreEqual(1, resolvedBeforeFirstSend);
    }

    [Test]
    public void 게스트_진단_구독자_예외는_정상_송신을_invoke_실패로_바꾸지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        int resolvedBeforeFirstSend = 0;
        input.EdgeTraced += trace =>
        {
            if (trace.Stage == InputEdgeTraceStage.FirstSendRequested)
                throw new InvalidOperationException("diagnostic subscriber failure");
            if (trace.Stage == InputEdgeTraceStage.ResolvedBeforeFirstSend)
                resolvedBeforeFirstSend++;
        };
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(
            "입력 edge 진단 실패: stage=FirstSendRequested.*inputTick=.*"));

        // UDP 호출은 정상 반환하고 외부 진단 구독자만 실패하는 조건입니다. 구독 예외를
        // SendAsync의 phase=invoke 실패로 세지 않고 최초 송신 메모리 상태는 유지해야 합니다.
        Assert.DoesNotThrow(() => input.Publish(Sample(jump: true)));
        uint jumpTick = input.LastRecordedTick;
        input.MarkResolved(jumpTick);

        Assert.AreEqual(1, _udp.Sent.Count);
        Assert.AreEqual(1, input.Diagnostics.InputBatchesSent);
        Assert.AreEqual(0, input.Diagnostics.InputSendFailures);
        Assert.AreEqual(0, resolvedBeforeFirstSend,
            "정상 반환된 송신 명령이 첫 송신 전 확정으로 잘못 분류됐다.");
    }

    [Test]
    public void 게스트_점프_trace는_ACK_상한_전후_tick과_제한_이유를_남긴다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        List<InputEdgeTrace> traces = new List<InputEdgeTrace>();
        input.EdgeTraced += trace => traces.Add(trace);

        input.MarkResolved(1005u);
        _now += 100f;
        input.Publish(Sample(jump: true));

        InputEdgeTrace attached = default;
        bool found = false;
        for (int index = 0; index < traces.Count; index++)
        {
            if (traces[index].Kind != InputEdgeKind.Jump ||
                traces[index].Stage != InputEdgeTraceStage.Attached)
            {
                continue;
            }

            attached = traces[index];
            found = true;
            break;
        }

        Assert.IsTrue(found);
        Assert.AreEqual(1005u, attached.LastResolvedTickAtCreation);
        Assert.Greater(attached.DesiredTickBeforeClamp, attached.AssignedTickAfterClamp);
        Assert.AreEqual(
            1005u + PlayerInputStream.MaximumResolvedTickLead,
            attached.AssignedTickAfterClamp);
        Assert.AreEqual(
            GuestInputTickClampReason.MaximumResolvedLead,
            attached.ClampReason);
    }

    /// <summary>
    /// 이미 보낸 명령을 다시 싣는 것은 낭비가 아니라 유실 대비입니다. 호스트는 tick
    /// 하나당 한 명령만 처리하므로 중복이 추가 이동을 만들지 않습니다.
    /// </summary>
    [Test]
    public void 확정_전_명령을_다시_싣는다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample());
        PlayerInputBatchRequest first = (PlayerInputBatchRequest)_udp.Sent[0];

        _now += 0.04f;
        input.Publish(Sample());
        PlayerInputBatchRequest second = (PlayerInputBatchRequest)_udp.Sent[1];

        Assert.GreaterOrEqual(second.Commands.Count, 2);
        Assert.AreEqual(first.Commands[0].InputTick, second.Commands[0].InputTick,
            "재전송된 명령의 tick이 바뀌었다.");
    }

    [Test]
    public void 한_batch에_최대_8개만_싣는다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        // 0.02초(=1.2 tick)씩 올립니다. 0.04초로 올리면 첫 확정(2003) 전의
        // 선행 상한(ConstrainGuestTick, baseline+12)에 다섯 번째 publish에서 벌써 닿아,
        // 이후는 전부 같은 tick이 돼 중복 거부되고 6개밖에 쌓이지 않습니다.
        // 상한은 의도된 동작이므로 단정을 느슨하게 바꾸지 않고,
        // 상한 안에서 8개를 채울 수 있는 간격을 씁니다.
        for (int i = 0; i < 20; i++)
        {
            input.Publish(Sample());
            _now += 0.02f;
        }

        PlayerInputBatchRequest latest = (PlayerInputBatchRequest)_udp.Sent[_udp.Sent.Count - 1];
        Assert.AreEqual(HostAuthorityProtocol.MaximumCommandsPerBatch, latest.Commands.Count);
    }

    /// <summary>
    /// 호스트가 잠깐 밀리거나 시계 응답이 유실돼 로컬 추정 tick만 멀리 앞서더라도,
    /// 미래 입력이 호스트 버퍼를 가득 채워 이후 조작까지 영구 거절되면 안 됩니다.
    /// </summary>
    [Test]
    public void 게스트_입력_tick은_최근_확정보다_12틱_이상_앞서지_않는다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.MarkResolved(1005u);
        _now += 100f;
        input.Publish(Sample(jump: true));

        Assert.AreEqual(
            1005u + PlayerInputStream.MaximumResolvedTickLead,
            input.LastRecordedTick);
        Assert.GreaterOrEqual(_session.Diagnostics.InputTicksClamped, 1);
        Assert.IsTrue(input.TryGetCommand(input.LastRecordedTick, out PlayerInputCommand command));
        Assert.IsTrue(command.HasJump, "tick 제한 중 점프 edge를 잃었다.");
    }

    [Test]
    public void 첫_스냅샷_전에도_게스트_입력은_시작_tick_앞_12틱으로_제한된다()
    {
        BeginSimulation(World, 1000u);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        _now += 100f;
        input.Publish(Sample());

        Assert.AreEqual(
            1000u + PlayerInputStream.MaximumResolvedTickLead,
            input.LastRecordedTick);
        Assert.GreaterOrEqual(_session.Diagnostics.InputTicksClamped, 1);
    }

    /// <summary>
    /// 0이 아닌 shotId를 발사가 아닌 명령에 실으면 호스트가 같은 발사를 두 번
    /// 처리할 수 있습니다.
    /// </summary>
    [Test]
    public void shotId는_Fire_edge에만_붙는다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample(fire: true));
        PlayerInputBatchRequest fired = (PlayerInputBatchRequest)_udp.Sent[0];
        PlayerInputCommand fireCommand = fired.Commands[fired.Commands.Count - 1];
        Assert.IsTrue(fireCommand.HasFire);
        Assert.AreNotEqual(0u, fireCommand.ShotIdentifier);

        _now += 0.04f;
        input.Publish(Sample());
        PlayerInputBatchRequest idle = (PlayerInputBatchRequest)_udp.Sent[1];
        PlayerInputCommand idleCommand = idle.Commands[idle.Commands.Count - 1];
        Assert.IsFalse(idleCommand.HasFire);
        Assert.AreEqual(0u, idleCommand.ShotIdentifier);
    }

    /// <summary>
    /// 표준안: history는 송신 직후가 아니라 호스트의 확정 tick 이후에 지웁니다.
    /// </summary>
    [Test]
    public void history는_확정_tick_이후에만_지운다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        List<uint> ticks = new List<uint>();
        for (int i = 0; i < 5; i++)
        {
            input.Publish(Sample());
            ticks.Add(input.LastRecordedTick);
            _now += 0.04f;
        }

        IReadOnlyList<PlayerInputCommand> beforeResolve = input.GetUnresolvedCommands();
        Assert.GreaterOrEqual(beforeResolve.Count, 5, "송신했다고 history를 지웠다.");
        uint resolvedTick = beforeResolve[beforeResolve.Count - 3].InputTick;
        uint firstRemainingTick = beforeResolve[beforeResolve.Count - 2].InputTick;

        input.MarkResolved(resolvedTick);

        Assert.AreEqual(2, input.UnresolvedCount);
        Assert.IsFalse(input.TryGetCommand(resolvedTick, out _), "확정된 tick이 남아 있다.");
        Assert.IsTrue(input.TryGetCommand(firstRemainingTick, out _), "확정되지 않은 tick을 지웠다.");
    }

    /// <summary>
    /// 늦게 도착한 오래된 스냅샷이 이미 지운 명령을 되살리면 history가 영영 줄지
    /// 않습니다.
    /// </summary>
    [Test]
    public void 확정_tick은_뒤로_가지_않는다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        for (int i = 0; i < 5; i++)
        {
            input.Publish(Sample());
            _now += 0.04f;
        }

        uint resolved = input.LastRecordedTick;
        input.MarkResolved(resolved);
        int remaining = input.UnresolvedCount;

        input.MarkResolved(resolved - 3);

        Assert.AreEqual(remaining, input.UnresolvedCount);
        Assert.AreEqual(resolved, input.LastResolvedInputTick);
    }

    /// <summary>
    /// 새 월드에서 1부터 다시 시작하면 이전 월드의 늦은 확정 결과와 번호가 겹칩니다.
    /// </summary>
    [Test]
    public void 새_월드에서_history는_비우되_shotId는_잇는다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        input.Publish(Sample());
        uint lastShot = input.NextShotIdentifier();

        _tcp.Receive(Context(NextWorld));

        Assert.AreEqual(0, input.UnresolvedCount);
        Assert.Greater(input.NextShotIdentifier(), lastShot);
    }

    [Test]
    public void 연결이_끊기면_보내지_않는다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);

        _udp.State = NetworkConnectionState.Disconnected;
        input.Publish(Sample());

        Assert.AreEqual(0, _udp.Sent.Count);
    }

    // ================================================================== 스냅샷

    /// <summary>
    /// 표준안: unknown UDP가 Spawn을 만들지 않습니다. Entity 등장의 근거는 TCP입니다.
    /// </summary>
    [Test]
    public void 모르는_Entity를_UDP만으로_등장시키지_않는다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);

        _udp.Receive(Snapshot(World, 2000u, Record(3u, positionX: 5f)));

        Assert.IsFalse(snapshots.TryGetRemote(3u, out _));
        Assert.GreaterOrEqual(_session.Diagnostics.UnknownEntityRecords, 1);
    }

    [Test]
    public void 다른_세대의_스냅샷은_통째로_버린다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        snapshots.RegisterEntity(3u);

        _udp.Receive(Snapshot(World, 2000u, Record(3u, positionX: 5f)));
        _udp.Receive(Snapshot(NextWorld, 9999u, Record(3u, positionX: 99f)));

        snapshots.TryGetRemote(3u, out HostSnapshotBuffer buffer);
        Assert.AreEqual(5f, buffer.Latest.State.Position.x, 0.0001f);
        Assert.GreaterOrEqual(_session.Diagnostics.SnapshotsDroppedWrongEpoch, 1);
    }

    /// <summary>
    /// 스냅샷은 부분으로 쪼개져 옵니다. 패킷 하나를 통째로 판단하면 이번 부분에만
    /// 들어 있던 Entity가 영영 갱신되지 않습니다 — 기존 3004 경로와 결정적으로 다른
    /// 지점입니다.
    /// </summary>
    [Test]
    public void 최신성은_Entity별로_판단한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        snapshots.RegisterEntity(3u);
        snapshots.RegisterEntity(4u);

        _udp.Receive(Snapshot(World, 2000u, Record(3u, positionX: 5f)));

        // 4번만 담긴 부분이 더 높은 tick으로 도착합니다.
        _udp.Receive(Snapshot(World, 2001u, Record(4u, positionX: 1f)));

        // 3번은 그대로 남아 있어야 하고, 이후 3번의 갱신도 받아야 합니다.
        snapshots.TryGetRemote(3u, out HostSnapshotBuffer third);
        Assert.AreEqual(5f, third.Latest.State.Position.x, 0.0001f);

        _udp.Receive(Snapshot(World, 2002u, Record(3u, positionX: 9f)));
        Assert.AreEqual(9f, third.Latest.State.Position.x, 0.0001f);
    }

    [Test]
    public void 오래된_hostTick의_레코드는_버린다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        snapshots.RegisterEntity(3u);

        _udp.Receive(Snapshot(World, 2000u, Record(3u, positionX: 5f)));
        _udp.Receive(Snapshot(World, 1999u, Record(3u, positionX: 77f)));

        snapshots.TryGetRemote(3u, out HostSnapshotBuffer buffer);
        Assert.AreEqual(5f, buffer.Latest.State.Position.x, 0.0001f);
        Assert.GreaterOrEqual(_session.Diagnostics.RecordsDroppedStale, 1);
    }

    /// <summary>
    /// 확정 상태의 <c>lastResolvedInputTick</c>이 입력 history를 지우는 유일한
    /// 근거입니다.
    /// </summary>
    [Test]
    public void 확정_상태가_입력_history를_지운다()
    {
        BeginSimulation(World);
        using PlayerInputStream input = new PlayerInputStream(_udp, _session, () => _now);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, input, () => _now);
        snapshots.RegisterEntity(2u);

        input.Publish(Sample());
        uint recorded = input.LastRecordedTick;
        Assert.AreEqual(1, input.UnresolvedCount);

        _udp.Receive(Snapshot(World, 2000u, Record(2u, resolvedTick: recorded)));

        Assert.AreEqual(0, input.UnresolvedCount);
        Assert.AreEqual(recorded, input.LastResolvedInputTick);
    }

    [Test]
    public void 내_확정_상태는_이벤트로_한_번만_발행된다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        snapshots.RegisterEntity(2u);

        int confirmations = 0;
        snapshots.LocalStateConfirmed += _ => confirmations++;

        _udp.Receive(Snapshot(World, 2000u, Record(2u, positionX: 3f)));
        _udp.Receive(Snapshot(World, 1999u, Record(2u, positionX: 99f)));

        Assert.AreEqual(1, confirmations, "오래된 상태로 재조정을 한 번 더 시켰다.");
        Assert.IsTrue(snapshots.TryGetLocalConfirmed(out HostCharacterSnapshot local));
        Assert.AreEqual(3f, local.State.Position.x, 0.0001f);
    }

    /// <summary>
    /// 둘을 합쳐 두면 재조정에서 넉백이 조작 입력으로 되살아납니다.
    /// </summary>
    [Test]
    public void 모터_속도와_외력_속도는_분리되어_들어온다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        snapshots.RegisterEntity(4u);

        HostCharacterStateRecord split = new HostCharacterStateRecord(4u, 1u, 0u,
            0f, 0f, 0f, 0f,
            3f, 0f, 0f,
            10f, 0f, 0f,
            HostCharacterFlags.Grounded, HostMovementMode.Normal, 5000,
            0u, 0u, 0u, 0u, 0, 0u, 0u, 0u, 0u);

        _udp.Receive(Snapshot(World, 2000u, split));

        snapshots.TryGetRemote(4u, out HostSnapshotBuffer buffer);
        HostCharacterState state = buffer.Latest.State;

        Assert.AreEqual(3f, state.MotorVelocity.x, 0.0001f);
        Assert.AreEqual(10f, state.ExternalVelocity.x, 0.0001f);
        Assert.AreEqual(13f, state.TotalVelocity.x, 0.0001f);
        Assert.AreEqual(0.5f, state.MoveSpeedRate, 0.0001f, "5000 basis point가 0.5가 아니다.");
    }

    [Test]
    public void 새_월드에서_모든_상태를_비운다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        snapshots.RegisterEntity(2u);
        snapshots.RegisterEntity(3u);
        _udp.Receive(Snapshot(World, 2000u, Record(2u), Record(3u)));

        _tcp.Receive(Context(NextWorld));

        Assert.AreEqual(0, snapshots.Remotes.Count);
        Assert.IsFalse(snapshots.TryGetLocalConfirmed(out _));
        Assert.IsFalse(snapshots.IsKnown(3u));
    }

    // ================================================================== 트랜잭션

    [Test]
    public void Spawn이_스냅샷_서비스에_Entity를_등록한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        List<ConfirmedSpawn> spawns = new List<ConfirmedSpawn>();
        events.Spawned += spawn => spawns.Add(spawn);

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Spawn, WorldChangePayloads.WriteSpawn(
                new SpawnChange(3u, HostEntityKind.Player, 1u, 1u,
                    1f, 2f, 3f, 0f, 0f, 0f, 1f, 0u, 0)))));

        Assert.AreEqual(1, spawns.Count);
        Assert.AreEqual(3u, spawns[0].EntityIdentifier);
        Assert.AreEqual(HostEntityKind.Player, spawns[0].EntityKind);
        Assert.IsTrue(snapshots.IsKnown(3u), "Spawn했는데 UDP 레코드를 받지 않는다.");

        // 이제 UDP 상태가 반영돼야 합니다.
        _udp.Receive(Snapshot(World, 2000u, Record(3u, positionX: 5f)));
        Assert.IsTrue(snapshots.TryGetRemote(3u, out HostSnapshotBuffer buffer));
        Assert.IsTrue(buffer.HasAny);
    }

    [Test]
    public void 내_발사와_남의_발사를_구분한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        List<ConfirmedShot> shots = new List<ConfirmedShot>();
        events.ShotConfirmed += shot => shots.Add(shot);

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Shot, WorldChangePayloads.WriteShot(
                new ShotChange(2u, 42u, 1000u, 7u, HostAttackMode.Hitscan, 0u,
                    1f, 2f, 3f, 10f, 2f, 3f, 3u)))));

        _tcp.Receive(Transaction(World, 2u, 1001u,
            WorldChangePayloads.Create(WorldChangeKind.Shot, WorldChangePayloads.WriteShot(
                new ShotChange(3u, 1u, 1001u, 7u, HostAttackMode.Melee, 0u,
                    0f, 0f, 0f, 0f, 0f, 0f, 0u)))));

        Assert.AreEqual(2, shots.Count);
        Assert.IsTrue(shots[0].IsLocalActor, "내가 쏜 것을 남의 것으로 봤다.");
        Assert.AreEqual(42u, shots[0].ShotIdentifier);
        Assert.IsTrue(shots[0].HasHit);
        Assert.IsFalse(shots[1].IsLocalActor);
    }

    /// <summary>
    /// 표준안이 명시적으로 경고하는 지점입니다. 스냅샷의 위치에는 호스트가 이미 적용한
    /// 넉백이 들어 있으므로, 같은 effect를 트랜잭션으로 한 번 더 더하면 맞을 때마다
    /// 두 배로 날아갑니다.
    /// </summary>
    [Test]
    public void 이미_스냅샷에_반영된_넉백은_다시_더하지_않는다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);
        snapshots.RegisterEntity(2u);

        List<ConfirmedMotionEffect> motions = new List<ConfirmedMotionEffect>();
        events.MotionEffectConfirmed += motion => motions.Add(motion);

        // 아직 스냅샷에 없는 effect 9는 발행돼야 합니다.
        _tcp.Receive(Transaction(World, 1u, 1003u,
            WorldChangePayloads.Create(WorldChangeKind.MotionEffect,
                WorldChangePayloads.WriteMotionEffect(
                    new MotionEffectChange(9u, 2u, 1003u, 5f, 2f, 0f, 1063u, 2u)))));
        Assert.AreEqual(1, motions.Count);
        Assert.IsTrue(motions[0].IsLocalTarget);
        Assert.IsTrue(motions[0].CausesStun);

        // 스냅샷이 lastEffectId 9를 실어 옵니다 — 이미 위치에 녹아 있다는 뜻입니다.
        _udp.Receive(Snapshot(World, 2000u, Record(2u, lastEffectIdentifier: 9u)));

        _tcp.Receive(Transaction(World, 2u, 1004u,
            WorldChangePayloads.Create(WorldChangeKind.MotionEffect,
                WorldChangePayloads.WriteMotionEffect(
                    new MotionEffectChange(9u, 2u, 1003u, 5f, 2f, 0f, 1063u, 2u)))));

        Assert.AreEqual(1, motions.Count, "같은 넉백을 두 번 적용했다.");
        Assert.AreEqual(1, _session.Diagnostics.MotionEffectsAlreadyApplied);

        // 더 새로운 effect는 발행돼야 합니다.
        _tcp.Receive(Transaction(World, 3u, 1005u,
            WorldChangePayloads.Create(WorldChangeKind.MotionEffect,
                WorldChangePayloads.WriteMotionEffect(
                    new MotionEffectChange(10u, 2u, 1005u, -3f, 0f, 0f, 0u, 3u)))));
        Assert.AreEqual(2, motions.Count);
        Assert.AreEqual(-3f, motions[1].DeltaVelocity.x, 0.0001f);
    }

    /// <summary>
    /// TCP라 재전송은 없지만 재접속 직후 밀린 것을 몰아 받을 수 있습니다.
    /// </summary>
    [Test]
    public void 이미_적용한_트랜잭션은_다시_적용하지_않는다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        int shots = 0;
        events.ShotConfirmed += _ => shots++;

        WorldChangeRecord change = WorldChangePayloads.Create(
            WorldChangeKind.Shot, WorldChangePayloads.WriteShot(
                new ShotChange(2u, 42u, 1000u, 7u, HostAttackMode.Melee, 0u,
                    0f, 0f, 0f, 0f, 0f, 0f, 0u)));

        _tcp.Receive(Transaction(World, 5u, 1000u, change));
        _tcp.Receive(Transaction(World, 5u, 1000u, change));
        _tcp.Receive(Transaction(World, 4u, 999u, change));

        Assert.AreEqual(1, shots);
    }

    /// <summary>
    /// 모른다고 트랜잭션 전체를 버리면 같이 실려 온 발사와 넉백까지 사라집니다.
    /// </summary>
    [Test]
    public void 모르는_변경_종류가_섞여도_아는_종류는_처리한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);
        snapshots.RegisterEntity(3u);

        List<ConfirmedDespawn> despawns = new List<ConfirmedDespawn>();
        events.Despawned += despawn => despawns.Add(despawn);

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create((WorldChangeKind)9999, new byte[] { 1, 2, 3 }),
            WorldChangePayloads.Create(WorldChangeKind.Despawn,
                WorldChangePayloads.WriteDespawn(new DespawnChange(3u, 2u, 1)))));

        Assert.AreEqual(1, despawns.Count);
        Assert.IsFalse(snapshots.IsKnown(3u), "Despawn했는데 Entity가 남아 있다.");
    }

    [Test]
    public void 순번이_건너뛰면_진단에_남기되_적용은_한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        List<ConfirmedStatusEffect> statuses = new List<ConfirmedStatusEffect>();
        events.StatusEffectChanged += status => statuses.Add(status);

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.StatusEffect,
                WorldChangePayloads.WriteStatusEffect(
                    new StatusEffectChange(2u, 1u, 5u, 3, 1000u, 1060u, true)))));

        int gaps = _session.Diagnostics.TransactionGaps;

        _tcp.Receive(Transaction(World, 20u, 1010u,
            WorldChangePayloads.Create(WorldChangeKind.StatusEffect,
                WorldChangePayloads.WriteStatusEffect(
                    new StatusEffectChange(2u, 1u, 5u, 3, 1010u, 0u, false)))));

        Assert.AreEqual(gaps + 1, _session.Diagnostics.TransactionGaps);
        Assert.AreEqual(2, statuses.Count);
        Assert.IsFalse(statuses[1].IsActive, "해제가 적용되지 않았다.");
        Assert.IsTrue(statuses[1].IsLocalTarget);
    }

    [Test]
    public void 다른_세대의_트랜잭션은_무시한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        int spawns = 0;
        events.Spawned += _ => spawns++;

        _tcp.Receive(Transaction(NextWorld, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Spawn, WorldChangePayloads.WriteSpawn(
                new SpawnChange(3u, HostEntityKind.Player, 1u, 1u,
                    0f, 0f, 0f, 0f, 0f, 0f, 1f, 0u, 0)))));

        Assert.AreEqual(0, spawns);
    }

    // =========================================================== 라운드·평가

    /// <summary>
    /// PhaseChange가 게임 용어의 사건으로 나오고, phaseEndTick이 남은 초로 환산됩니다.
    /// 시작 tick 1000, 60Hz, 끝 tick 1180이면 3초입니다.
    /// </summary>
    [Test]
    public void PhaseChange가_남은_초와_함께_나온다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        List<ConfirmedPhase> phases = new List<ConfirmedPhase>();
        events.PhaseChanged += phase => phases.Add(phase);

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Phase,
                WorldChangePayloads.WritePhase(new PhaseChange(
                    DrawingSessionPhase.Evaluation, 1, 1180u, 5u)))));

        Assert.AreEqual(1, phases.Count);
        Assert.AreEqual(DrawingSessionPhase.Evaluation, phases[0].Phase);
        Assert.AreEqual(1, phases[0].RoundIndex);
        Assert.AreEqual(5u, phases[0].RuleRevision);
        Assert.AreEqual(3f, phases[0].SecondsRemaining, 0.05f);
        Assert.IsFalse(phases[0].IsFinal);
    }

    /// <summary>
    /// 이미 지난 tick과 시한 없음(0)은 둘 다 0초입니다. 부호를 잘못 다루면 u32 뺄셈이
    /// 감싸 올라가 남은 시간이 49일로 튑니다 — 화면에서는 타이머가 멈춘 것처럼 보입니다.
    /// </summary>
    [Test]
    public void 지난_tick과_시한없음은_0초다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        List<ConfirmedPhase> phases = new List<ConfirmedPhase>();
        events.PhaseChanged += phase => phases.Add(phase);

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Phase,
                WorldChangePayloads.WritePhase(new PhaseChange(
                    DrawingSessionPhase.Drawing, 0, 900u, 0u)))));
        _tcp.Receive(Transaction(World, 2u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Phase,
                WorldChangePayloads.WritePhase(new PhaseChange(
                    DrawingSessionPhase.Waiting, 0, 0u, 0u)))));

        Assert.AreEqual(2, phases.Count);
        Assert.AreEqual(0f, phases[0].SecondsRemaining, 0.0001f);
        Assert.AreEqual(0f, phases[1].SecondsRemaining, 0.0001f);
    }

    /// <summary>
    /// 같은 페이즈가 다시 와도 발행합니다. 여기서 걸러 버리면 재접속한 사람의 타이머가
    /// 갱신되지 않고 멈춥니다 — 중복 정산을 막는 것은 소비자의 몫입니다.
    /// </summary>
    [Test]
    public void 같은_페이즈가_다시_와도_발행한다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        int count = 0;
        events.PhaseChanged += _ => count++;

        for (uint sequence = 1u; sequence <= 3u; sequence++)
            _tcp.Receive(Transaction(World, sequence, 1000u,
                WorldChangePayloads.Create(WorldChangeKind.Phase,
                    WorldChangePayloads.WritePhase(new PhaseChange(
                        DrawingSessionPhase.Evaluation, 1, 1180u, 5u)))));

        Assert.AreEqual(3, count);
    }

    [Test]
    public void 최종_결과_페이즈는_IsFinal이다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        ConfirmedPhase last = default;
        events.PhaseChanged += phase => last = phase;

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Phase,
                WorldChangePayloads.WritePhase(new PhaseChange(
                    DrawingSessionPhase.GameResult, 2, 0u, 5u)))));

        Assert.IsTrue(last.IsFinal);
        Assert.AreEqual(2, last.RoundIndex);
    }

    [Test]
    public void 평가_집계가_평균과_함께_나온다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        List<ConfirmedReview> reviews = new List<ConfirmedReview>();
        events.ReviewConfirmed += review => reviews.Add(review);

        _tcp.Receive(new EvaluationResultNotification(9u, 1, new[]
        {
            new ArtworkEvaluationResult(77u, 22f / 3f, new[] { "좋아요" })
        }));

        Assert.AreEqual(1, reviews.Count);
        Assert.AreEqual(9u, reviews[0].GameLoopId);
        Assert.AreEqual(77u, reviews[0].ArtworkIdentifier);
        Assert.AreEqual(1, reviews[0].CurrentRound);
        Assert.AreEqual(22f / 3f, reviews[0].AverageScore, 0.0001f);
        Assert.AreEqual("좋아요", reviews[0].Comments[0]);
    }

    /// <summary>아무도 평가하지 않은 그림은 0으로 나누지 않고 0점입니다.</summary>
    [Test]
    public void 평가자가_없으면_평균은_0이다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        ConfirmedReview last = default;
        events.ReviewConfirmed += review => last = review;

        _tcp.Receive(new EvaluationResultNotification(9u, 1, new[]
        {
            new ArtworkEvaluationResult(77u, 0f, Array.Empty<string>())
        }));

        Assert.AreEqual(0f, last.AverageScore, 0.0001f);
        Assert.AreEqual(0, last.Comments.Count);
    }

    /// <summary>
    /// 모르는 페이즈 값이 섞여 있어도 같은 트랜잭션의 다른 확정 사실은 살아남아야
    /// 합니다. 예외를 던지면 함께 실려 온 Spawn까지 사라집니다.
    /// </summary>
    [Test]
    public void 모르는_페이즈가_섞여도_같은_트랜잭션의_Spawn은_산다()
    {
        BeginSimulation(World);
        using WorldSnapshotService snapshots =
            new WorldSnapshotService(_udp, _session, null, () => _now);
        using WorldEventService events = new WorldEventService(_tcp, _session, snapshots);

        int phases = 0, spawns = 0;
        events.PhaseChanged += _ => phases++;
        events.Spawned += _ => spawns++;

        _tcp.Receive(Transaction(World, 1u, 1000u,
            WorldChangePayloads.Create(WorldChangeKind.Phase,
                new byte[] { 9, 0, 0, 0, 0, 0, 0, 0, 0, 0 }),
            WorldChangePayloads.Create(WorldChangeKind.Spawn, WorldChangePayloads.WriteSpawn(
                new SpawnChange(3u, HostEntityKind.Player, 1u, 1u,
                    0f, 0f, 0f, 0f, 0f, 0f, 1f, 0u, 0)))));

        Assert.AreEqual(0, phases, "모르는 페이즈를 발행했습니다.");
        Assert.AreEqual(1, spawns, "모르는 페이즈 하나 때문에 Spawn까지 버렸습니다.");
    }

    private sealed class RecordingInputActor : IHostAuthoritativeActor
    {
        public RecordingInputActor(uint entityIdentifier)
        {
            EntityIdentifier = entityIdentifier;
        }

        public uint EntityIdentifier { get; }
        public uint StateRevision => 0;
        public List<HostResolvedInput> Inputs { get; } = new List<HostResolvedInput>();
        public int JumpCount { get; private set; }

        public void Simulate(in HostResolvedInput input, float fixedDeltaTime)
        {
            Inputs.Add(input);
            if (input.Command.JumpPressed) JumpCount++;
        }

        public CharacterMotorState CaptureMotorState() => default;
    }
}
