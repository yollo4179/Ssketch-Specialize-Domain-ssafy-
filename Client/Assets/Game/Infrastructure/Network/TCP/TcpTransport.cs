using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 실질적인 TCP 소켓 통신을 처리합니다.
/// </summary>
internal sealed class TcpTransport : INetworkTransport
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly object _gate = new();
    private TcpClient _client;
    private NetworkStream _stream;
    private CancellationTokenSource _lifetime;
    private Task _receiveTask;
    private int _closedRaised;

    public bool IsConnected => _client?.Connected == true && _stream != null;
    public event Action<byte[]> BytesReceived;
    public event Action<NetworkError> Closed;

    public async Task ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_client != null) throw new InvalidOperationException("Transport is already active.");
            _closedRaised = 0;
            _client = new TcpClient { NoDelay = true };

            // 이전 연결의 CTS를 여기서 정리한다. 여기 도달했다는 것은 DisconnectAsync가
            // 이미 receive task를 await하고 끝냈다는 뜻이라(그렇지 않으면 위에서 예외)
            // 지금 버려도 안전하다. 정리하지 않으면 재연결할 때마다 CTS가 쌓인다.
            _lifetime?.Dispose();
            _lifetime = new CancellationTokenSource();
        }
        try
        {
            Task connect = _client.ConnectAsync(host, port);
            using CancellationTokenSource timeoutCts = new(timeout);
            using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
            Task cancelled = Task.Delay(Timeout.InfiniteTimeSpan, linked.Token);
            if (await Task.WhenAny(connect, cancelled) != connect)
            {
                _client.Close();
                cancellationToken.ThrowIfCancellationRequested();
                throw new NetworkException(new NetworkError(NetworkErrorKind.ConnectTimeout, "TCP connection timed out."));
            }
            await connect;
            _stream = _client.GetStream();

            // 스트림을 인자로 넘긴다. 루프가 필드를 읽으면 CleanupSocket이 _stream을 null로
            // 만드는 순간과 겹쳐 NullReferenceException이 나는데, 아래 catch 절은 그걸 잡지
            // 않으므로 Closed가 발생하지 않은 채 태스크만 죽는다 — 소켓은 끊겼는데
            // 클라이언트는 Connected로 남는 상태가 된다.
            _receiveTask = ReceiveLoopAsync(_stream, _lifetime.Token);
        }
        catch
        {
            CleanupSocket();
            throw;
        }
    }

    public async ValueTask SendAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellationToken)
    {
        if (_stream == null) throw new NetworkDisconnectedException("Transport is not connected.");

        // ConfigureAwait(false)로 Unity SynchronizationContext를 잡지 않습니다. 잡으면
        // finally의 Release()가 메인 스레드 큐에 실려, 메인 스레드가 블로킹된 동안
        // 세마포어가 풀리지 않고 다음 send가 그 자리에서 멈춥니다
        // (<see cref="UdpTransport"/>의 SendAsync에 자세한 설명이 있습니다).
        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try { await _stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false); }
        catch (Exception exception) when (!(exception is OperationCanceledException))
        {
            RaiseClosed(new NetworkError(NetworkErrorKind.SendFailure, "TCP send failed.", exception));
            throw new NetworkException(new NetworkError(NetworkErrorKind.SendFailure, "TCP send failed.", exception));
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
            try { await receive; } catch { /* normalized by receive loop */ }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync(DisconnectReason.ApplicationQuit);
        _sendLock.Dispose();
        _lifetime?.Dispose();
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken token)
    {
        byte[] buffer = new byte[16 * 1024];
        try
        {
            while (!token.IsCancellationRequested)
            {
                // 이 루프도 ConnectAsync에서 인라인으로 시작되므로 메인 스레드에
                // 묶이지 않게 합니다 (UdpTransport의 receive loop와 같은 이유).
                int count = await stream
                    .ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                if (count == 0)
                {
                    RaiseClosed(new NetworkError(NetworkErrorKind.RemoteClosed, "Remote endpoint closed the connection."));
                    return;
                }
                byte[] received = new byte[count];
                Buffer.BlockCopy(buffer, 0, received, 0, count);
                BytesReceived?.Invoke(received);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (token.IsCancellationRequested) { }
        catch (IOException exception)
        {
            RaiseClosed(new NetworkError(NetworkErrorKind.ReceiveFailure, "TCP receive failed.", exception));
        }
        catch (SocketException exception)
        {
            RaiseClosed(new NetworkError(NetworkErrorKind.ReceiveFailure, "TCP receive failed.", exception));
        }
    }

    private void RaiseClosed(NetworkError error)
    {
        if (Interlocked.Exchange(ref _closedRaised, 1) == 0) Closed?.Invoke(error);
    }

    private void CleanupSocket()
    {
        try { _stream?.Close(); } catch { }
        try { _client?.Close(); } catch { }
        _stream = null;
        _client = null;
    }
}
