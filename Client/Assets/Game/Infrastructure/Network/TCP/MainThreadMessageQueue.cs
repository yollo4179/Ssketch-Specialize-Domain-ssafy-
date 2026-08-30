using System;
using System.Collections.Concurrent;

internal abstract class InboundEvent { }
internal sealed class MessageReceivedEvent : InboundEvent
{
    public MessageReceivedEvent(PacketEnvelope packet, DateTimeOffset receivedAt)
    { Packet = packet; ReceivedAt = receivedAt; }
    public PacketEnvelope Packet { get; }
    public DateTimeOffset ReceivedAt { get; }
}
internal sealed class TransportClosedEvent : InboundEvent
{
    public TransportClosedEvent(NetworkError error) => Error = error;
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
    public bool TryDequeue(out InboundEvent item)
    {
        if (!_queue.TryDequeue(out item)) return false;
        System.Threading.Interlocked.Decrement(ref _count);
        return true;
    }
    public void Clear() { while (TryDequeue(out _)) { } }
}
