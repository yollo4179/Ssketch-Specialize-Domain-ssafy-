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
    /// 키 설정을 다시 입힐 때마다 늘어납니다. 안내 문구에 키 이름을 찍는 쪽이 매 프레임
    /// <see cref="GetBindingDisplayString"/>을 부르지 않고, 이 값이 바뀔 때만 다시 읽게
    /// 하려는 것입니다.
    /// </summary>
    public int BindingsVersion { get; private set; }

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
        BindingsVersion++;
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

        // 대표 자리는 여기서 잡습니다. OnEnable은 Configure보다 먼저 지나가므로
        // 그때는 아직 자기가 로컬 플레이어의 읽기기인지 알 수 없습니다.
        if (isActiveAndEnabled)
            Local = this;
    }

    /// <summary>
    /// <see cref="Local"/>은 <b>Configure를 받은</b> 읽기기만 차지합니다.
    ///
    /// 원격 플레이어 캐릭터는 로컬 플레이어와 같은 프리팹을 복제해 만들고, 복제 직후
    /// 이 컴포넌트를 끄거나 지웁니다. 그 사이 Unity는 복제본의 OnEnable/OnDisable을
    /// 그대로 부르므로, 조건 없이 static을 건드리면 복제본이 대표 자리를 빼앗았다가
    /// 비우고 사라집니다. 그러면 로컬 플레이어의 읽기기는 멀쩡한데 <see cref="Local"/>만
    /// null이 되어, 우클릭 조준·시점 전환·무기 버리기가 <b>예외도 로그도 없이</b>
    /// 죽습니다. 복제본은 Configure를 받지 않으므로 _actionMap으로 갈라냅니다.
    /// </summary>
    private void OnEnable()
    {
        if (_actionMap == null)
            return;

        Local = this;
        _actionMap.Enable();
    }

    private void OnDisable()
    {
        if (_actionMap == null)
            return;

        _actionMap.Disable();
        if (ReferenceEquals(Local, this))
            Local = null;
    }

    public bool WasPressedThisFrame(string actionName, bool allowWhileUiBlocking = false) =>
        (allowWhileUiBlocking || !PlayerActionGate.IsUIBlocking) &&
        FindRuntimeAction(actionName)?.WasPressedThisFrame() == true;

    public bool WasReleasedThisFrame(string actionName) =>
        !PlayerActionGate.IsUIBlocking && FindRuntimeAction(actionName)?.WasReleasedThisFrame() == true;

    public bool IsPressed(string actionName) =>
        !PlayerActionGate.IsUIBlocking && FindRuntimeAction(actionName)?.IsPressed() == true;

    /// <summary>
    /// 안내 UI에 표시할 첫 번째 유효 바인딩 이름입니다. 기본 슬롯을 비웠다면 보조 슬롯을
    /// 사용하므로, 화면 안내가 실제로 눌러야 하는 키와 어긋나지 않습니다.
    /// </summary>
    public string GetBindingDisplayString(string actionName)
    {
        InputAction action = FindRuntimeAction(actionName);
        if (action == null) return string.Empty;

        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];
            if (binding.isComposite || binding.isPartOfComposite ||
                string.IsNullOrEmpty(binding.groups) ||
                !binding.groups.Contains("Keyboard&Mouse") ||
                string.IsNullOrEmpty(binding.effectivePath))
                continue;

            return InputControlPath.ToHumanReadableString(
                binding.effectivePath,
                InputControlPath.HumanReadableStringOptions.OmitDevice);
        }

        return string.Empty;
    }

    /// <summary>
    /// 이번 프레임의 이동 벡터와 Down/Pressing/Up 플래그를 한 번만 읽어 반환합니다.
    /// 모든 상태는 같은 스냅샷을 사용하므로 프레임 중간에 입력 결과가 달라지지 않습니다.
    /// </summary>
    public PlayerInputFrame ReadFrame()
    {
        // 아침 평가 카드 같은 전체 화면 UI가 열려 있으면 키보드 입력은 UI만 받습니다.
        // 오프라인·호스트 권위 컨트롤러 어느 쪽에도 이동, 점프, 행동 키가 새지 않도록
        // 중립 프레임을 반환합니다.
        if (PlayerActionGate.IsUIBlocking) return PlayerInputFrame.Empty;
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

        Vector2 move = _move.ReadValue<Vector2>();

        // 속박 함정에 걸리면 <b>이동만</b> 지웁니다. 시선(마우스)과 아이템 사용은 그대로
        // 지나갑니다 — 묶였을 뿐 기절한 것이 아닙니다.
        //
        // 여기서 지우는 이유: ReadFrame 은 오프라인 조작·네트워크 입력·상태 보고가 모두
        // 지나는 한 곳입니다. 각자에서 막으면 한 경로를 빠뜨려 "혼자 할 때는 묶이는데
        // 접속하면 걸어 다니는" 상태가 됩니다.
        // 페이즈 전환 컷신도 같은 자리에서 지웁니다. 화면을 못 보는 3.5초 동안 계속
        // 걸어가면 물에 빠지거나 낭떠러지에서 떨어진 채로 다음 페이즈를 맞습니다.
        if (PlayerActionGate.IsMovementBound || PlayerActionGate.IsCutscenePlaying)
        {
            move = Vector2.zero;
            down &= ~(ePlayerInputAction.Jump | ePlayerInputAction.Run);
            pressing &= ~(ePlayerInputAction.Jump | ePlayerInputAction.Run);
            up &= ~(ePlayerInputAction.Jump | ePlayerInputAction.Run);
        }

        return new PlayerInputFrame(
            move,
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

        // 읽을 Action이 사라진 읽기기가 대표로 남아 있으면, 조준과 시점 전환이 아무
        // 반응도 없는 상태로 머뭅니다. Pool 반납처럼 OnDisable을 거치지 않는 경로가
        // 있으므로 여기서도 자리를 비웁니다. Configure는 마지막에 다시 잡습니다.
        if (ReferenceEquals(Local, this))
            Local = null;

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
            LogPrinter.LogWarning($"저장된 조작 키를 적용하지 못해 기본 키를 사용합니다: {exception.Message}");
        }
        finally
        {
            if (wasEnabled)
                _actionMap.Enable();
            BindingsVersion++;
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
