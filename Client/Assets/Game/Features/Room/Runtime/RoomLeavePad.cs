using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 로컬 플레이어가 퇴장 구역 안에서 Q를 누르면 WaitingRoom UI의 기존 나가기 명령을
/// 호출합니다. 방 퇴장과 씬 전환 자체는 소유하지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class RoomLeavePad : PadBase
{
    public const string PromptText = "Q로 나가기";

    [SerializeField] private Renderer _statusRenderer;
    [SerializeField] private Color _idleColor = new(.8f, .2f, .12f, 1f);
    [SerializeField] private Color _activeColor = new(1f, .45f, .2f, 1f);

    private Func<bool> _requestLeave;
    private Func<Key, eKeyState> _getKeyState;
    private UI_InteractionPrompt _promptUI;
    private bool _containsLocalPlayer;
    private bool _configured;

    public bool ContainsLocalPlayer => _configured && _containsLocalPlayer;

    public void Configure(
        Transform localPlayer,
        Func<bool> requestLeave,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt promptUI)
    {
        if (localPlayer == null) throw new ArgumentNullException(nameof(localPlayer));
        _requestLeave = requestLeave ?? throw new ArgumentNullException(nameof(requestLeave));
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
            if (overlapping) _promptUI?.ShowPrompt(PromptText);
            else _promptUI?.HidePrompt();
        }

        if (overlapping && _getKeyState(Key.Q) == eKeyState.Down)
            _requestLeave();
    }

    private void OnDisable()
    {
        if (_containsLocalPlayer) _promptUI?.HidePrompt();
        _containsLocalPlayer = false;
    }

    private void ApplyStatusColor(Color color)
    {
        SetStatusColor(_statusRenderer, color);
    }
}
