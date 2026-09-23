#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// [로비 → 방 생성/참가 → 대기실] 흐름을 자동으로 밟아 주는 <b>개발 전용</b> 도구입니다.
/// </summary>
/// <remarks>
/// 이동 동기화를 시험하려면 매번 닉네임을 치고 방을 만들고 들어가야 하는데, 2인 이상을
/// 붙일 때는 그걸 창마다 반복해야 합니다. 이 러너는 <see cref="AppServices"/>의 공개
/// API만 호출해 그 과정을 대신합니다.
///
/// <b>기존 화면 코드를 건드리지 않습니다.</b> <c>MainMenuEntryPoint</c>가 쓰는 것과 정확히
/// 같은 서비스 메서드를 같은 순서로 부를 뿐이라, 이 파일을 지워도 게임은 그대로입니다.
///
/// 씬에 직렬화해 두지 마십시오. 릴리스 빌드에서는 이 클래스가 컴파일되지 않아 "Missing
/// script"가 됩니다. 대신 <see cref="Bootstrap"/>이 실행 시점에 스스로 붙습니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class DevAutoConnectRunner : MonoBehaviour
{
    public enum RoomEntryMode
    {
        /// <summary>방을 새로 만들고 방장이 됩니다.</summary>
        CreateRoom = 0,

        /// <summary>제목이 같은 방을 찾아 들어갑니다. 없으면 실패로 끝냅니다.</summary>
        JoinByTitle = 1,

        /// <summary>목록의 첫 번째 방에 들어갑니다.</summary>
        JoinFirst = 2
    }

    private const string NicknameKey = "SSketch.DevPlaytest.Nickname";
    private const string ModeKey = "SSketch.DevPlaytest.Mode";
    private const string RoomTitleKey = "SSketch.DevPlaytest.RoomTitle";
    private const string EnabledKey = "SSketch.DevPlaytest.Enabled";

    [SerializeField] private string _nickname = "테스터";
    [SerializeField] private RoomEntryMode _mode = RoomEntryMode.CreateRoom;
    [SerializeField] private string _roomTitle = "이동테스트";

    [Tooltip("들어가자마자 준비 완료로 표시합니다. 게스트를 자동으로 붙일 때 씁니다 — "
        + "준비 패드까지 걸어가 밟아야 하는 과정을 건너뜁니다.")]
    [SerializeField] private bool _readyOnEntry;

    [Tooltip("방장일 때, 이 인원이 모두 모이고 게스트가 준비되면 스스로 게임을 시작합니다. "
        + "0 이면 시작하지 않습니다.")]
    [SerializeField, Range(0, 4)] private int _autoStartPlayers;
    [SerializeField, Range(2, 4)] private int _maximumPlayers = 4;

    private CancellationTokenSource _cancellation;

    /// <summary>OnGUI가 GameInstance를 다시 만들지 않도록 흐름 시작 때 잡아 둡니다.</summary>
    private AppServices _services;

    /// <summary>지금 어디까지 진행됐는지입니다. 화면 좌상단에 그대로 표시됩니다.</summary>
    public string Status { get; private set; } = "대기 중";

    public bool IsFailed { get; private set; }

    /// <summary>
    /// 씬을 수정하지 않고 실행 시점에 스스로 붙습니다.
    ///
    /// 에디터에서는 Quick Playtest 창이 남긴 설정을, 빌드에서는 실행 인자를 봅니다.
    /// 둘 다 없으면 아무 일도 하지 않으므로 평소 Play에는 영향이 없습니다.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (!TryReadConfiguration(
                out string nickname, out RoomEntryMode mode, out string roomTitle,
                out bool readyOnEntry, out int autoStartPlayers))
            return;

        GameObject host = new GameObject("@DevAutoConnectRunner");
        DontDestroyOnLoad(host);
        DevAutoConnectRunner runner = host.AddComponent<DevAutoConnectRunner>();
        runner._nickname = nickname;
        runner._mode = mode;
        runner._roomTitle = roomTitle;
        runner._readyOnEntry = readyOnEntry;
        runner._autoStartPlayers = autoStartPlayers;
    }

    private static bool TryReadConfiguration(
        out string nickname, out RoomEntryMode mode, out string roomTitle,
        out bool ready, out int autoStart)
    {
        nickname = "테스터";
        mode = RoomEntryMode.CreateRoom;
        roomTitle = "이동테스트";
        ready = false;
        autoStart = 0;

        // 빌드 인스턴스를 여러 개 띄워 붙일 때 씁니다.
        //   Client.exe -devplaytest -nickname 손님 -room 이동테스트 -join
        string[] arguments = Environment.GetCommandLineArgs();
        bool fromCommandLine = false;
        for (int i = 0; i < arguments.Length; i++)
        {
            switch (arguments[i])
            {
                case "-devplaytest": fromCommandLine = true; break;
                case "-nickname" when i + 1 < arguments.Length: nickname = arguments[++i]; break;
                case "-room" when i + 1 < arguments.Length: roomTitle = arguments[++i]; break;
                case "-join": mode = RoomEntryMode.JoinByTitle; break;
                case "-ready": ready = true; break;
                case "-autostart" when i + 1 < arguments.Length
                    && int.TryParse(arguments[i + 1], out int wanted):
                    autoStart = wanted; i++; break;
                case "-autohost": mode = RoomEntryMode.CreateRoom; break;
            }
        }

        if (fromCommandLine) return true;

#if UNITY_EDITOR
        if (!UnityEditor.EditorPrefs.GetBool(EnabledKey, false)) return false;
        nickname = UnityEditor.EditorPrefs.GetString(NicknameKey, nickname);
        mode = (RoomEntryMode)UnityEditor.EditorPrefs.GetInt(ModeKey, (int)mode);
        roomTitle = UnityEditor.EditorPrefs.GetString(RoomTitleKey, roomTitle);
        return true;
#else
        return false;
#endif
    }

#if UNITY_EDITOR
    /// <summary>Quick Playtest 창이 다음 Play에 쓸 설정을 남깁니다.</summary>
    public static void WriteEditorConfiguration(
        bool enabled, string nickname, RoomEntryMode mode, string roomTitle)
    {
        UnityEditor.EditorPrefs.SetBool(EnabledKey, enabled);
        UnityEditor.EditorPrefs.SetString(NicknameKey, nickname);
        UnityEditor.EditorPrefs.SetInt(ModeKey, (int)mode);
        UnityEditor.EditorPrefs.SetString(RoomTitleKey, roomTitle);
    }

    public static bool ReadEditorEnabled() => UnityEditor.EditorPrefs.GetBool(EnabledKey, false);
    public static string ReadEditorNickname() => UnityEditor.EditorPrefs.GetString(NicknameKey, "테스터");
    public static RoomEntryMode ReadEditorMode() =>
        (RoomEntryMode)UnityEditor.EditorPrefs.GetInt(ModeKey, (int)RoomEntryMode.CreateRoom);
    public static string ReadEditorRoomTitle() =>
        UnityEditor.EditorPrefs.GetString(RoomTitleKey, "이동테스트");
#endif

    private void Start()
    {
        _cancellation = new CancellationTokenSource();
        RunAsync(_cancellation.Token);
    }

    private void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnWaitingRoomLoaded;
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
    }

    private async void RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            AppServices services = GameInstance.Instance.Services;
            _services = services;
            if (services == null)
            {
                Fail("GameInstance가 초기화되지 않았습니다. StartScene에서 실행하세요.");
                return;
            }

            TimeSpan timeout = services.ProjectConfig.RequestTimeout;

            Report("서버에 연결 중...");
            await services.Login.ConnectAsync(cancellationToken);

            Report($"로그인 중... ({_nickname})");
            LoginResult login = await services.Login.LoginAsync(_nickname, timeout, cancellationToken);
            if (!login.IsSuccess)
            {
                Fail($"로그인 거절: {login.Result} {login.Message}");
                return;
            }

            bool entered = _mode == RoomEntryMode.CreateRoom
                ? await CreateRoomAsync(services, timeout, cancellationToken)
                : await JoinRoomAsync(services, timeout, cancellationToken);
            if (!entered) return;

            Report("대기실로 이동합니다.");
            services.SceneFlow.Load(eSceneId.WaitingRoom);

            // 준비 패드를 밟는 대신 같은 요청을 보냅니다. 서버는 게스트 전원이 준비돼야
            // 게임 시작을 받아 주는데, 자동으로 붙인 창에는 패드까지 걸어갈 사람이
            // 없습니다.
            //
            // <b>대기실 씬이 올라온 뒤에 보냅니다.</b> 입장 직후에 보내면 서버가 아직
            // 방 상태를 정리하는 중이라 조용히 무시될 수 있습니다 — 실제로 그렇게
            // InvalidState 로 시작이 막혔습니다.
            if (_readyOnEntry && _mode != RoomEntryMode.CreateRoom)
            {
                await Task.Delay(TimeSpan.FromSeconds(1.5), cancellationToken);
                RoomCommandResult readied =
                    await services.Room.SetReadyAsync(true, timeout, cancellationToken);
                Report(readied.IsSuccess ? "준비 완료" : $"준비 실패: {readied.Result}");
                LogPrinter.Log(LogTag.WaitingRoom,
                    $"[DevAutoConnect] 준비 전송 결과 success={readied.IsSuccess} result={readied.Result}");
            }

            if (_autoStartPlayers > 0 && _mode == RoomEntryMode.CreateRoom)
                await AutoStartAsync(services, timeout, cancellationToken);

            // 대기실 씬에는 캐릭터가 설 자리가 없습니다. 씬 파일을 고치지 않고
            // 실행 시점에만 임시 무대를 세웁니다. 씬 로드가 끝난 다음 프레임에
            // 붙여야 카메라와 UI가 먼저 자리를 잡습니다.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnWaitingRoomLoaded;
        }
        catch (OperationCanceledException)
        {
            // Play 모드 종료. 정상 경로입니다.
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
            Fail($"자동 접속 실패: {exception.Message}");
        }
    }

    /// <summary>
    /// 인원이 다 모이고 게스트가 모두 준비되면 방장이 스스로 게임을 시작합니다.
    /// </summary>
    /// <remarks>
    /// <b>방장은 빌드 창에 두는 편이 낫습니다.</b> 에디터를 방장으로 두면 창이 포커스를
    /// 잃는 순간 호스트 권위 스냅샷이 끊기고, 서버가 10초 뒤
    /// <c>host_snapshot_stalled</c> 로 판을 끊습니다. 도구로 에디터를 들여다보는 동안
    /// 그 일이 실제로 일어났습니다.
    /// </remarks>
    private async Task AutoStartAsync(
        AppServices services, TimeSpan timeout, CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 120; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            RoomSnapshot room = services.Room.Current;
            if (room != null && room.Players.Count >= _autoStartPlayers)
            {
                bool everyGuestReady = true;
                foreach (RoomPlayer player in room.Players)
                    if (player.Id != room.HostPlayerId && !player.IsReady) everyGuestReady = false;

                if (everyGuestReady)
                {
                    RoomCommandResult started =
                        await services.Room.StartAsync(timeout, cancellationToken);
                    Report(started.IsSuccess ? "게임 시작" : $"시작 실패: {started.Result}");
                    LogPrinter.Log(LogTag.WaitingRoom,
                        $"[DevAutoConnect] 자동 시작 success={started.IsSuccess} result={started.Result}");
                    if (started.IsSuccess) return;
                }
            }

            Report($"인원 대기 중 ({(room == null ? 0 : room.Players.Count)}/{_autoStartPlayers})");
            await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        }

        Fail("자동 시작 시간 초과");
    }

    private void OnWaitingRoomLoaded(
        UnityEngine.SceneManagement.Scene scene,
        UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnWaitingRoomLoaded;
        DevWaitingRoomStage.EnsureBuiltFromProjectAssets();
    }

    private async Task<bool> CreateRoomAsync(
        AppServices services, TimeSpan timeout, CancellationToken cancellationToken)
    {
        Report($"방 생성 중... ({_roomTitle})");
        LobbyResult<ulong> created = await services.Lobby.CreateRoomAsync(
            new CreateRoomCommand((byte)_maximumPlayers, 3, _roomTitle, isPrivate: false),
            timeout, cancellationToken);

        if (!created.IsSuccess)
        {
            Fail($"방 생성 거절: {created.Error}");
            return false;
        }

        Report($"방 {created.Value}의 방장으로 입장했습니다.");
        return true;
    }

    private async Task<bool> JoinRoomAsync(
        AppServices services, TimeSpan timeout, CancellationToken cancellationToken)
    {
        Report("방 목록 조회 중...");
        LobbyResult<IReadOnlyList<RoomSummary>> rooms =
            await services.Lobby.GetRoomsAsync(timeout, cancellationToken);
        if (!rooms.IsSuccess)
        {
            Fail($"방 목록 조회 거절: {rooms.Error}");
            return false;
        }

        RoomSummary target = null;
        for (int i = 0; i < rooms.Value.Count; i++)
        {
            RoomSummary room = rooms.Value[i];
            if (room.IsPrivateRoom) continue;
            if (_mode == RoomEntryMode.JoinByTitle && room.RoomTitle != _roomTitle) continue;
            target = room;
            break;
        }

        if (target == null)
        {
            Fail(_mode == RoomEntryMode.JoinByTitle
                ? $"제목이 '{_roomTitle}'인 공개 방이 없습니다. 방장 쪽을 먼저 띄우세요."
                : "들어갈 공개 방이 없습니다.");
            return false;
        }

        Report($"방 {target.RoomIdentifier} 참가 중...");
        RoomCommandResult joined = await services.Room.JoinAsync(
            target.RoomIdentifier, string.Empty, target.RoomCode, timeout, cancellationToken);
        if (!joined.IsSuccess)
        {
            Fail($"방 참가 거절: {joined.Result}");
            return false;
        }

        Report($"방 {target.RoomIdentifier}에 입장했습니다.");
        return true;
    }

    private void Report(string status)
    {
        Status = status;
        LogPrinter.Log(LogTag.DevPlaytest, $"[DevPlaytest] {status}");
    }

    private void Fail(string status)
    {
        IsFailed = true;
        Status = status;
        LogPrinter.LogError($"[DevPlaytest] {status}");
    }

    /// <summary>
    /// 진행 상황과 이동 동기화 수치를 화면 좌상단에 그립니다. 개발 중 눈으로 확인하기
    /// 위한 것이라 <c>OnGUI</c>로 충분합니다 — UI 시스템을 건드리지 않습니다.
    /// </summary>
    private void OnGUI()
    {
        if (UIFonts.Legacy != null) GUI.skin.font = UIFonts.Legacy;
        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            normal = { textColor = IsFailed ? Color.red : Color.white }
        };

        GUILayout.BeginArea(new Rect(12f, 12f, 520f, 160f));
        GUILayout.Label($"[DevPlaytest] {_nickname} · {_mode}", style);
        GUILayout.Label(Status, style);

        if (_services != null)
        {
            MovementDiagnostics diagnostics = _services.PlayerMovement.Diagnostics;
            GUILayout.Label(
                $"EntityId {_services.PlayerMovement.LocalEntityIdentifier} · " +
                $"원격 {_services.PlayerMovement.Remotes.Count}명", style);
            GUILayout.Label(
                $"송신 {diagnostics.LocalStatesSent} (실패 {diagnostics.LocalSendFailures}) · " +
                $"수신 {diagnostics.SnapshotsApplied} " +
                $"(구형 {diagnostics.SnapshotsDroppedStale} / " +
                $"모르는 Entity {diagnostics.UnknownEntityRecords})", style);
        }

        GUILayout.EndArea();
    }
}
#endif
