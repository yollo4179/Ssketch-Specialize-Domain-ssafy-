using System;
using System.Text;
using UnityEngine;

/// <summary>
/// 송수신 원시 바이트를 hex로 남기는 통합 디버깅용 토글입니다.
/// 서버와 처음 붙일 때 "누가 틀렸나"를 판정하는 용도이며 평소에는 꺼 둡니다.
/// </summary>
/// <remarks>
/// 켜는 방법: 아무 곳에서나 <c>NetworkWireLog.Enabled = true;</c>.
/// 로그가 프레임을 잡아먹으므로 <see cref="MaximumBytesPerLine"/>까지만 출력합니다.
/// </remarks>
public static class NetworkWireLog
{
    public const int MaximumBytesPerLine = 64;

    public static bool Enabled;

    /// <summary>
    /// payload까지 hex로 남길지 여부입니다. <b>기본은 헤더까지만</b>입니다 —
    /// <c>RoomCreateRequest</c>/<c>RoomJoinRequest</c>의 payload에는 방 비밀번호가 평문 UTF-8로
    /// 들어 있어서, 전체를 찍으면 로그에 비밀번호가 그대로 남습니다
    /// (<c>TCPNetworkStructure.md</c> §12: 비밀번호는 로그에 남기지 않는다,
    /// payload 전체 출력은 opt-in).
    ///
    /// 서버와 바이트를 맞춰볼 때만 잠깐 켜고, 비밀번호가 없는 패킷으로 시험하세요.
    /// </summary>
    public static bool IncludePayload;

    public static void Dump(string direction, ReadOnlySpan<byte> bytes)
    {
        if (!Enabled) return;

        int limit = IncludePayload ? MaximumBytesPerLine : PacketHeader.Size;
        int printable = Math.Min(bytes.Length, limit);
        StringBuilder builder = new StringBuilder(printable * 3 + 48);
        builder.Append("[Wire] ").Append(direction).Append(' ')
            .Append(bytes.Length).Append(" bytes:");

        for (int i = 0; i < printable; i++)
        {
            builder.Append(i % 8 == 0 ? "  " : " ");
            builder.Append(bytes[i].ToString("X2"));
        }

        if (bytes.Length > printable)
        {
            builder.Append(IncludePayload
                ? " ..."
                : $" ... (payload {bytes.Length - printable}B 생략, NetworkWireLog.IncludePayload로 해제)");
        }

        LogPrinter.Log(LogTag.Wire, builder.ToString());
    }

    /// <summary>헤더 8바이트를 해석해 사람이 읽을 수 있게 남깁니다.</summary>
    public static void DumpHeader(string direction, PacketEnvelope packet)
    {
        if (!Enabled || packet == null) return;
        LogPrinter.Log(LogTag.Wire, $"[Wire] {direction} id={(ushort)packet.PacketId} ({packet.PacketId}) " +
                  $"seq={packet.Sequence} payload={packet.Payload.Length}B");
    }
}
