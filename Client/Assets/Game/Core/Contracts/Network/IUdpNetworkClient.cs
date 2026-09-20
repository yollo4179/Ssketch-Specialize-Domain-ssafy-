using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>호스트 tick 직전에 처리한 게스트 입력 batch 큐의 결과를 나타내는 상태입니다.</summary>
public readonly struct PlayerInputBatchPumpResult
{
    public PlayerInputBatchPumpResult(
        int processedBatches,
        int remainingBatches,
        double maximumProcessedQueueWaitMilliseconds,
        double oldestRemainingQueueWaitMilliseconds,
        double pumpElapsedMilliseconds,
        bool budgetExhausted)
    {
        ProcessedBatches = processedBatches;
        RemainingBatches = remainingBatches;
        MaximumProcessedQueueWaitMilliseconds = maximumProcessedQueueWaitMilliseconds;
        OldestRemainingQueueWaitMilliseconds = oldestRemainingQueueWaitMilliseconds;
        PumpElapsedMilliseconds = pumpElapsedMilliseconds;
        BudgetExhausted = budgetExhausted;
    }

    /// <summary>이번 호출에서 메인 스레드 구독자까지 전달한 입력 batch 수를 나타내는 상태입니다.</summary>
    public int ProcessedBatches { get; }
    /// <summary>호출 상한 때문에 전용 큐에 남은 입력 batch 수를 나타내는 상태입니다.</summary>
    public int RemainingBatches { get; }
    /// <summary>이번에 처리한 batch 중 수신 큐 대기시간의 최댓값을 나타내는 상태입니다.</summary>
    public double MaximumProcessedQueueWaitMilliseconds { get; }
    /// <summary>큐에 남은 가장 오래된 batch의 현재 대기시간을 나타내는 상태입니다.</summary>
    public double OldestRemainingQueueWaitMilliseconds { get; }
    /// <summary>이번 Pump 호출이 메인 스레드를 사용한 실제 시간을 나타내는 상태입니다.</summary>
    public double PumpElapsedMilliseconds { get; }
    /// <summary>처리량 상한에 도달해 다음 tick으로 넘긴 batch가 있는지를 나타내는 상태입니다.</summary>
    public bool BudgetExhausted { get; }
}

/// <summary>
/// 연결된 UDP 소켓을 통해 메시지를 송수신하는 클라이언트 계약입니다.
/// Connect는 원격 피어를 고정할 뿐, TCP와 같은 handshake나 전달 보장을 의미하지 않습니다.
/// </summary>
public interface IUdpNetworkClient : IAsyncDisposable
{
    NetworkConnectionState State { get; }
    IMessageDispatcher Messages { get; }
    event Action<NetworkConnectionState> StateChanged;
    event Action<NetworkError> Faulted;

    Task ConnectAsync(NetworkEndpoint endpoint,
        CancellationToken cancellationToken = default);
    Task DisconnectAsync(
        DisconnectReason reason = DisconnectReason.UserRequested);
    ValueTask SendAsync<TMessage>(TMessage message,
        CancellationToken cancellationToken = default)
        where TMessage : class, INetworkMessage;
    /// <summary>
    /// 이미 소켓에서 받은 2001 게스트 입력만 메인 스레드 구독자에게 제한적으로 전달합니다.
    /// 일반 UDP 메시지는 건드리지 않으므로 권위 tick 준비 중 월드 상태를 바꾸지 않습니다.
    /// </summary>
    PlayerInputBatchPumpResult PumpPlayerInputBatches(int maxBatchesPerTick = 64);
    void Pump(int maxMessagesPerFrame = 200);
}
