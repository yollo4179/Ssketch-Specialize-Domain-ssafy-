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
            _receiveTask = ReceiveLoopAsync(_lifetime.Token);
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
        await _sendLock.WaitAsync(cancellationToken);
        try { await _stream.WriteAsync(frame, cancellationToken); }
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

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        byte[] buffer = new byte[16 * 1024];
        try
        {
            while (!token.IsCancellationRequested)
            {
                int count = await _stream.ReadAsync(buffer, 0, buffer.Length, token);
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
