using System;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// 물리 키의 프레임 상태를 한곳에서 갱신하는 앱 전역 입력 서비스입니다.
/// 게임 로직은 Keyboard.current를 직접 조회하지 않고 이 서비스를 사용합니다.
/// </summary>
public sealed class InputManager
{
    /// <summary>
    /// Unity Input System의 키 코드를 인덱스로 사용할 수 있도록 확보한 크기입니다.
    /// 현재 키보드 범위를 넘는 값은 None으로 취급합니다.
    /// </summary>
    public const int MaxKeyCount = 128;

    private readonly eKeyState[] _keyStates = new eKeyState[MaxKeyCount];

    /// <summary>
    /// GameInstance.Update에서 프레임마다 한 번, 다른 입력 소비자보다 먼저 호출합니다.
    /// Down은 다음 프레임에 Pressing으로, Up은 다음 프레임에 None으로 전환됩니다.
    /// </summary>
    public void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            for (int index = 0; index < _keyStates.Length; index++)
            {
                bool wasPressed = IsPressed(_keyStates[index]);
                _keyStates[index] = ResolveState(wasPressed, false);
            }

            return;
        }

        foreach (KeyControl keyControl in keyboard.allKeys)
        {
            int index = (int)keyControl.keyCode;
            if (index < 0 || index >= _keyStates.Length)
            {
                continue;
            }

            bool wasPressed = IsPressed(_keyStates[index]);
            _keyStates[index] = ResolveState(
                wasPressed,
                keyControl.isPressed);
        }
    }

    /// <summary>
    /// 물리 키의 현재 프레임 상태를 반환합니다.
    /// </summary>
    public eKeyState GetKeyState(Key key)
    {
        int index = (int)key;
        return index >= 0 && index < _keyStates.Length
            ? _keyStates[index]
            : eKeyState.None;
    }

    /// <summary>
    /// InputAction도 물리 키와 동일한 상태 표현으로 변환합니다.
    /// PlayerInputReader가 키보드·마우스·게임패드를 같은 방식으로 다룰 때 사용합니다.
    /// </summary>
    public eKeyState GetActionState(InputAction action)
    {
        if (action == null)
        {
            throw new ArgumentNullException(nameof(action));
        }

        if (action.WasPressedThisFrame())
        {
            return eKeyState.Down;
        }

        if (action.WasReleasedThisFrame())
        {
            return eKeyState.Up;
        }

        return action.IsPressed()
            ? eKeyState.Pressing
            : eKeyState.None;
    }

    private static eKeyState ResolveState(bool wasPressed, bool isPressed)
    {
        // 이전 틱 → 현재 틱의 진리표
        // false → false: None, false → true: Down
        // true  → true : Pressing, true → false: Up
        if (!wasPressed && isPressed)
        {
            return eKeyState.Down;
        }

        if (wasPressed && isPressed)
        {
            return eKeyState.Pressing;
        }

        if (wasPressed)
        {
            return eKeyState.Up;
        }

        return eKeyState.None;
    }

    private static bool IsPressed(eKeyState state)
    {
        return state == eKeyState.Down || state == eKeyState.Pressing;
    }
}
