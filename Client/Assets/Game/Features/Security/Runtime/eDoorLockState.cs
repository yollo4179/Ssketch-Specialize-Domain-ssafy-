/// <summary>
/// 문의 상태입니다. 와이어의 <c>DoorChange.state</c>와 대응하되
/// <b>파괴(3 broken)는 쓰지 않습니다.</b>
///
/// 기획 확정 사항이 "해제 방식(자물쇠 / 도어락 / 억지로 열기)에 따라 해제될 뿐,
/// 직접 파괴하는 것은 없다"이므로 부서진 문도, 내구도도 존재하지 않습니다.
/// 그래서 <c>DoorChange.durability</c> 필드는 항상 0으로 두고 읽지 않습니다.
/// </summary>
public enum eDoorLockState : byte
{
    /// <summary>닫혀 있지만 잠기지 않았습니다. 누구나 그냥 열 수 있습니다.</summary>
    Closed = 0,

    /// <summary>열려 있습니다.</summary>
    Open = 1,

    /// <summary>잠겨 있습니다. 해제해야 열 수 있습니다.</summary>
    Locked = 2
}
