using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

/// <summary>원격 피어가 고정된 UDP datagram 송수신만 담당합니다.</summary>
internal sealed class UdpTransport : INetworkTransport
{
    private const int MaximumUdpDatagramSize = 65507;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _gate = new();
    private UdpClient _client;
    private CancellationTokenSource _lifetime;
    private Task _receiveTask;
    private int _closedRaised;

    public bool IsConnected => _client != null;
    public event Action<byte[]> BytesReceived;
    public event Action<NetworkError> Closed;

    public async Task ConnectAsync(string host, int port, TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_client != null) throw new InvalidOperationException("Transport is already active.");
            _closedRaised = 0;
            _lifetime?.Dispose();
            _lifetime = new CancellationTokenSource();
        }

        try
        {
            Task<IPAddress[]> resolve = Dns.GetHostAddressesAsync(host);
            using CancellationTokenSource timeoutCts = new(timeout);
            using CancellationTokenSource linked =
                CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
            Task cancelled = Task.Delay(Timeout.InfiniteTimeSpan, linked.Token);
            if (await Task.WhenAny(resolve, cancelled) != resolve)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new NetworkException(new NetworkError(
                    NetworkErrorKind.ConnectTimeout, "UDP endpoint resolution timed out."));
            }

            IPAddress[] addresses = await resolve;
            if (addresses.Length == 0)
                throw new SocketException((int)SocketError.HostNotFound);

            UdpClient client = new(addresses[0].AddressFamily);
            client.Connect(new IPEndPoint(addresses[0], port));
            lock (_gate) _client = client;
            _receiveTask = ReceiveLoopAsync(client, _lifetime.Token);
        }
        catch
        {
            CleanupSocket();
            throw;
        }
    }

    public async ValueTask SendAsync(ReadOnlyMemory<byte> frame,
        CancellationToken cancellationToken)
    {
        UdpClient client = _client;
        if (client == null) throw new NetworkDisconnectedException("UDP transport is not active.");
        if (frame.Length > MaximumUdpDatagramSize)
            throw new ProtocolViolationException(
                $"UDP datagram is {frame.Length} bytes; the IPv4 datagram payload limit is {MaximumUdpDatagramSize}.");

        cancellationToken.ThrowIfCancellationRequested();
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            byte[] bytes = frame.ToArray();
            await client.SendAsync(bytes, bytes.Length);
        }
        catch (Exception exception) when (!(exception is OperationCanceledException))
        {
            NetworkError error = new(NetworkErrorKind.SendFailure, "UDP send failed.", exception);
            RaiseClosed(error);
            throw new NetworkException(error);
        }
        finally { _sendLock.Release(); }
    }

    public async Task DisconnectAsync(DisconnectReason reason)
    {
        Task receive;
        lock (_gate)
        {
            if (_client == null) return;
            _lifetime?.Cancel();
            receive = _receiveTask;
            CleanupSocket();
        }
        if (receive != null)
        {
            try { await receive; } catch { /* receive loop normalizes failures */ }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(DisconnectReason.ApplicationQuit);
        _sendLock.Dispose();
        _lifetime?.Dispose();
    }

    private async Task ReceiveLoopAsync(UdpClient client, CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                UdpReceiveResult result = await client.ReceiveAsync();
                if (!token.IsCancellationRequested) BytesReceived?.Invoke(result.Buffer);
            }
        }
        catch (ObjectDisposedException) when (token.IsCancellationRequested) { }
        catch (SocketException) when (token.IsCancellationRequested) { }
        catch (Exception exception)
        {
            RaiseClosed(new NetworkError(NetworkErrorKind.ReceiveFailure,
                "UDP receive failed.", exception));
        }
    }

    private void RaiseClosed(NetworkError error)
    {
        if (Interlocked.Exchange(ref _closedRaised, 1) == 0) Closed?.Invoke(error);
    }

    private void CleanupSocket()
    {
        try { _client?.Close(); } catch { }
        _client = null;
    }
}
