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

        // ConfigureAwait(false)는 취향이 아니라 <b>교착 방지</b>입니다.
        //
        // Unity 메인 스레드에는 SynchronizationContext가 깔려 있어서, 붙이지 않으면
        // await의 continuation이 메인 스레드 큐에 실립니다. 그 continuation 안에
        // finally의 <c>_sendLock.Release()</c>가 들어 있습니다. 따라서 메인 스레드가
        // 블로킹되는 동안에는 세마포어가 풀리지 않고 <b>다음 send가 그 자리에서
        // 멈춥니다.</b> 소켓 write 자체는 continuation보다 먼저 일어나므로 첫 datagram은
        // 정상적으로 나가고, 두 번째부터 멈춥니다 — "한 번은 되는데 그 다음이 안 된다"는
        // 증상이 여기서 나옵니다.
        //
        // 최신 .NET은 loopback 송신을 동기 완료해 이 경로가 드러나지 않지만, Unity의
        // Mono는 스레드풀을 거치므로 그대로 재현됩니다.
        //
        // 전송은 Unity 객체를 건드리지 않으므로 메인 스레드로 돌아올 이유가 없습니다.
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            byte[] bytes = frame.ToArray();
            await client.SendAsync(bytes, bytes.Length).ConfigureAwait(false);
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
                // ConfigureAwait(false)로 메인 스레드에 묶이지 않게 합니다.
                //
                // 이 루프는 ConnectAsync 안에서 <b>호출 스레드에 인라인으로</b>
                // 시작되므로, 붙이지 않으면 continuation이 Unity 메인 스레드 큐로 갑니다.
                // 그러면 "receive loop는 background thread에서 돌고 결과만
                // MainThreadMessageQueue에 넣는다"는 설계(UDPNetworkStructure.md §5)가
                // 실제로는 지켜지지 않고, 메인 스레드가 멈추면 수신도 함께 멈춥니다.
                UdpReceiveResult result = await client.ReceiveAsync().ConfigureAwait(false);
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
