using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

internal abstract class InboundEvent
{
    protected InboundEvent(long generation) => Generation = generation;
    public long Generation { get; }
}
internal sealed class MessageReceivedEvent : InboundEvent
{
    public MessageReceivedEvent(
        long generation,
        PacketEnvelope packet,
        DateTimeOffset receivedAt,
        long receivedTimestamp)
        : base(generation)
    {
        Packet = packet;
        ReceivedAt = receivedAt;
        ReceivedTimestamp = receivedTimestamp;
    }
    public PacketEnvelope Packet { get; }
    public DateTimeOffset ReceivedAt { get; }
    /// <summary>프로세스 단조 시계로 소켓 수신 큐에 들어온 시점을 나타내는 상태입니다.</summary>
    public long ReceivedTimestamp { get; }
}
internal sealed class TransportClosedEvent : InboundEvent
{
    public TransportClosedEvent(long generation, NetworkError error) : base(generation) => Error = error;
    public NetworkError Error { get; }
}

/// <summary>연결 상태 전이를 메인 스레드에서 알리기 위한 제어 이벤트입니다.</summary>
internal sealed class StateChangedEvent : InboundEvent
{
    public StateChangedEvent(long generation, NetworkConnectionState state) : base(generation) => State = state;
    public NetworkConnectionState State { get; }
}

/// <summary>연결 오류를 메인 스레드에서 알리기 위한 제어 이벤트입니다.</summary>
internal sealed class FaultedEvent : InboundEvent
{
    public FaultedEvent(long generation, NetworkError error) : base(generation) => Error = error;
    public NetworkError Error { get; }
}

/// <summary>
/// TCP 통신 처리의 시점을 일관되게 유지하기 위해
/// 통신 메시지를 큐로 관리합니다.
/// </summary>
internal sealed class MainThreadMessageQueue
{
    private readonly ConcurrentQueue<InboundEvent> _queue = new();
    private readonly int _capacity;
    private int _count;
    public MainThreadMessageQueue(int capacity = 4096) => _capacity = capacity;
    public int Count => System.Threading.Volatile.Read(ref _count);
    public bool TryEnqueue(InboundEvent item)
    {
        if (System.Threading.Interlocked.Increment(ref _count) > _capacity)
        {
            System.Threading.Interlocked.Decrement(ref _count);
            return false;
        }
        _queue.Enqueue(item);
        return true;
    }
    /// <summary>
    /// 제어 이벤트(상태 전이·오류·연결 종료)를 <b>상한과 무관하게</b> 넣습니다.
    ///
    /// 상한에 걸려 버려지면 클라이언트가 "끊긴 줄 모르는" 상태가 됩니다. 실제로 큐가 가득
    /// 차는 상황이 곧 연결을 끊어야 하는 상황이라, 그때 종료 통지까지 같이 버리면 복구할
    /// 방법이 없습니다. 제어 이벤트는 연결당 몇 개뿐이라 상한을 넘겨도 안전합니다.
    /// </summary>
    public void EnqueueControl(InboundEvent item)
    {
        System.Threading.Interlocked.Increment(ref _count);
        _queue.Enqueue(item);
    }

    public bool TryDequeue(out InboundEvent item)
    {
        if (!_queue.TryDequeue(out item)) return false;
        System.Threading.Interlocked.Decrement(ref _count);
        return true;
    }

    /// <summary>제거하지 않고 가장 오래 대기한 이벤트를 확인하는 상태입니다.</summary>
    public bool TryPeek(out InboundEvent item) => _queue.TryPeek(out item);

    /// <summary>
    /// 이전 연결에서 남은 <b>수신 메시지만</b> 버립니다. 아직 전달되지 않은 상태 전이·오류
    /// 통지까지 버리면 UI가 "연결 종료"를 영영 못 받습니다.
    /// </summary>
    public void Clear()
    {
        List<InboundEvent> kept = null;
        while (TryDequeue(out InboundEvent item))
        {
            if (item is MessageReceivedEvent) continue;
            (kept ?? (kept = new List<InboundEvent>())).Add(item);
        }

        if (kept == null) return;
        foreach (InboundEvent item in kept) EnqueueControl(item);
    }
}
