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

    public static void Dump(string direction, ReadOnlySpan<byte> bytes)
    {
        if (!Enabled) return;

        int printable = Math.Min(bytes.Length, MaximumBytesPerLine);
        StringBuilder builder = new StringBuilder(printable * 3 + 48);
        builder.Append("[Wire] ").Append(direction).Append(' ')
            .Append(bytes.Length).Append(" bytes:");

        for (int i = 0; i < printable; i++)
        {
            builder.Append(i % 8 == 0 ? "  " : " ");
            builder.Append(bytes[i].ToString("X2"));
        }

        if (bytes.Length > printable) builder.Append(" ...");
        Debug.Log(builder.ToString());
    }

    /// <summary>헤더 8바이트를 해석해 사람이 읽을 수 있게 남깁니다.</summary>
    public static void DumpHeader(string direction, PacketEnvelope packet)
    {
        if (!Enabled || packet == null) return;
        Debug.Log($"[Wire] {direction} id={(ushort)packet.PacketId} ({packet.PacketId}) " +
                  $"seq={packet.Sequence} payload={packet.Payload.Length}B");
    }
}
