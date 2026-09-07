using System;

public readonly struct CanvasPoint
{
    public CanvasPoint(float u, float v, ushort pressure = ushort.MaxValue)
    { U = u; V = v; Pressure = pressure; }
    public float U { get; }
    public float V { get; }
    public ushort Pressure { get; }
}

public enum CanvasOperation : ushort { Begin = 1, Points = 2, End = 3, Undo = 4 }
public enum CanvasEditMode : byte { Original, Sabotage, Reinforce }
public enum DrawingSessionPhase : byte { Waiting, Drawing, Chaos, Evaluation, RoundResult, GameResult }
public enum DrawingError : ushort
{
    None, InvalidPacket, VersionMismatch, WrongEpoch, NotAuthority, NotOwner,
    UnknownEntity, InvalidTick, RevisionMismatch, DeniedByState, Cooldown,
    OutOfRange, NotAvailable, Expired, ResyncRequired, HostUnavailable, Unsupported,
    Pending, RateLimited,
    Disconnected = 100, Timeout, Cancelled
}

public sealed class CanvasOperationData
{
    public CanvasOperation Kind;
    public uint StrokeId, PointIndex, FinalPointCount, SpraySeed;
    public byte Brush, Palette;
    public float Width;
    public CanvasPoint[] Points = Array.Empty<CanvasPoint>();
    public CanvasOperationData Copy() => new CanvasOperationData {
        Kind = Kind, StrokeId = StrokeId, PointIndex = PointIndex, FinalPointCount = FinalPointCount,
        SpraySeed = SpraySeed, Brush = Brush, Palette = Palette, Width = Width,
        Points = (CanvasPoint[])Points.Clone() };
}
