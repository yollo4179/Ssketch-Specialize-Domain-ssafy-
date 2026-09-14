public readonly struct CanvasPoint
{
    public CanvasPoint(float u, float v, ushort pressure = ushort.MaxValue)
    { U = u; V = v; Pressure = pressure; }
    public float U { get; }
    public float V { get; }
    public ushort Pressure { get; }
}

public enum CanvasEditMode : byte { Original, Sabotage, Reinforce }
public enum DrawingSessionPhase : byte { Waiting, Drawing, Chaos, Evaluation, EvaluationResult, GameResult }
public enum DrawingError : ushort
{
    None, InvalidPacket, VersionMismatch, WrongEpoch, NotAuthority, NotOwner,
    UnknownEntity, InvalidTick, RevisionMismatch, DeniedByState, Cooldown,
    OutOfRange, NotAvailable, Expired, ResyncRequired, HostUnavailable, Unsupported,
    Pending, RateLimited,
    Disconnected = 100, Timeout, Cancelled
}
