/// <summary>
/// 문에 설치된 잠금장치의 종류입니다. 해제 QTE의 난이도가 여기서 갈립니다.
/// </summary>
public enum eDoorLockKind : byte
{
    /// <summary>잠금장치가 없습니다.</summary>
    None = 0,

    /// <summary>ITM-009 자물쇠 — C등급. QTE 5초.</summary>
    Padlock = 1,

    /// <summary>ITM-009 도어락 — B등급. QTE 3초.</summary>
    Doorlock = 2
}

/// <summary>잠금장치 종류와 QTE 용도를 잇습니다.</summary>
public static class DoorLockKinds
{
    public static eQtePurpose ToQtePurpose(eDoorLockKind kind)
    {
        return kind == eDoorLockKind.Doorlock
            ? eQtePurpose.Doorlock
            : eQtePurpose.Padlock;
    }

    public static string DisplayNameOf(eDoorLockKind kind)
    {
        switch (kind)
        {
            case eDoorLockKind.Padlock: return "자물쇠";
            case eDoorLockKind.Doorlock: return "도어락";
            default: return "잠금장치";
        }
    }
}
