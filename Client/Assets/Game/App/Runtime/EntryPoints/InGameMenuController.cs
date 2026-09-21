using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Lives on the scene entry point; UIManager moves its views to the persistent UI root.
[DefaultExecutionOrder(-20000)]
public sealed class InGameMenuController : MonoBehaviour
{
    private const string InstallerResourcePath = "UI_InGameMenuInstaller";

    public static bool OwnsEscape { get; private set; }
    [SerializeField] private UI_InGameMenu _menuPrefab;
    [SerializeField] private UI_Settings _settingsPrefab;
    [SerializeField] private UI_SettingsModal _modalPrefab;
    [SerializeField] private UI_SettingsToast _toastPrefab;
    private readonly List<UIBase> _views = new List<UIBase>();
    private GameInstance _instance;
    private AppServices _services;
    private UI_InGameMenu _menu;
    private UI_Settings _settings;
    private UI_SettingsToast _toast;
    private UI_HostDisconnectedModal _hostDisconnectedModal;
    private Func<bool> _previousEscape;
    private Func<bool> _escape;
    private bool _busy;
    private bool _active;
    private bool _returning;
    private bool _hostDepartureHandled;
    private bool _hostExitInProgress;
    private CursorLockMode _cursorLock;
    private bool _cursorVisible;
    private Coroutine _releaseInputCoroutine;

    public static InGameMenuController Install(Transform parent)
    {
        GameObject prefab = Resources.Load<GameObject>(InstallerResourcePath);
        if (prefab == null)
            throw new InvalidOperationException($"{InstallerResourcePath} 프리팹을 찾지 못했습니다.");

        GameObject installer = Instantiate(prefab, parent);
        installer.name = "InGameMenuInstaller";
        InGameMenuController controller = installer.GetComponent<InGameMenuController>();
        if (controller == null)
            throw new InvalidOperationException($"{InstallerResourcePath}에 InGameMenuController가 없습니다.");
        return controller;
    }

    private void Start()
    {
        _instance = GameInstance.Instance;
        _services = _instance.Services;
        _menu = Create(_menuPrefab);
        _settings = Create(_settingsPrefab);
        UI_SettingsModal modal = Create(_modalPrefab);
        _toast = Create(_toastPrefab);
        _hostDisconnectedModal = UI_HostDisconnectedModal.Create();
        Register(_hostDisconnectedModal);
        _settings.Configure(_services.Settings, _services.UI, modal, _toast);
        _toast.DismissRequested += DismissToast;
        _menu.ResumeRequested += Resume;
        _menu.SettingsRequested += OpenSettings;
        _menu.LeaveRequested += Leave;
        _hostDisconnectedModal.Confirmed += OnHostDisconnectedConfirmed;
        _previousEscape = _instance.EscapeHandler;
        _escape = HandleEscape;
        _instance.EscapeHandler = _escape;
        OwnsEscape = true;
        _services.Room.Exited += OnRoomExited;
        _services.Room.Changed += OnRoomChanged;
        _services.GameLoop.Changed += OnGameLoopChanged;

        // 씬 설치보다 HostLeft 패킷이 먼저 도착한 경우에도 Finished 상태를 놓치지 않습니다.
        GameLoopSnapshot gameLoop = _services.GameLoop.Current;
        if (gameLoop != null && gameLoop.Status == GameLoopClientStatus.Finished &&
            gameLoop.EndReason == GameLoopEndReason.HostLeft &&
            _services.Room.Current != null)
            ShowHostDisconnectedModal();
    }

    private T Create<T>(T prefab) where T : UIBase
    {
        if (prefab == null) throw new InvalidOperationException("인게임 메뉴 프리팹의 UI 참조가 비어 있습니다.");
        T view = Instantiate(prefab);
        _views.Add(view);
        _services.UI.RegisterAll(new List<UIBase> { view });
        return view;
    }

    private void Register(UIBase view)
    {
        if (view == null) throw new ArgumentNullException(nameof(view));
        _views.Add(view);
        _services.UI.RegisterAll(new List<UIBase> { view });
    }

    private bool HandleEscape()
    {
        if (_hostDepartureHandled) return true;
        if (_busy) return true;
        if (_services.UI.TopModal != null || _settings.IsOpen) return false;
        if (_active) { Resume(); return true; }
        // 그림 편집 중 ESC는 PlayerInteractor가 편집 종료로 소비합니다. 여기서 처리 완료를
        // 반환해야 같은 키로 메뉴나 뒤쪽 창까지 함께 열고 닫지 않습니다.
        if (PaintingEasel.AnyPaintingActive) return true;
        // Evaluation and other windows retain their existing ESC behavior.
        if (PlayerActionGate.IsUIBlocking || _services.UI.TopWindow != null ||
            _services.UI.TopPopup != null)
            return _previousEscape?.Invoke() == true;
        _cursorLock = Cursor.lockState;
        _cursorVisible = Cursor.visible;
        _active = true;
        if (_releaseInputCoroutine != null)
        {
            StopCoroutine(_releaseInputCoroutine);
            _releaseInputCoroutine = null;
        }
        PlayerActionGate.IsMenuBlocking = true;
        _services.UI.Open<UI_InGameMenu>();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        return true;
    }

    private void LateUpdate()
    {
        if (!_active && !_hostDepartureHandled) return;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OpenSettings() { if (!_busy) _services.UI.Open<UI_Settings>(); }
    private void DismissToast() => _services.UI.Close<UI_SettingsToast>();
    private void Resume()
    {
        if (_busy || !_active || _settings.IsOpen) return;
        _services.UI.Close<UI_InGameMenu>();
        _active = false;
        // Keep the continue click from becoming a weapon/action input in the same frame.
        _releaseInputCoroutine = StartCoroutine(ReleaseInputNextFrame());
        Cursor.lockState = _cursorLock;
        Cursor.visible = _cursorVisible;
    }

    private IEnumerator ReleaseInputNextFrame()
    {
        yield return null;
        _releaseInputCoroutine = null;
        if (_active) yield break;
        PlayerActionGate.IsMenuBlocking = false;
    }

    private async void Leave()
    {
        if (_busy) return;
        _busy = true;
        _menu.SetBusy(true, "방을 나갑니다…");
        try
        {
            if (_services.Room.Current != null)
            {
                RoomCommandResult result = await _services.Room.LeaveAsync(
                    _services.ProjectConfig.RequestTimeout, destroyCancellationToken);
                if (!result.IsSuccess) throw new InvalidOperationException($"방 퇴장 실패: {result.Result}");
            }
            ReturnToStart();
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            if (this == null) return;
            _busy = false;
            _menu.SetBusy(false, "나가지 못했습니다. 다시 시도해 주세요.");
        }
    }

    private void OnRoomExited(RoomExitedInfo info) =>
        ReturnToStart(_hostDepartureHandled);

    private void OnRoomChanged(RoomSnapshot snapshot, RoomChange change)
    {
        if (_hostDepartureHandled || !IsHostDepartureForGuest(
                snapshot, change, _services.UserSession.PlayerId))
            return;

        ShowHostDisconnectedModal();
    }

    private void OnGameLoopChanged(GameLoopChange change)
    {
        if (_hostDepartureHandled || change == null ||
            change.Kind != GameLoopChangeKind.LoopEnded ||
            change.Snapshot.EndReason != GameLoopEndReason.HostLeft)
            return;

        RoomSnapshot room = _services.Room.Current;
        if (room == null || room.HostPlayerId == _services.UserSession.PlayerId)
            return;

        ShowHostDisconnectedModal();
    }

    private void ShowHostDisconnectedModal()
    {
        if (_hostDepartureHandled) return;

        _hostDepartureHandled = true;
        _busy = true;
        if (_active)
        {
            _services.UI.Close<UI_InGameMenu>();
            _active = false;
        }

        if (_releaseInputCoroutine != null)
        {
            StopCoroutine(_releaseInputCoroutine);
            _releaseInputCoroutine = null;
        }

        PlayerActionGate.IsMenuBlocking = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        _services.UI.Open<UI_HostDisconnectedModal>();
    }

    internal static bool IsHostDepartureForGuest(
        RoomSnapshot snapshot, RoomChange change, ulong localPlayerId)
    {
        // PlayerLeft는 대기실의 정상적인 방장 승계에도 동일하게 발생합니다.
        // 이 경로는 GameLoopEnd보다 RoomLeave가 먼저 도착하는 인게임 패킷 순서만
        // 보완해야 하므로, 실제 Playing 상태에서만 호스트 이탈로 판정합니다.
        if (snapshot == null || snapshot.State != RoomState.Playing ||
            !(change is PlayerLeft playerLeft))
            return false;
        return playerLeft.PlayerId != 0
            && playerLeft.PlayerId == snapshot.HostPlayerId
            && playerLeft.PlayerId != localPlayerId;
    }

    private async void OnHostDisconnectedConfirmed()
    {
        if (_hostExitInProgress || _returning) return;
        _hostExitInProgress = true;
        _hostDisconnectedModal.SetBusy(true);
        try
        {
            if (_services.Room.Current != null)
            {
                RoomCommandResult result = await _services.Room.LeaveAsync(
                    _services.ProjectConfig.RequestTimeout, destroyCancellationToken);
                if (!result.IsSuccess)
                    LogPrinter.LogWarning($"[Room] 호스트 이탈 후 방 퇴장 요청 실패: {result.Result}");
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception exception)
        {
            // 방이 이미 정리됐거나 연결이 끊겨도 시작 화면으로 복귀해야 합니다.
            LogPrinter.LogException(exception);
        }

        if (this != null) ReturnToStart(direct: true);
    }

    private async void ReturnToStart(bool direct = false)
    {
        if (_returning) return;
        _returning = true;
        _busy = true;
        try { await _services.Login.DisconnectAsync(DisconnectReason.UserRequested); }
        catch (Exception exception) { LogPrinter.LogException(exception); }
        finally
        {
            if (this != null)
            {
                if (direct) _services.SceneFlow.LoadDirect(eSceneId.Start);
                else _services.SceneFlow.Load(eSceneId.Start);
            }
        }
    }

    private void OnDestroy()
    {
        if (_services != null)
        {
            _services.Room.Exited -= OnRoomExited;
            _services.Room.Changed -= OnRoomChanged;
            _services.GameLoop.Changed -= OnGameLoopChanged;
        }
        if (_hostDisconnectedModal != null)
            _hostDisconnectedModal.Confirmed -= OnHostDisconnectedConfirmed;
        if (_instance != null && _instance.EscapeHandler == _escape)
        {
            _instance.EscapeHandler = _previousEscape;
            OwnsEscape = false;
        }
        PlayerActionGate.IsMenuBlocking = false;
        foreach (UIBase view in _views)
        {
            if (view == null) continue;
            _services?.UI.Unregister(view);
            Destroy(view.gameObject);
        }
        if (_active) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }
}
