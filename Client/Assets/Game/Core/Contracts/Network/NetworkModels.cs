using System;

public enum NetworkConnectionState
{
    Disconnected,
    Connecting,
    Connected,
    Disconnecting,
    Reconnecting,
    Faulted,
}

public enum DisconnectReason
{
    UserRequested,
    ApplicationQuit,
    AuthenticationFailed,
    RemoteClosed,
    ProtocolViolation,
    TransportFailure,
}

public enum NetworkErrorKind
{
    DnsFailure,
    ConnectTimeout,
    ConnectionRefused,
    RemoteClosed,
    SendFailure,
    ReceiveFailure,
    ProtocolViolation,
    SerializationFailure,
    RequestTimeout,

    /// <summary>heartbeat(Ping)에 응답이 없어 연결이 끊긴 것으로 판단한 경우입니다.</summary>
    HeartbeatTimeout,
    Cancelled,
}

public sealed class NetworkEndpoint
{
    public NetworkEndpoint(string host, int port, TimeSpan? connectTimeout = null)
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Host must not be empty.", nameof(host));
        if (port < 1 || port > 65535)
            throw new ArgumentOutOfRangeException(nameof(port));

        Host = host;
        Port = port;
        ConnectTimeout = connectTimeout ?? TimeSpan.FromSeconds(5);
        if (ConnectTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(connectTimeout));
    }

    public string Host { get; }
    public int Port { get; }
    public TimeSpan ConnectTimeout { get; }
}

public sealed class NetworkError
{
    public NetworkError(NetworkErrorKind kind, string message, Exception exception = null)
    {
        Kind = kind;
        Message = message ?? string.Empty;
        Exception = exception;
    }

    public NetworkErrorKind Kind { get; }
    public string Message { get; }
    public Exception Exception { get; }
}

public class NetworkException : Exception
{
    public NetworkException(NetworkError error)
        : base(error?.Message, error?.Exception) => Error = error;

    public NetworkError Error { get; }
    public NetworkErrorKind Kind => Error.Kind;
}

public sealed class NetworkDisconnectedException : NetworkException
{
    public NetworkDisconnectedException(string message)
        : base(new NetworkError(NetworkErrorKind.RemoteClosed, message)) { }
}

public sealed class ProtocolViolationException : NetworkException
{
    public ProtocolViolationException(string message)
        : base(new NetworkError(NetworkErrorKind.ProtocolViolation, message)) { }

    public ProtocolViolationException(string message, Exception innerException)
        : base(new NetworkError(NetworkErrorKind.ProtocolViolation, message, innerException)) { }
}
