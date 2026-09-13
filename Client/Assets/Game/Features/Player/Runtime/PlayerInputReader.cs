using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// InputActionAsset의 장치별 입력을 플레이어용 프레임 데이터로 변환합니다.
/// 키보드, 마우스, 게임패드 바인딩이 바뀌어도 상태 로직은 수정하지 않습니다.
/// </summary>
public sealed class PlayerInputReader : MonoBehaviour
{
    public static PlayerInputReader Local { get; private set; }
    private InputManager _inputManager;
    private InputActionAsset _runtimeActions;
    private InputActionMap _actionMap;
    private InputAction _move;
    private InputAction _run;
    private InputAction _jump;
    private InputAction _attack;
    private InputAction _interact;
    private InputAction _carry;
    private InputAction _push;
    private InputAction _throw;
    private SettingsService _settings;

    /// <summary>
    /// InputActionAsset을 플레이어 인스턴스 전용으로 복제하고 필요한 Action을 연결합니다.
    /// </summary>
    public void Configure(
        InputManager inputManager,
        PlayerInputConfig config,
        SettingsService settings = null)
    {
        ReleaseRuntimeActions();

        _inputManager = inputManager
            ?? throw new ArgumentNullException(nameof(inputManager));
        if (config == null)
        {
            throw new ArgumentNullException(nameof(config));
        }

        if (config.Actions == null)
        {
            throw new InvalidOperationException(
                "PlayerInputConfig에 InputActionAsset이 연결되지 않았습니다.");
        }

        _runtimeActions = Instantiate(config.Actions);
        _actionMap = FindActionMap(_runtimeActions, config.ActionMap);
        _settings = settings;
        if (_settings != null)
        {
            _settings.Applied += ApplySavedOverrides;
            ApplySavedOverrides();
        }
        _move = FindAction(_actionMap, config.MoveAction);
        _run = FindAction(_actionMap, config.RunAction);
        _jump = FindAction(_actionMap, config.JumpAction);
        _attack = FindAction(_actionMap, config.AttackAction);
        _interact = FindAction(_actionMap, config.InteractAction);
        _carry = FindAction(_actionMap, config.CarryAction);
        _push = FindAction(_actionMap, config.PushAction);
        _throw = FindAction(_actionMap, config.ThrowAction);
        _actionMap.Enable();
    }

    private void OnEnable()
    {
        Local = this;
        _actionMap?.Enable();
    }

    private void OnDisable()
    {
        _actionMap?.Disable();
        if (ReferenceEquals(Local, this))
            Local = null;
    }

    public bool WasPressedThisFrame(string actionName) =>
        FindRuntimeAction(actionName)?.WasPressedThisFrame() == true;

    public bool WasReleasedThisFrame(string actionName) =>
        FindRuntimeAction(actionName)?.WasReleasedThisFrame() == true;

    public bool IsPressed(string actionName) =>
        FindRuntimeAction(actionName)?.IsPressed() == true;

    /// <summary>
    /// 이번 프레임의 이동 벡터와 Down/Pressing/Up 플래그를 한 번만 읽어 반환합니다.
    /// 모든 상태는 같은 스냅샷을 사용하므로 프레임 중간에 입력 결과가 달라지지 않습니다.
    /// </summary>
    public PlayerInputFrame ReadFrame()
    {
        if (_actionMap == null)
        {
            throw new InvalidOperationException(
                "PlayerInputReader가 설정되지 않았습니다.");
        }

        ePlayerInputAction down = ePlayerInputAction.None;
        ePlayerInputAction pressing = ePlayerInputAction.None;
        ePlayerInputAction up = ePlayerInputAction.None;

        AddState(
            ePlayerInputAction.Run,
            _inputManager.GetActionState(_run),
            ref down,
            ref pressing,
            ref up);
        AddState(
            ePlayerInputAction.Jump,
            _inputManager.GetActionState(_jump),
            ref down,
            ref pressing,
            ref up);
        AddState(
            ePlayerInputAction.BasicAttack,
            _inputManager.GetActionState(_attack),
            ref down,
            ref pressing,
            ref up);
        AddState(
            ePlayerInputAction.Interact,
            _inputManager.GetActionState(_interact),
            ref down,
            ref pressing,
            ref up);
        AddState(
            ePlayerInputAction.Carry,
            _inputManager.GetActionState(_carry),
            ref down,
            ref pressing,
            ref up);
        AddState(
            ePlayerInputAction.Push,
            _inputManager.GetActionState(_push),
            ref down,
            ref pressing,
            ref up);
        AddState(
            ePlayerInputAction.Throw,
            _inputManager.GetActionState(_throw),
            ref down,
            ref pressing,
            ref up);

        return new PlayerInputFrame(
            _move.ReadValue<Vector2>(),
            down,
            pressing,
            up);
    }

    private void OnDestroy()
    {
        ReleaseRuntimeActions();
    }

    /// <summary>
    /// Pool에서 같은 플레이어를 다시 대여해 Configure할 때 이전 InputAction 복제본을 정리합니다.
    /// 이전 복제본을 남기면 재대여할 때마다 활성 ActionMap이 누적될 수 있습니다.
    /// </summary>
    private void ReleaseRuntimeActions()
    {
        if (_settings != null)
            _settings.Applied -= ApplySavedOverrides;
        _settings = null;
        _actionMap?.Disable();

        if (_runtimeActions != null)
        {
            Destroy(_runtimeActions);
        }

        _runtimeActions = null;
        _actionMap = null;
        _move = null;
        _run = null;
        _jump = null;
        _attack = null;
        _interact = null;
        _carry = null;
        _push = null;
        _throw = null;
    }

    private void ApplySavedOverrides()
    {
        if (_runtimeActions == null || _settings == null)
            return;
        bool wasEnabled = _actionMap.enabled;
        if (wasEnabled)
            _actionMap.Disable();
        try
        {
            _runtimeActions.RemoveAllBindingOverrides();
            string json = _settings.Saved.inputOverrides;
            if (!string.IsNullOrWhiteSpace(json))
                _runtimeActions.LoadBindingOverridesFromJson(json);
        }
        catch (Exception exception)
        {
            _runtimeActions.RemoveAllBindingOverrides();
            Debug.LogWarning($"저장된 조작 키를 적용하지 못해 기본 키를 사용합니다: {exception.Message}");
        }
        finally
        {
            if (wasEnabled)
                _actionMap.Enable();
        }
    }

    private InputAction FindRuntimeAction(string actionName) =>
        _actionMap?.FindAction(actionName, false);

    private static InputActionMap FindActionMap(
        InputActionAsset actions,
        string actionMapName)
    {
        return actions.FindActionMap(actionMapName, true);
    }

    private static InputAction FindAction(
        InputActionMap actionMap,
        string actionName)
    {
        return actionMap.FindAction(actionName, true);
    }

    private static void AddState(
        ePlayerInputAction action,
        eKeyState state,
        ref ePlayerInputAction down,
        ref ePlayerInputAction pressing,
        ref ePlayerInputAction up)
    {
        switch (state)
        {
            case eKeyState.Down:
                down |= action;
                break;
            case eKeyState.Pressing:
                pressing |= action;
                break;
            case eKeyState.Up:
                up |= action;
                break;
        }
    }
}
