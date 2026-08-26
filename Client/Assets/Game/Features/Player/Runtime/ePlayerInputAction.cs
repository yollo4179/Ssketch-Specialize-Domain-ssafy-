using System;

/// <summary>
/// 물리 키와 분리된 플레이어 명령입니다.
/// InputActionAsset의 바인딩이 바뀌어도 상태 코드는 이 값만 사용합니다.
/// </summary>
[Flags]
public enum ePlayerInputAction
{
    None = 0,
    Run = 1 << 0,
    Jump = 1 << 1,
    BasicAttack = 1 << 2,
    Interact = 1 << 3,
    Carry = 1 << 4,
    Push = 1 << 5,
    Throw = 1 << 6
}
