using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>WaitingRoom 화면과 RoomService 명령/알림을 연결합니다.</summary>
[DisallowMultipleComponent]
public sealed class WaitingRoomEntryPoint : MonoBehaviour
{
    [SerializeField] private UI_WaitingRoom _viewPrefab;
    private SceneFlowManager _sceneFlow;
    private RoomService _room;
    private UserSessionManager _session;
    private ProjectConfig _config;
    private UI_WaitingRoom _view;
    private CancellationTokenSource _commandCancellation;

    private void Start()
    {
        AppServices services = GameInstance.Instance.Services;
        _sceneFlow = services.SceneFlow; _room = services.Room;
        _session = services.UserSession; _config = services.ProjectConfig;
        if (_viewPrefab == null)
            throw new InvalidOperationException("WaitingRoomEntryPoint에 UI_WaitingRoom Prefab을 연결해 주세요.");
        _view = Instantiate(_viewPrefab, services.UI.Root.FixedRoot, false);
        _view.CommandRequested += OnCommandRequested;
        _view.LeaveRequested += OnLeaveRequested;
        _view.KickRequested += OnKickRequested;
        _view.SkinChangeRequested += OnSkinChangeRequested;
        _room.Changed += OnRoomChanged;
        _room.GameStarted += OnGameStarted;
        _room.Exited += OnRoomExited;
        Render();
    }

    private void OnDestroy()
    {
        _commandCancellation?.Cancel(); _commandCancellation?.Dispose();
        if (_room != null)
        {
            _room.Changed -= OnRoomChanged; _room.GameStarted -= OnGameStarted;
            _room.Exited -= OnRoomExited;
        }
        if (_view == null) return;
        _view.CommandRequested -= OnCommandRequested;
        _view.LeaveRequested -= OnLeaveRequested;
        _view.KickRequested -= OnKickRequested;
        _view.SkinChangeRequested -= OnSkinChangeRequested;
        Destroy(_view.gameObject);
    }

    private void OnCommandRequested()
    {
        RoomSnapshot room = _room.Current;
        if (room == null || room.State != RoomState.Waiting) return;
        RoomPlayer me = FindLocalPlayer(room);
        RunCommand(room.HostPlayerId == _session.PlayerId
            ? () => _room.StartAsync(_config.RequestTimeout, CommandToken)
            : () => _room.SetReadyAsync(me == null || !me.IsReady,
                _config.RequestTimeout, CommandToken), "대기실 상태를 변경했습니다.");
    }

    private void OnLeaveRequested() => RunCommand(
        () => _room.LeaveAsync(_config.RequestTimeout, CommandToken), "방을 나갑니다.");
    private void OnKickRequested(ulong playerId) => RunCommand(
        () => _room.KickAsync(playerId, _config.RequestTimeout, CommandToken),
        $"플레이어 {playerId} 강퇴를 요청했습니다.");
    private void OnSkinChangeRequested(uint skinId) => RunCommand(
        () => _room.ChangeSkinAsync(skinId, _config.RequestTimeout, CommandToken),
        $"스킨을 {skinId}(으)로 변경했습니다.");
    private CancellationToken CommandToken => _commandCancellation.Token;

    private async void RunCommand(Func<Task<RoomCommandResult>> command, string successMessage)
    {
        if (_commandCancellation != null || _room.Current == null) return;
        _commandCancellation = new CancellationTokenSource(); Render();
        _view.ShowStatus("서버 응답을 기다리는 중입니다...");
        try
        {
            RoomCommandResult result = await command();
            if (_view != null)
                _view.ShowStatus(result.IsSuccess ? successMessage :
                    $"요청에 실패했습니다: {result.Result}", !result.IsSuccess);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            if (_view != null) _view.ShowStatus("요청 처리 중 오류가 발생했습니다.", true);
        }
        finally
        {
            _commandCancellation?.Dispose(); _commandCancellation = null;
            if (_view != null) Render();
        }
    }

    private void OnRoomChanged(RoomSnapshot room, RoomChange change) => Render();
    private void OnGameStarted(GameStartInfo info) => _sceneFlow.Load(eSceneId.InGame);
    private void OnRoomExited(RoomExitedInfo info) => _sceneFlow.Load(eSceneId.Start);
    private void Render() { if (_view != null) _view.Render(_room.Current, _session.PlayerId, _commandCancellation != null); }
    private RoomPlayer FindLocalPlayer(RoomSnapshot room)
    {
        if (room == null) return null;
        for (int i = 0; i < room.Players.Count; i++)
            if (_session.IsMe(room.Players[i].Id)) return room.Players[i];
        return null;
    }
}
