using System;
using UnityEngine;

/// <summary>
/// 로컬 방장의 Input System 상태를 host tick 명령으로 변환합니다. Update에서 edge를
/// latch하고, runner보다 이른 FixedUpdate에서 다음 tick 입력을 정확히 하나 제출합니다.
/// </summary>
[DefaultExecutionOrder(-10000)]
[DisallowMultipleComponent]
public sealed class HostLocalInputSource : MonoBehaviour
{
    private PlayerInputReader _inputReader;
    private HostWorldRunner _runner;
    private Transform _cameraTransform;
    private Transform _visualRoot;
    private uint _entityIdentifier;

    private Vector2 _latestMove;
    private bool _sprintHeld;
    private bool _jumpLatched;
    private bool _fireLatched;

    /// <summary>
    /// 발사 순간에 조준 중이었는지입니다.
    /// </summary>
    /// <remarks>
    /// 발사는 Update 에서 래치해 두었다가 FixedUpdate 에서 보내는데, 조준 상태는 보내는
    /// <b>그 시점</b>에 다시 읽고 있었습니다. 그래서 던지자마자 우클릭을 놓으면 Fire 는
    /// 실렸는데 Aiming 은 빠진 입력이 만들어지고, 호스트는 "원거리 무기인데 조준 중이
    /// 아니다"라며 <b>거절</b>합니다.
    ///
    /// 결과는 던진 사람 화면에만 보이고 남에게는 아무 일도 없는 것이었습니다 — 던진
    /// 사람은 로컬로 이미 그렸기 때문에 본인은 눈치채지 못합니다.
    /// </remarks>
    private bool _aimingAtFire;
    private uint _nextShotIdentifier;
    private bool _configured;
    private bool _movementEnabled = true;

    public bool MovementEnabled => _movementEnabled;

    public void Configure(
        PlayerInputReader inputReader,
        HostWorldRunner runner,
        uint entityIdentifier,
        Transform cameraTransform,
        Transform visualRoot)
    {
        _inputReader = inputReader
            ? inputReader
            : throw new ArgumentNullException(nameof(inputReader));
        _runner = runner
            ? runner
            : throw new ArgumentNullException(nameof(runner));
        if (entityIdentifier == 0)
            throw new ArgumentOutOfRangeException(nameof(entityIdentifier));
        _entityIdentifier = entityIdentifier;
        _cameraTransform = cameraTransform
            ? cameraTransform
            : throw new ArgumentNullException(nameof(cameraTransform));
        _visualRoot = visualRoot
            ? visualRoot
            : throw new ArgumentNullException(nameof(visualRoot));
        _configured = true;
    }

    /// <summary>
    /// 이젤처럼 플레이어를 제자리에 묶는 상호작용이 호출합니다. 컴포넌트 자체는 계속
    /// 활성화해 매 host tick에 neutral 입력을 제출하고, 누락 입력 fallback으로 직전 이동이
    /// 두 tick 더 이어지는 일을 막습니다.
    /// </summary>
    public void SetMovementEnabled(bool enabled)
    {
        _movementEnabled = enabled;
        if (!enabled) ClearInput();
    }

    private void Update()
    {
        if (!_configured) return;

        PlayerInputFrame frame = !_movementEnabled || PlayerActionGate.IsIncapacitated
            ? PlayerInputFrame.Empty
            : _inputReader.ReadFrame();

        _latestMove = frame.Move;
        eKeyState sprint = frame.GetState(ePlayerInputAction.Run);
        _sprintHeld = sprint == eKeyState.Down || sprint == eKeyState.Pressing;
        _jumpLatched |= frame.GetState(ePlayerInputAction.Jump) == eKeyState.Down;

        if (frame.GetState(ePlayerInputAction.BasicAttack) == eKeyState.Down)
        {
            _fireLatched = true;
            _aimingAtFire = IsAimingNow();
        }
    }

    /// <summary>지금 조준 중인지입니다.</summary>
    private bool IsAimingNow()
    {
        PlayerCameraController controller =
            _cameraTransform != null ? _cameraTransform.GetComponent<PlayerCameraController>() : null;
        return controller != null && controller.IsAiming;
    }

    private void FixedUpdate()
    {
        if (!_configured || _runner.Simulation == null) return;

        uint inputTick = _runner.Simulation.NextTick;
        Vector2 worldMove = ToWorldMove(_latestMove);
        HostAuthorityObjectReplica equipped = HeldItemUtility.EquippedNetworkReplica;
        bool hasEquippedNetworkWeapon = equipped != null && equipped.IsConfigured;
        HostPressedButtons pressed = HostPressedButtons.None;
        uint shotIdentifier = 0;

        if (_jumpLatched) pressed |= HostPressedButtons.Jump;
        if (_fireLatched && hasEquippedNetworkWeapon)
        {
            pressed |= HostPressedButtons.Fire;
            shotIdentifier = NextShotIdentifier();
        }

        HostInputCommand command = new HostInputCommand(
            inputTick,
            QuantizeAxis(worldMove.x),
            QuantizeAxis(worldMove.y),
            QuantizeYaw(ResolveAimYaw()),
            QuantizePitch(_cameraTransform.eulerAngles.x),
            ResolveHeldButtons(),
            pressed,
            shotIdentifier,
            inputTick,
            hasEquippedNetworkWeapon ? equipped.EntityIdentifier : 0,
            hasEquippedNetworkWeapon ? equipped.Revision : 0);

        HostInputInsertResult result = _runner.SubmitInput(_entityIdentifier, command);
        if (result == HostInputInsertResult.Accepted
            || result == HostInputInsertResult.Duplicate)
        {
            _jumpLatched = false;
            _fireLatched = false;
            _aimingAtFire = false;
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus) ClearInput();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus) ClearInput();
    }

    private Vector2 ToWorldMove(Vector2 input)
    {
        PlayerCameraController cameraController =
            _cameraTransform.GetComponent<PlayerCameraController>();
        Transform basis = cameraController != null && cameraController.IsFreeLookActive
            ? _visualRoot
            : _cameraTransform;

        Vector3 forward = Vector3.ProjectOnPlane(basis.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(basis.right, Vector3.up).normalized;
        Vector3 world = forward * input.y + right * input.x;
        Vector2 horizontal = new Vector2(world.x, world.z);
        return Vector2.ClampMagnitude(horizontal, 1f);
    }

    /// <summary>이 tick에 유지되는 입력 비트입니다.
    ///
    /// 조준 비트를 여기서 실어야 로컬이 호스트일 때도 게스트와 같은 규칙으로
    /// 확정됩니다 — 한쪽에만 넣으면 방장이 호스트인지 아닌지에 따라 자세가 달라집니다.</summary>
    private HostHeldButtons ResolveHeldButtons()
    {
        HostHeldButtons held = HostHeldButtons.None;
        if (_sprintHeld) held |= HostHeldButtons.Sprint;

        // 발사와 함께 보내는 입력이면, 그 순간 조준 중이었다는 사실이 지금 조준 중인지보다
        // 우선합니다. 그러지 않으면 던지고 바로 조준을 푼 발사가 호스트에서 거절됩니다.
        if (IsAimingNow() || (_fireLatched && _aimingAtFire)) held |= HostHeldButtons.Aiming;

        return held;
    }

    private float ResolveAimYaw()
    {
        PlayerCameraController controller =
            _cameraTransform.GetComponent<PlayerCameraController>();
        Transform basis = controller != null && controller.IsFreeLookActive
            ? _visualRoot
            : _cameraTransform;
        Vector3 forward = Vector3.ProjectOnPlane(basis.forward, Vector3.up);
        if (forward.sqrMagnitude <= Mathf.Epsilon)
            return _visualRoot.eulerAngles.y;
        return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
    }

    private uint NextShotIdentifier()
    {
        _nextShotIdentifier = unchecked(_nextShotIdentifier + 1u);
        if (_nextShotIdentifier == 0) _nextShotIdentifier = 1;
        return _nextShotIdentifier;
    }

    private void ClearInput()
    {
        _latestMove = Vector2.zero;
        _sprintHeld = false;
        _jumpLatched = false;
        _fireLatched = false;
        _aimingAtFire = false;
    }

    private static sbyte QuantizeAxis(float value)
    {
        int quantized = Mathf.RoundToInt(Mathf.Clamp(value, -1f, 1f) * 127f);
        return (sbyte)Mathf.Clamp(quantized, -127, 127);
    }

    private static ushort QuantizeYaw(float degrees)
    {
        float normalized = Mathf.Repeat(degrees, 360f);
        return (ushort)Mathf.FloorToInt(normalized * (65536f / 360f));
    }

    private static short QuantizePitch(float degrees)
    {
        float signed = Mathf.DeltaAngle(0f, degrees);
        return (short)Mathf.RoundToInt(Mathf.Clamp(signed, -90f, 90f) * 100f);
    }
}
