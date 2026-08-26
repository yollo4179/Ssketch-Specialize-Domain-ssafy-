/// <summary>
/// 키 또는 InputAction의 프레임 단위 상태입니다.
/// Down과 Up은 한 프레임만 유지되고, 누르고 있는 동안 Pressing이 유지됩니다.
/// </summary>
public enum eKeyState
{
    None,
    Down,
    Pressing,
    Up
}
