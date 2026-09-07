/// <summary>
/// 그림 한 점의 원장 상태입니다. 와이어의 <c>PaintingChange.state</c>와 값이 같습니다 —
/// 나중에 확정 수신부를 붙일 때 변환표를 두지 않으려고 맞춰 두었습니다.
/// </summary>
public enum ePaintingState : byte
{
    /// <summary>집에 걸려 있습니다.</summary>
    InHome = 0,

    /// <summary>누군가 훔치려고 홀드하는 중입니다(CHS-006, 1초).</summary>
    TheftInProgress = 1,

    /// <summary>누군가 들고 있습니다.</summary>
    Carried = 2,

    /// <summary>바닥에 떨어져 있습니다. 제3자가 주울 수 있습니다(CHS-011).</summary>
    Dropped = 3,

    /// <summary>아침 평가를 위해 동결됐습니다. 더 이상 옮길 수 없습니다.</summary>
    EvaluationLocked = 4
}

/// <summary>
/// 원장에 변경을 요청한 결과입니다. 와이어의 <c>HostResultCode</c> 중 그림 명령에서
/// 실제로 쓰이는 것만 추렸습니다.
/// </summary>
public enum ePaintingCommitResult : byte
{
    Success = 0,

    /// <summary>등록되지 않은 paintingId입니다.</summary>
    UnknownPainting = 6,

    /// <summary>이 행위자가 할 수 있는 명령이 아닙니다(운반자가 아닌데 놓으려는 등).</summary>
    NotOwner = 5,

    /// <summary>지금 상태에서는 허용되지 않습니다(이미 남이 들고 있음, 평가 동결 등).</summary>
    DeniedByState = 9,

    /// <summary>기대한 revision과 달라 경쟁에서 밀렸습니다.</summary>
    RevisionMismatch = 8,

    /// <summary>대상 집·슬롯이 유효하지 않습니다.</summary>
    NotAvailable = 12
}
