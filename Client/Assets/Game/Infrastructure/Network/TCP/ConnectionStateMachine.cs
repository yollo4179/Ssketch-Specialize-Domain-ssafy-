using System;

/// <summary>
/// 네트워크 연결 상태를 관리합니다.
/// </summary>
internal sealed class ConnectionStateMachine
{
    public NetworkConnectionState State { get; private set; } = NetworkConnectionState.Disconnected;
    public event Action<NetworkConnectionState> Changed;

    public void TransitionTo(NetworkConnectionState next)
    {
        if (State == next) return;
        if (!IsAllowed(State, next))
            throw new InvalidOperationException($"Invalid network state transition: {State} -> {next}");
        State = next;
        Changed?.Invoke(next);
    }

    private static bool IsAllowed(NetworkConnectionState from, NetworkConnectionState to)
    {
        if (to == NetworkConnectionState.Faulted) return from != NetworkConnectionState.Disconnected;
        if (from == NetworkConnectionState.Faulted && to == NetworkConnectionState.Disconnected) return true;
        return (from == NetworkConnectionState.Disconnected && to == NetworkConnectionState.Connecting)
            || (from == NetworkConnectionState.Connecting && to == NetworkConnectionState.Connected)
            || (from == NetworkConnectionState.Connecting && to == NetworkConnectionState.Disconnecting)
            || (from == NetworkConnectionState.Connecting && to == NetworkConnectionState.Disconnected)
            || (from == NetworkConnectionState.Connected && to == NetworkConnectionState.Disconnecting)
            || (from == NetworkConnectionState.Disconnecting && to == NetworkConnectionState.Disconnected)
            || (from == NetworkConnectionState.Connected && to == NetworkConnectionState.Reconnecting)
            || (from == NetworkConnectionState.Reconnecting && to == NetworkConnectionState.Connected);
    }
}
