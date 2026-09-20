using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 로컬 플레이어가 영역 안에 있는 동안 대기방 준비 상태를 유지합니다.
/// Trigger 이벤트 순서에 의존하지 않고 매 Update에서 실제 Collider 겹침을 확인합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class ReadyPad : PadBase
{
    private static readonly InteractionPromptHint[] StartPromptHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.E, "게임 시작")
    };

    [SerializeField] private Renderer[] _statusRenderers = Array.Empty<Renderer>();
    [SerializeField] private Color _idleColor = new Color(.95f, .55f, .12f, 1f);
    [SerializeField] private Color _busyColor = new Color(.35f, .75f, 1f, 1f);
    [SerializeField] private Color _readyColor = new Color(.2f, 1f, .45f, 1f);
    [SerializeField] private Color _errorColor = new Color(1f, .2f, .18f, 1f);
    [SerializeField] private bool _logOverlapDiagnostics = true;

    private Func<bool, CancellationToken, Task<RoomCommandResult>> _setReady;
    private Func<bool> _canSetReady;
    private Func<bool> _requestGameStart;
    private Func<Key, eKeyState> _getKeyState;
    private UI_InteractionPrompt _promptUI;
    private bool _isStartPad;
    private bool _desiredReady;
    private bool _appliedReady;
    private bool _isOverlapping;
    private bool _overlapInitialized;
    private bool _requestRunning;
    private bool _configured;

    public bool ContainsLocalPlayer => _overlapInitialized && _isOverlapping;

    /// <summary>
    /// 씬이 알고 있는 로컬 플레이어와 기존 RoomService 명령을 연결합니다.
    /// ReadyPad 프리팹만 단독으로 열어도 예외를 내지 않도록 런타임 의존성은 여기서 받습니다.
    /// </summary>
    public void Configure(
        Transform localPlayer,
        Func<bool, CancellationToken, Task<RoomCommandResult>> setReady,
        Func<bool> canSetReady,
        bool initialReady)
    {
        if (localPlayer == null) throw new ArgumentNullException(nameof(localPlayer));
        if (_isStartPad) _promptUI?.ClearHints(this);
        _isStartPad = false;
        _setReady = setReady ?? throw new ArgumentNullException(nameof(setReady));
        _canSetReady = canSetReady ?? throw new ArgumentNullException(nameof(canSetReady));
        ConfigurePad(localPlayer);
        LogCachedColliderCounts();
        _appliedReady = initialReady;
        _desiredReady = initialReady;
        _overlapInitialized = false;
        _configured = true;
        ApplyStatusColor(_appliedReady ? _readyColor : _idleColor);
    }

    /// <summary>
    /// 호스트에게는 같은 월드 오브젝트를 StartPad로 사용합니다. E 입력은 직접 게임을
    /// 시작하지 않고 WaitingRoom UI의 기존 게임 시작 버튼 경로로 전달합니다.
    /// </summary>
    public void ConfigureStartPad(
        Transform localPlayer,
        Func<bool> requestGameStart,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt promptUI)
    {
        if (localPlayer == null) throw new ArgumentNullException(nameof(localPlayer));
        _requestGameStart = requestGameStart ?? throw new ArgumentNullException(nameof(requestGameStart));
        _getKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _promptUI = promptUI;
        _isStartPad = true;
        ConfigurePad(localPlayer);
        LogCachedColliderCounts();
        _overlapInitialized = false;
        _configured = true;
        ApplyStatusColor(_idleColor);
    }

    protected override void Awake()
    {
        base.Awake();
        ApplyStatusColor(_idleColor);
    }

    private void Update()
    {
        if (!_configured) return;

        bool overlapping = IsLocalPlayerOverlapping();
        bool overlapChanged = !_overlapInitialized || overlapping != _isOverlapping;

        if (_isStartPad)
        {
            if (overlapChanged)
            {
                _isOverlapping = overlapping;
                _overlapInitialized = true;
                ApplyStatusColor(overlapping ? _readyColor : _idleColor);
                if (overlapping) _promptUI?.SetHints(this, StartPromptHints);
                else _promptUI?.ClearHints(this);
            }

            if (overlapping && _getKeyState(Key.E) == eKeyState.Down)
                _requestGameStart();
            return;
        }

        if (!overlapChanged) return;

        bool previous = _isOverlapping;
        _isOverlapping = overlapping;
        _overlapInitialized = true;
        Log(
            $"Overlap changed: previous={previous}, current={_isOverlapping}, " +
            $"padTriggers={PadTriggerCount}, playerColliders={PlayerColliderCount}");
        SetDesiredReady(_isOverlapping);
    }

    private void OnDisable()
    {
        if (!_isStartPad) return;
        _promptUI?.ClearHints(this);
        _isOverlapping = false;
    }

    private void Log(string message)
    {
        if (_logOverlapDiagnostics) LogPrinter.Log(LogTag.ReadyPad, $"[ReadyPad] {message}", this);
    }

    private void LogCachedColliderCounts()
    {
        Log(
            $"Colliders cached: padTriggers={PadTriggerCount}, " +
            $"playerColliders={PlayerColliderCount}");
    }

    private void SetDesiredReady(bool ready)
    {
        _desiredReady = ready;
        bool canSetReady = _canSetReady();
        Log(
            $"Desired ready changed: desired={_desiredReady}, applied={_appliedReady}, " +
            $"requestRunning={_requestRunning}, canSetReady={canSetReady}");
        if (!canSetReady)
        {
            Log($"Ready request ignored because the room currently rejects ready changes. desired={ready}");
            ApplyStatusColor(_idleColor);
            return;
        }

        if (_requestRunning)
        {
            Log("Ready request deferred until the current request finishes.");
            return;
        }

        if (_desiredReady == _appliedReady)
        {
            Log("Ready request skipped because the desired and internally applied states are equal.");
            return;
        }

        RunRequestLoop();
    }

    /// <summary>
    /// 진입 요청을 기다리는 사이 이탈해도 ready=true 뒤 ready=false 순서가 보장됩니다.
    /// RoomService도 명령을 직렬화하지만, 컴포넌트가 최종 희망 상태를 기억해야 경계에서
    /// 빠르게 왕복했을 때 마지막 상태가 누락되지 않습니다.
    /// </summary>
    private async void RunRequestLoop()
    {
        if (_requestRunning) return;
        _requestRunning = true;

        try
        {
            while (this != null && isActiveAndEnabled && _configured &&
                   _canSetReady() && _desiredReady != _appliedReady)
            {
                bool requestedReady = _desiredReady;
                ApplyStatusColor(_busyColor);
                Log($"Sending ready request: ready={requestedReady}");

                RoomCommandResult result = await _setReady(
                    requestedReady, destroyCancellationToken);
                if (this == null) return;

                if (!result.IsSuccess)
                {
                    LogPrinter.LogWarning(
                        $"[ReadyPad] 준비 상태 변경이 거절되었습니다: {result.Result}", this);
                    ApplyStatusColor(_errorColor);
                    return;
                }

                _appliedReady = requestedReady;
                Log($"Ready request succeeded: applied={_appliedReady}, desired={_desiredReady}");
                ApplyStatusColor(_appliedReady ? _readyColor : _idleColor);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception, this);
            if (this != null) ApplyStatusColor(_errorColor);
        }
        finally
        {
            if (this != null)
            {
                _requestRunning = false;
            }
        }
    }

    private void ApplyStatusColor(Color color)
    {
        SetStatusColor(_statusRenderers, color);
    }
}
