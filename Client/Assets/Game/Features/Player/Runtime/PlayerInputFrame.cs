using UnityEngine;

/// <summary>
/// 한 프레임에 수집된 플레이어 입력 스냅샷입니다.
/// 상태 머신은 Unity Input System을 직접 조회하지 않고 이 값만 소비합니다.
/// </summary>
public readonly struct PlayerInputFrame
{
    public PlayerInputFrame(
        Vector2 move,
        ePlayerInputAction down,
        ePlayerInputAction pressing,
        ePlayerInputAction up)
    {
        Move = Vector2.ClampMagnitude(move, 1f);
        Down = down;
        Pressing = pressing;
        Up = up;
    }

    public Vector2 Move { get; }
    public ePlayerInputAction Down { get; }
    public ePlayerInputAction Pressing { get; }
    public ePlayerInputAction Up { get; }

    /// <summary>
    /// 요청한 명령이 이번 프레임에 Down, Pressing, Up 중 어떤 상태인지 반환합니다.
    /// </summary>
    public eKeyState GetState(ePlayerInputAction action)
    {
        if ((Down & action) != 0)
        {
            return eKeyState.Down;
        }

        if ((Pressing & action) != 0)
        {
            return eKeyState.Pressing;
        }

        if ((Up & action) != 0)
        {
            return eKeyState.Up;
        }

        return eKeyState.None;
    }
}
