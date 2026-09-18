using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 로컬 플레이어가 옷장 구역 안에 있을 때 좌/우 키를 기존 WaitingRoom 스킨 UI로 전달합니다.
/// 스킨 번호 계산과 서버 명령은 소유하지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkinChangePad : PadBase
{
    public const string PromptText = "Q / E : 스킨 변경";
    private static readonly InteractionPromptHint[] PromptHints =
    {
        new InteractionPromptHint(eInteractionPromptKey.Q, "이전 스킨"),
        new InteractionPromptHint(eInteractionPromptKey.E, "다음 스킨")
    };

    [SerializeField] private Renderer _statusRenderer;
    [SerializeField] private Color _idleColor = new(.55f, .25f, .85f, 1f);
    [SerializeField] private Color _activeColor = new(.9f, .45f, 1f, 1f);

    private Func<int, bool> _requestSkinStep;
    private Func<Key, eKeyState> _getKeyState;
    private UI_InteractionPrompt _promptUI;
    private bool _containsLocalPlayer;
    private bool _configured;

    public bool ContainsLocalPlayer => _configured && _containsLocalPlayer;

    public void Configure(
        Transform localPlayer,
        Func<int, bool> requestSkinStep,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt promptUI)
    {
        if (localPlayer == null) throw new ArgumentNullException(nameof(localPlayer));
        _requestSkinStep = requestSkinStep ?? throw new ArgumentNullException(nameof(requestSkinStep));
        _getKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _promptUI = promptUI;
        ConfigurePad(localPlayer);
        if (_statusRenderer == null)
            _statusRenderer = transform.Find("ReadyStatusBeacon")?.GetComponent<Renderer>();
        _configured = true;
        ApplyStatusColor(_idleColor);
    }

    private void Update()
    {
        if (!_configured) return;

        bool overlapping = IsLocalPlayerOverlapping();
        if (overlapping != _containsLocalPlayer)
        {
            _containsLocalPlayer = overlapping;
            ApplyStatusColor(overlapping ? _activeColor : _idleColor);
            if (overlapping) _promptUI?.SetHints(this, PromptHints);
            else _promptUI?.ClearHints(this);
        }

        if (!overlapping) return;
        if (_getKeyState(Key.Q) == eKeyState.Down)
            _requestSkinStep(-1);
        else if (_getKeyState(Key.E) == eKeyState.Down)
            _requestSkinStep(1);
    }

    private void OnDisable()
    {
        _promptUI?.ClearHints(this);
        _containsLocalPlayer = false;
    }

    private void ApplyStatusColor(Color color)
    {
        SetStatusColor(_statusRenderer, color);
    }
}
