using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 결투를 구경하는 사람의 자유 시점 카메라입니다.
/// </summary>
/// <remarks>
/// <b>몸은 옮기지 않고 카메라만 가져옵니다.</b> 결투장에 실제로 내려보내면 관전자의
/// 콜라이더가 결투에 끼어들고, 무엇보다 위치는 호스트 권위라 스스로 옮겨도 다음
/// snapshot이 도로 끌고 갑니다(<see cref="HomecomingDirector"/> 머리말과 같은 이유).
/// 카메라는 순전히 보는 쪽 물건이라 마음대로 옮겨도 판정에 영향이 없습니다.
///
/// 쓰는 사람은 둘입니다 — <b>동점이 아니라 애초에 결투에 끼지 않은 사람</b>과
/// <b>장외로 떨어진 탈락자</b>. 둘 다 결투가 끝날 때까지 할 일이 없는데, 그대로 두면
/// 마을에서 혼자 남은 화면을 보거나 떨어진 자리에 갇힌 채 기다리게 됩니다.
///
/// 조작은 흔한 자유 비행 카메라입니다 — WASD 수평 이동, Q/E 고도, 마우스로 시선,
/// Shift로 가속. 결투장 주변을 벗어나지 못하게 반경과 높이를 묶어 둡니다. 안 묶으면
/// 구경하다 지도 밖으로 나가 아무것도 없는 화면을 보게 됩니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class DuelArenaSpectatorCamera : MonoBehaviour
{
    private const string RootName = "DuelArenaSpectatorCamera";

    private Camera _camera;
    private PlayerCameraController _playerCamera;
    private bool _playerCameraWasEnabled;
    private Transform _cameraTransform;
    private Vector3 _arenaCenter;
    private float _maximumRadius;
    private float _minimumHeight;
    private float _maximumHeight;
    private float _yaw;
    private float _pitch;

    /// <summary>지금 관전 중입니까.</summary>
    public static DuelArenaSpectatorCamera Active { get; private set; }

    /// <summary>
    /// 관전을 시작합니다. 이미 관전 중이면 자리만 다시 잡습니다.
    /// </summary>
    /// <param name="arenaCenter">결투장 한가운데입니다. 시선과 이동 제한의 기준입니다.</param>
    /// <param name="radius">무대 반지름입니다. 이 값으로 시작 거리와 이동 한계를 정합니다.</param>
    public static DuelArenaSpectatorCamera Begin(Vector3 arenaCenter, float radius)
    {
        PlayerCameraController playerCamera = PlayerCameraController.Local;
        if (playerCamera == null)
        {
            LogPrinter.LogWarning("[DuelArena] 로컬 카메라가 없어 관전 시점을 켜지 못했습니다.");
            return null;
        }

        DuelArenaSpectatorCamera spectator = Active;
        if (spectator == null)
        {
            spectator = new GameObject(RootName).AddComponent<DuelArenaSpectatorCamera>();
            Active = spectator;
        }

        spectator.Configure(playerCamera, arenaCenter, radius);
        return spectator;
    }

    /// <summary>관전을 끝내고 원래 플레이어 카메라로 돌려줍니다.</summary>
    public static void End()
    {
        if (Active == null) return;

        Active.Restore();
        Destroy(Active.gameObject);
        Active = null;
    }

    private void Configure(PlayerCameraController playerCamera, Vector3 arenaCenter, float radius)
    {
        _playerCamera = playerCamera;
        _camera = playerCamera.GetComponentInChildren<Camera>(true);
        if (_camera == null) _camera = Camera.main;
        if (_camera == null)
        {
            LogPrinter.LogWarning("[DuelArena] 카메라를 찾지 못해 관전 시점을 켜지 못했습니다.");
            return;
        }

        _cameraTransform = _camera.transform;

        // 플레이어 카메라가 계속 돌면 매 프레임 자기 자리로 되돌립니다. 껐다가 관전이
        // 끝날 때 원래 상태로 되돌려 줍니다.
        _playerCameraWasEnabled = _playerCamera.enabled;
        _playerCamera.enabled = false;

        _arenaCenter = arenaCenter;
        float stageRadius = Mathf.Max(4f, radius);
        _maximumRadius = stageRadius * 2.5f;
        _minimumHeight = arenaCenter.y + 1.5f;
        _maximumHeight = arenaCenter.y + stageRadius * 1.6f;

        // 무대 밖 비스듬히 위에서 시작합니다 — 들어오자마자 전체가 보여야 합니다.
        Vector3 start = arenaCenter
            + new Vector3(0f, stageRadius * 0.9f, -stageRadius * 1.4f);
        _cameraTransform.position = start;
        _cameraTransform.rotation = Quaternion.LookRotation(
            (arenaCenter - start).normalized, Vector3.up);

        Vector3 angles = _cameraTransform.eulerAngles;
        _yaw = angles.y;
        _pitch = NormalizePitch(angles.x);

        // 시선을 돌리려면 커서가 잡혀 있어야 합니다.
        PlayerCameraController.SuppressCursorLock = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Restore()
    {
        if (_playerCamera != null) _playerCamera.enabled = _playerCameraWasEnabled;
        if (_playerCamera != null) _playerCamera.SnapToTarget();
    }

    private void OnDestroy()
    {
        if (Active == this) Active = null;
    }

    private void LateUpdate()
    {
        if (_cameraTransform == null) return;

        Look();
        Move();
    }

    private void Look()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 delta = mouse.delta.ReadValue() * 0.06f;
        _yaw += delta.x;
        _pitch = Mathf.Clamp(_pitch - delta.y, -80f, 80f);
        _cameraTransform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
    }

    private void Move()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return;

        Vector3 forward = _cameraTransform.forward;
        Vector3 right = _cameraTransform.right;

        Vector3 direction = Vector3.zero;
        if (keyboard.wKey.isPressed) direction += forward;
        if (keyboard.sKey.isPressed) direction -= forward;
        if (keyboard.dKey.isPressed) direction += right;
        if (keyboard.aKey.isPressed) direction -= right;
        if (keyboard.eKey.isPressed) direction += Vector3.up;
        if (keyboard.qKey.isPressed) direction -= Vector3.up;

        if (direction.sqrMagnitude < 0.0001f) return;

        float speed = keyboard.leftShiftKey.isPressed ? 22f : 9f;
        Vector3 next = _cameraTransform.position
            + direction.normalized * speed * Time.unscaledDeltaTime;

        _cameraTransform.position = Clamp(next);
    }

    /// <summary>
    /// 결투장 주변을 벗어나지 못하게 묶습니다. 수평은 반경으로, 높이는 위아래로 자릅니다.
    /// </summary>
    private Vector3 Clamp(Vector3 position)
    {
        Vector3 flat = position - _arenaCenter;
        flat.y = 0f;
        if (flat.magnitude > _maximumRadius)
        {
            flat = flat.normalized * _maximumRadius;
            position = new Vector3(
                _arenaCenter.x + flat.x, position.y, _arenaCenter.z + flat.z);
        }

        position.y = Mathf.Clamp(position.y, _minimumHeight, _maximumHeight);
        return position;
    }

    private static float NormalizePitch(float pitch) =>
        pitch > 180f ? pitch - 360f : pitch;
}
