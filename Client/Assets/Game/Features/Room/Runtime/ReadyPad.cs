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
public sealed class ReadyPad : MonoBehaviour
{
    [SerializeField] private Renderer[] _statusRenderers = Array.Empty<Renderer>();
    [SerializeField] private Color _idleColor = new Color(.95f, .55f, .12f, 1f);
    [SerializeField] private Color _busyColor = new Color(.35f, .75f, 1f, 1f);
    [SerializeField] private Color _readyColor = new Color(.2f, 1f, .45f, 1f);
    [SerializeField] private Color _errorColor = new Color(1f, .2f, .18f, 1f);
    [SerializeField] private bool _logOverlapDiagnostics = true;

    private readonly MaterialPropertyBlock _propertyBlock = new();
    private Transform _localPlayer;
    private Collider[] _padTriggers = Array.Empty<Collider>();
    private Collider[] _playerColliders = Array.Empty<Collider>();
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
        _localPlayer = localPlayer != null
            ? localPlayer
            : throw new ArgumentNullException(nameof(localPlayer));
        _setReady = setReady ?? throw new ArgumentNullException(nameof(setReady));
        _canSetReady = canSetReady ?? throw new ArgumentNullException(nameof(canSetReady));
        CacheColliders();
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
        _localPlayer = localPlayer != null
            ? localPlayer
            : throw new ArgumentNullException(nameof(localPlayer));
        _requestGameStart = requestGameStart ?? throw new ArgumentNullException(nameof(requestGameStart));
        _getKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _promptUI = promptUI;
        _isStartPad = true;
        CacheColliders();
        _overlapInitialized = false;
        _configured = true;
        ApplyStatusColor(_idleColor);
    }

    private void Awake()
    {
        ApplyStatusColor(_idleColor);
    }

    private void Update()
    {
        if (!_configured) return;

        bool overlapping = IsPlayerOverlappingPad();
        bool overlapChanged = !_overlapInitialized || overlapping != _isOverlapping;

        if (_isStartPad)
        {
            if (overlapChanged)
            {
                _isOverlapping = overlapping;
                _overlapInitialized = true;
                ApplyStatusColor(overlapping ? _readyColor : _idleColor);
                if (overlapping) _promptUI?.ShowPrompt("E 키를 눌러 시작");
                else _promptUI?.HidePrompt();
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
            $"padTriggers={_padTriggers.Length}, playerColliders={_playerColliders.Length}");
        SetDesiredReady(_isOverlapping);
    }

    private void OnDisable()
    {
        if (!_isStartPad) return;
        if (_isOverlapping) _promptUI?.HidePrompt();
        _isOverlapping = false;
    }

    private void CacheColliders()
    {
        Collider[] padColliders = GetComponentsInChildren<Collider>(true);
        int triggerCount = 0;
        for (int i = 0; i < padColliders.Length; i++)
            if (padColliders[i] != null && padColliders[i].isTrigger) triggerCount++;

        _padTriggers = new Collider[triggerCount];
        int targetIndex = 0;
        for (int i = 0; i < padColliders.Length; i++)
        {
            Collider candidate = padColliders[i];
            if (candidate == null || !candidate.isTrigger) continue;
            _padTriggers[targetIndex++] = candidate;
        }

        CharacterController controller = _localPlayer.GetComponentInChildren<CharacterController>(true);
        if (controller != null)
        {
            _playerColliders = new Collider[] { controller };
        }
        else
        {
            Collider[] candidates = _localPlayer.GetComponentsInChildren<Collider>(true);
            int playerColliderCount = 0;
            for (int i = 0; i < candidates.Length; i++)
                if (candidates[i] != null && !candidates[i].isTrigger) playerColliderCount++;

            _playerColliders = new Collider[playerColliderCount];
            targetIndex = 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                Collider candidate = candidates[i];
                if (candidate == null || candidate.isTrigger) continue;
                _playerColliders[targetIndex++] = candidate;
            }
        }

        Log(
            $"Colliders cached: padTriggers={_padTriggers.Length}, " +
            $"playerColliders={_playerColliders.Length}");
    }

    private bool IsPlayerOverlappingPad()
    {
        for (int triggerIndex = 0; triggerIndex < _padTriggers.Length; triggerIndex++)
        {
            Collider trigger = _padTriggers[triggerIndex];
            if (!IsUsable(trigger)) continue;

            for (int playerIndex = 0; playerIndex < _playerColliders.Length; playerIndex++)
            {
                Collider playerCollider = _playerColliders[playerIndex];
                if (!IsUsable(playerCollider) || !trigger.bounds.Intersects(playerCollider.bounds))
                    continue;

                if (Physics.ComputePenetration(
                        trigger,
                        trigger.transform.position,
                        trigger.transform.rotation,
                        playerCollider,
                        playerCollider.transform.position,
                        playerCollider.transform.rotation,
                        out _,
                        out _))
                    return true;
            }
        }

        return false;
    }

    private static bool IsUsable(Collider collider) =>
        collider != null && collider.enabled && collider.gameObject.activeInHierarchy;

    private void Log(string message)
    {
        if (_logOverlapDiagnostics) Debug.Log($"[ReadyPad] {message}", this);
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
                    Debug.LogWarning(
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
            Debug.LogException(exception, this);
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
        if (_statusRenderers == null) return;

        for (int i = 0; i < _statusRenderers.Length; i++)
        {
            Renderer target = _statusRenderers[i];
            if (target == null) continue;

            target.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetColor("_BaseColor", color);
            _propertyBlock.SetColor("_EmissionColor", color * 1.6f);
            target.SetPropertyBlock(_propertyBlock);
        }
    }
}
