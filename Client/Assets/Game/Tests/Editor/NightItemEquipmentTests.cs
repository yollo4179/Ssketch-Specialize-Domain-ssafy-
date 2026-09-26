using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

public sealed class NightItemEquipmentTests
{
    // 카탈로그가 "구현된 것부터 1번" 순서로 재정렬되어, 1~6 은 그대로 통과합니다.
    // 서버도 이 범위에서만 뽑으므로 아래 치환 케이스는 실제로는 일어나지 않습니다 —
    // 서버·클라이언트 카탈로그가 어긋났을 때를 위한 안전장치의 동작을 고정합니다.
    [TestCase(1u, 1u)]
    [TestCase(2u, 2u)]
    [TestCase(3u, 3u)]
    [TestCase(4u, 4u)]
    [TestCase(5u, 5u)]
    [TestCase(6u, 6u)]
    [TestCase(7u, 7u)]   // 전기 충격기 — 2026-09-20 구현되어 그대로 통과
    [TestCase(8u, 1u)]
    [TestCase(11u, 4u)]
    [TestCase(22u, 1u)]  // 함정(미사용)은 구현 범위로 접힘
    public void GrantedItem_ResolvesToImplementedCatalogSlot(uint original, uint expected)
    {
        Assert.AreEqual(expected, NightItemEquipmentBinder.ResolveImplementedItem(original));
    }

    // 전용 무기 스크립트(HitscanGun·PickupStunWeapon·BazookaWeapon)는 삭제됐습니다.
    // 구현된 무기 6종이 전부 CatalogWeapon 하나로 통일되어, 검사 대상도 그것뿐입니다.
    [TestCase(typeof(CatalogWeapon))]
    public void AutomaticGrant_UpdateSubscribesToReplicaAttachedAfterInitialization(Type type)
    {
        var itemObject = new GameObject("TestLateReplica");
        try
        {
            // CatalogWeapon 은 [RequireComponent(Rigidbody, Collider)] 입니다. Collider 는
            // abstract 라 자동으로 붙지 않고, 없으면 AddComponent 가 예외 없이 null 을 돌려줍니다.
            itemObject.AddComponent<BoxCollider>();
            var weapon = itemObject.AddComponent(type);
            Assert.IsNotNull(weapon, "Collider 가 없어 무기를 붙이지 못했습니다.");
            var update = type.GetMethod("Update", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            var replicaField = type.GetField("_networkReplica", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            update.Invoke(weapon, null);
            Assert.IsNull(replicaField.GetValue(weapon));
            var replica = itemObject.AddComponent<HostAuthorityObjectReplica>();
            replica.Configure(4000, new FakeObjects(), new FakeSession(), initialRevision: 1);
            update.Invoke(weapon, null);
            Assert.AreSame(replica, replicaField.GetValue(weapon),
                "E키 입력 없이도 2401 이후 추가된 Replica를 구독해야 합니다.");
            var stateEvent = typeof(HostAuthorityObjectReplica).GetField("StateApplied",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var handlers = ((Delegate)stateEvent.GetValue(replica)).GetInvocationList();
            Assert.IsTrue(System.Array.Exists(handlers, handler => ReferenceEquals(handler.Target, weapon)));
            update.Invoke(weapon, null);
            Assert.AreEqual(handlers.Length, ((Delegate)stateEvent.GetValue(replica)).GetInvocationList().Length,
                "매 프레임 같은 Replica에 중복 구독하지 않아야 합니다.");
        }
        finally { UnityEngine.Object.DestroyImmediate(itemObject); }
    }

    [TestCase(typeof(CatalogWeapon))]
    public void NightEnd_DiscardsHolsteredItemAndDetachesHiddenObject(Type type)
    {
        var socket = new GameObject("TestSocket");
        var itemObject = new GameObject("TestItem");
        try
        {
            itemObject.AddComponent<BoxCollider>();
            var item = (IHeldItem)itemObject.AddComponent(type);
            Assert.IsNotNull(item, "Collider 가 없어 아이템을 붙이지 못했습니다.");
            itemObject.transform.SetParent(socket.transform);
            HeldItemUtility.NotifyPickedUp(item, itemObject);
            HeldItemUtility.Holster();
            item.DiscardForNightEnd();
            Assert.IsFalse(HeldItemUtility.HasItem);
            Assert.IsFalse(itemObject.activeSelf);
            Assert.IsNull(itemObject.transform.parent);
        }
        finally
        {
            HeldItemUtility.Reset();
            UnityEngine.Object.DestroyImmediate(itemObject);
            UnityEngine.Object.DestroyImmediate(socket);
        }
    }

    [Test]
    public async Task NightEnd_WaitsForPendingPickupAndUsesLatestRevisionForDrop()
    {
        var itemObject = new GameObject("TestReplica");
        var objects = new FakeObjects();
        var session = new FakeSession();
        try
        {
            var replica = itemObject.AddComponent<HostAuthorityObjectReplica>();
            replica.Configure(4000, objects, session, initialRevision: 1);
            int presented = 0;
            replica.StateApplied += _ => presented++;
            var pickup = replica.RequestPickupAsync(TimeSpan.FromSeconds(1));
            replica.StopForNightEnd();
            var drop = replica.RequestNightEndDropAsync(TimeSpan.FromSeconds(1));
            Assert.AreEqual(1, objects.Requests.Count);
            objects.Publish(State(HostObjectMode.Equipped, 2, 1));
            Assert.AreEqual(0, presented, "종료 후 늦은 장착 확정은 표시하지 않습니다.");
            Assert.IsFalse(replica.IsHeldByLocalPlayer);
            objects.Pending.SetResult(Response(objects.Requests[0]));
            await pickup;
            await drop;
            Assert.AreEqual(2, objects.Requests.Count);
            Assert.AreEqual(HostObjectAction.DropWeapon, objects.Requests[1].Action);
            Assert.AreEqual(2u, objects.Requests[1].ExpectedObjectRevision);
        }
        finally { UnityEngine.Object.DestroyImmediate(itemObject); }
    }

    [Test]
    public void ExpiredGrant_HostCommitsWorldDropAndRejectsFurtherPickup()
    {
        var itemObject = new GameObject("TestReplica");
        var objects = new FakeObjects();
        var session = new FakeSession();
        using var controller = new HostAuthorityWeaponObjectController(objects, session);
        try
        {
            var replica = itemObject.AddComponent<HostAuthorityObjectReplica>();
            replica.Configure(4000, objects, session, initialRevision: 1);
            controller.Register(replica, replica, 605, 1, 1);
            controller.Expire(4000, 1);
            var drop = new ObjectInteractionRequest(session.World, 1, 1, HostObjectAction.DropWeapon,
                4000, 1, 0, 0, 0, 1);
            objects.Interact(new HostObjectInteractionNotification(drop, 1, 1));
            Assert.AreEqual((byte)HostObjectMode.WorldDynamic, objects.Commit.Changes[0].Payload[13]);
            Assert.AreEqual(HostObjectResultCode.Success, objects.Result.Result);
            var pickup = new ObjectInteractionRequest(session.World, 2, 1, HostObjectAction.PickupWeapon,
                4000, 2, 0, 0, 0, 2);
            objects.Interact(new HostObjectInteractionNotification(pickup, 1, 2));
            Assert.AreEqual(HostObjectResultCode.InvalidState, objects.Result.Result);
            controller.Unregister(4000);
            Assert.IsFalse(controller.TryGet(4000, out _));
        }
        finally { UnityEngine.Object.DestroyImmediate(itemObject); }
    }

    private static ObjectInteractionResponse Response(ObjectInteractionRequest request) =>
        new ObjectInteractionResponse(new HostObjectInteractionResultRequest(request.World,
            request.RequestIdentifier, 1, HostObjectResultCode.Success, 1, request.AttemptIdentifier, 1));

    private static HostObjectChangeRecord State(HostObjectMode mode, uint revision, uint holder)
    {
        // 서버 Pack(1) ObjectStateRecord의 고정 프레임입니다.
        var payload = new byte[86];
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(0), 4000);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(4), revision);
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(8), 605);
        payload[12] = 1;
        payload[13] = (byte)mode;
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(14), holder);
        payload[18] = 1;
        payload[20] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(58), 0x3f800000);
        return new HostObjectChangeRecord(HostObjectChangeKind.ObjectState, 0, payload);
    }

    private sealed class FakeObjects : IHostAuthorityObjectService
    {
        public event Action<HostObjectInteractionNotification> HostInteractionReceived;
        public event Action<ObjectStateCommitNotification> StateCommitted;
        public event Action<ObjectSpawnNotification> ObjectSpawned { add { } remove { } }
        public readonly List<ObjectInteractionRequest> Requests = new();
        public readonly TaskCompletionSource<ObjectInteractionResponse> Pending = new();
        public HostObjectStateCommitRequest Commit;
        public HostObjectInteractionResultRequest Result;
        public void Interact(HostObjectInteractionNotification notification) => HostInteractionReceived?.Invoke(notification);
        public void Publish(HostObjectChangeRecord state) => StateCommitted?.Invoke(
            new ObjectStateCommitNotification(new HostObjectStateCommitRequest(new HostWorldContext(1, 1, 1),
                1, 1, 1, 1, new[] { state })));
        public Task<ObjectInteractionResponse> RequestAsync(ObjectInteractionRequest request, TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Requests.Count == 1 ? Pending.Task : Task.FromResult(Response(request));
        }
        public ValueTask SendHostCommitAsync(HostObjectStateCommitRequest commit, CancellationToken token = default)
        { Commit = commit; StateCommitted?.Invoke(new ObjectStateCommitNotification(commit)); return default; }
        public ValueTask SendHostResultAsync(HostObjectInteractionResultRequest result, CancellationToken token = default)
        { Result = result; return default; }
        public ValueTask SendHostSpawnAsync(HostObjectSpawnRequest spawn, CancellationToken token = default) => default;
        public void Dispose() { }
    }

    private sealed class FakeSession : IHostAuthoritySession
    {
        public HostWorldContext World => new HostWorldContext(1, 1, 1);
        public bool HasWorld => true;
        public uint SelfEntityIdentifier => 1;
        public uint HostPlayerIdentifier => 1;
        public ushort SimulationHz => 60;
        public ushort InputSendHz => 30;
        public ushort SnapshotHz => 30;
        public uint DynamicEntityBase => 1024;
        public byte MaximumPlayers => 6;
        public bool IsSimulating => true;
        public uint StartHostTick => 1;
        public uint RandomSeed => 1;
        public bool HasClock => true;
        public float TickSeconds => 1f / 60f;
        public float RoundTripSeconds => 0;
        public uint EstimatedHostTick => 1;
        public uint NextInputTick => 2;
        public HostAuthorityDiagnostics Diagnostics => null;
        public event Action<HostWorldContext> WorldChanged { add { } remove { } }
        public event Action Started { add { } remove { } }
        public event Action<SimulationEndReason> Ended { add { } remove { } }
        public bool Accepts(in HostWorldContext world) => world.Equals(World);
        public Task MarkReadyAsync(ulong hash, CancellationToken token = default) => Task.CompletedTask;
        public void Tick() { }
        public void Dispose() { }
    }
}
