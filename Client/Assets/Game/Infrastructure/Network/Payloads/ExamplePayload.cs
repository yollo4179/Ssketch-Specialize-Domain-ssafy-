// Server contract order: int32 userId, float64 pos. The total payload size is 12 bytes.
public sealed class ExamplePayload : INetworkMessage
{
    public ExamplePayload(int userId, double pos)
    {
        UserId = userId;
        Pos = pos;
    }

    public int UserId { get; }
    public double Pos { get; }
}
