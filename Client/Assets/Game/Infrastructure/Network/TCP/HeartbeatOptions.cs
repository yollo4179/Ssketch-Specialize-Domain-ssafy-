using System;

/// <summary>
/// 연결 유지 확인(heartbeat) 설정입니다.
///
/// <c>TCPNetworkStructure.md</c> §11.1: 클라이언트가 일정 간격으로 heartbeat를 보내고,
/// 지정 시간 동안 응답이 없으면 연결 장애로 판단한다. OS TCP keepalive는 보조 수단일 뿐
/// 빠른 장애 탐지의 유일한 수단으로 쓰지 않는다.
///
/// 이게 없으면 <b>요청을 보내지 않는 동안에는 서버가 죽어도 클라이언트가 모릅니다</b> —
/// 대기실에서 가만히 있는 상태가 정확히 그 상황입니다.
///
/// 시간은 <see cref="System.Diagnostics.Stopwatch"/> 기준 실제 시간이라
/// <c>Time.timeScale</c>의 영향을 받지 않습니다(§11.1).
/// </summary>
public sealed class HeartbeatOptions
{
    /// <summary>5초마다 확인하고 15초 동안 응답이 없으면 장애로 봅니다.</summary>
    public static readonly HeartbeatOptions Default =
        new HeartbeatOptions(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15));

    /// <summary>heartbeat를 보내지 않습니다. 서버가 아직 Ping을 처리하지 못할 때 씁니다.</summary>
    public static readonly HeartbeatOptions Disabled =
        new HeartbeatOptions(TimeSpan.Zero, TimeSpan.Zero);

    public HeartbeatOptions(TimeSpan interval, TimeSpan timeout)
    {
        if (interval < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval));

        if (interval > TimeSpan.Zero)
        {
            // timeout이 간격보다 짧으면, 다음 Ping을 보내기도 전에 이전 Ping이 만료되어
            // 정상 연결도 끊기게 된다.
            if (timeout <= interval)
                throw new ArgumentOutOfRangeException(nameof(timeout),
                    $"timeout({timeout})은 interval({interval})보다 커야 합니다.");
        }

        Interval = interval;
        Timeout = timeout;
    }

    /// <summary>Ping을 보내는 간격입니다. <see cref="TimeSpan.Zero"/>면 heartbeat를 끕니다.</summary>
    public TimeSpan Interval { get; }

    /// <summary>Pong을 기다리는 시간입니다. 넘기면 연결 장애로 판단합니다.</summary>
    public TimeSpan Timeout { get; }

    public bool IsEnabled => Interval > TimeSpan.Zero;
}
