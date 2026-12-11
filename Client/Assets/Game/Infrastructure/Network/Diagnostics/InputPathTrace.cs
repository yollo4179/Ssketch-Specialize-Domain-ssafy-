using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

/// <summary>옵션으로 켠 실측에서만 입력의 송신·수신·확정 경계를 별도 파일에 기록합니다.</summary>
internal static class InputPathTrace
{
    private struct Entry
    {
        public string Stage;
        public string Result;
        public string Detail;
        public DateTime Utc;
        public long Timestamp;
        public HostWorldContext World;
        public uint Entity;
        public uint Tick;
        public uint Sequence;
        public byte[] Datagram;
        public IReadOnlyList<PlayerInputCommand> Commands;
        public int Frame;
    }

    private sealed class Recorder
    {
        private readonly BlockingCollection<Entry> _entries = new(8192);
        private readonly Thread _thread;
        private int _dropped;

        public Recorder(StreamWriter writer)
        {
            _thread = new Thread(() => WriteTrace(writer)) { IsBackground = true, Name = "Input path trace" };
            _thread.Start();
            UnityEngine.Application.quitting += Close;
        }

        public void Enqueue(in Entry entry)
        {
            try
            {
                if (!_entries.TryAdd(entry)) Interlocked.Increment(ref _dropped);
            }
            catch (InvalidOperationException)
            {
                // 종료 중인 프로세스의 늦은 소켓 콜백입니다.
            }
        }

        private void Close()
        {
            _entries.CompleteAdding();
            _thread.Join(1000);
        }

        private void WriteTrace(StreamWriter writer)
        {
            try
            {
                using (writer)
                {
                    writer.WriteLine("stage\tutc\tmonotonic\troom\tworld\tauthority\tentity\tseq\tinputTick\tresult\tframe\tdetail");
                    writer.WriteLine(FormattableString.Invariant($"clock\t{DateTime.UtcNow:O}\t{Stopwatch.GetTimestamp()}\t0\t0\t0\t0\t0\t0\t{Stopwatch.Frequency}\t0"));
                    long flushAt = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 4;
                    int lastDropped = 0;
                    while (!_entries.IsCompleted)
                    {
                        if (_entries.TryTake(out Entry entry, 250)) WriteEntry(writer, entry);

                        long now = Stopwatch.GetTimestamp();
                        if (now < flushAt) continue;
                        int dropped = Volatile.Read(ref _dropped);
                        if (dropped != lastDropped)
                        {
                            writer.WriteLine(FormattableString.Invariant($"dropped\t{DateTime.UtcNow:O}\t{now}\t0\t0\t0\t0\t0\t0\t{dropped}\t0"));
                            lastDropped = dropped;
                        }
                        writer.Flush();
                        flushAt = now + Stopwatch.Frequency / 4;
                    }

                    writer.WriteLine(FormattableString.Invariant($"closed\t{DateTime.UtcNow:O}\t{Stopwatch.GetTimestamp()}\t0\t0\t0\t0\t0\t0\t{Volatile.Read(ref _dropped)}\t0"));
                }
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogWarning($"[input-path-trace] Write failed: {exception.Message}");
            }
        }
    }

    private static readonly Recorder Active = Open();
    public static bool Enabled => Active != null;

    public static void Datagram(string stage, byte[] datagram, PacketId expectedPacket)
    {
        if (Active == null || datagram.Length < UdpPacketHeader.Size ||
            (PacketId)BinaryPrimitives.ReadUInt16LittleEndian(datagram.AsSpan(2, 2)) != expectedPacket) return;

        // UdpClient의 송·수신 버퍼는 각 datagram 전용이며 이후 수정되지 않습니다.
        Active.Enqueue(new Entry
        {
            Stage = stage, Datagram = datagram, Utc = DateTime.UtcNow, Timestamp = Stopwatch.GetTimestamp()
        });
    }

    public static void Batch(
        string stage, uint sequence, in HostWorldContext world, uint entity,
        IReadOnlyList<PlayerInputCommand> commands = null, string result = null)
    {
        if (Active == null) return;
        Active.Enqueue(new Entry
        {
            Stage = stage, Result = result, Sequence = sequence, World = world, Entity = entity, Commands = commands,
            Utc = DateTime.UtcNow, Timestamp = Stopwatch.GetTimestamp()
        });
    }

    public static void Tick(
        string stage, in HostWorldContext world, uint entity, uint tick, string result = null,
        long timestamp = 0, int frame = 0, string detail = null)
    {
        if (Active == null) return;
        Active.Enqueue(new Entry
        {
            Stage = stage, World = world, Entity = entity, Tick = tick, Result = result,
            Detail = detail, Frame = frame,
            Utc = DateTime.UtcNow,
            Timestamp = timestamp > 0 ? timestamp : Stopwatch.GetTimestamp()
        });
    }

    private static Recorder Open()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, "-input-path-trace");
        if (index < 0 || index + 1 == arguments.Length) return null;

        try
        {
            FileStream stream = new FileStream(arguments[index + 1], FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            return new Recorder(new StreamWriter(stream, new UTF8Encoding(false), 65536));
        }
        catch (Exception exception)
        {
            UnityEngine.Debug.LogWarning($"[input-path-trace] Unable to open trace: {exception.Message}");
            return null;
        }
    }

    private static void WriteEntry(StreamWriter writer, Entry entry)
    {
        if (entry.Datagram != null)
        {
            ReadOnlySpan<byte> frame = entry.Datagram;
            entry.Sequence = BinaryPrimitives.ReadUInt32LittleEndian(frame.Slice(4, 4));
            ReadOnlySpan<byte> body = frame.Slice(UdpPacketHeader.Size);
            if (body.Length >= HostAuthorityProtocol.InputBatchPrefixBodySize)
            {
                PacketReader reader = new PacketReader(body);
                entry.World = HostAuthorityCodecUtility.ReadWorldContext(ref reader);
                entry.Entity = reader.ReadUInt32();
                int count = reader.ReadUInt8();
                if (count >= 1 && count <= HostAuthorityProtocol.MaximumCommandsPerBatch &&
                    reader.Remaining == count * HostAuthorityProtocol.InputCommandSize)
                {
                    if (BinaryPrimitives.ReadUInt16LittleEndian(frame) != frame.Length)
                        entry.Result = "InvalidDatagramLength";
                    var ticks = new StringBuilder();
                    for (int i = 0; i < count; i++)
                    {
                        if (i > 0) ticks.Append(',');
                        int offset = HostAuthorityProtocol.InputBatchPrefixBodySize +
                                     i * HostAuthorityProtocol.InputCommandSize;
                        ticks.Append(BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(offset)));
                    }
                    WriteRow(writer, entry, ticks.ToString());
                    return;
                }
            }

            entry.Result = "InvalidInputBatchLayout";
            WriteRow(writer, entry, "");
            return;
        }

        if (entry.Commands != null)
        {
            var ticks = new StringBuilder();
            for (int i = 0; i < entry.Commands.Count; i++)
            {
                if (i > 0) ticks.Append(',');
                ticks.Append(entry.Commands[i].InputTick);
            }
            WriteRow(writer, entry, ticks.ToString());
            return;
        }

        WriteRow(writer, entry, entry.Tick.ToString(CultureInfo.InvariantCulture));
    }

    private static void WriteRow(StreamWriter writer, in Entry entry, string ticks) =>
        writer.WriteLine(FormattableString.Invariant(
            $"{entry.Stage}\t{entry.Utc:O}\t{entry.Timestamp}\t{entry.World.RoomIdentifier}\t{entry.World.WorldEpoch}\t{entry.World.AuthorityEpoch}\t{entry.Entity}\t{entry.Sequence}\t{ticks}\t{entry.Result}\t{entry.Frame}\t{entry.Detail}"));
}
