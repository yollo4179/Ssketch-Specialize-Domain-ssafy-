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

    /// <summary>
    /// 억지로 열 때 걸리는 시간(초)입니다 (CHS-018).
    /// 잠금장치가 없으면 0 — 그냥 열립니다.
    /// </summary>
    public static float ForceOpenSecondsFor(eDoorLockKind kind)
    {
        switch (kind)
        {
            case eDoorLockKind.Padlock: return SecurityRules.PadlockForceOpenSeconds;
            case eDoorLockKind.Doorlock: return SecurityRules.DoorlockForceOpenSeconds;
            default: return 0f;
        }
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
