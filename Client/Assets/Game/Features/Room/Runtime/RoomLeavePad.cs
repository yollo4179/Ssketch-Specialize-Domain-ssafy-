using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 로컬 플레이어가 퇴장 구역 안에서 Q를 누르면 WaitingRoom UI의 기존 나가기 명령을
/// 호출합니다. 방 퇴장과 씬 전환 자체는 소유하지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class RoomLeavePad : MonoBehaviour
{
    public const string PromptText = "Q로 나가기";

    [SerializeField] private Renderer _statusRenderer;
    [SerializeField] private Color _idleColor = new(.8f, .2f, .12f, 1f);
    [SerializeField] private Color _activeColor = new(1f, .45f, .2f, 1f);

    private readonly MaterialPropertyBlock _propertyBlock = new();
    private Transform _localPlayer;
    private Collider[] _padTriggers = Array.Empty<Collider>();
    private Collider[] _playerColliders = Array.Empty<Collider>();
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
        _localPlayer = localPlayer != null
            ? localPlayer
            : throw new ArgumentNullException(nameof(localPlayer));
        _requestLeave = requestLeave ?? throw new ArgumentNullException(nameof(requestLeave));
        _getKeyState = getKeyState ?? throw new ArgumentNullException(nameof(getKeyState));
        _promptUI = promptUI;
        CacheColliders();
        if (_statusRenderer == null)
            _statusRenderer = transform.Find("ReadyStatusBeacon")?.GetComponent<Renderer>();
        _configured = true;
        ApplyStatusColor(_idleColor);
    }

    private void Update()
    {
        if (!_configured) return;

        bool overlapping = IsPlayerOverlappingPad();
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

    private void CacheColliders()
    {
        _padTriggers = Array.FindAll(
            GetComponentsInChildren<Collider>(true),
            collider => collider != null && collider.isTrigger);

        CharacterController controller = _localPlayer.GetComponentInChildren<CharacterController>(true);
        _playerColliders = controller != null
            ? new Collider[] { controller }
            : Array.FindAll(
                _localPlayer.GetComponentsInChildren<Collider>(true),
                collider => collider != null && !collider.isTrigger);
    }

    private bool IsPlayerOverlappingPad()
    {
        for (int triggerIndex = 0; triggerIndex < _padTriggers.Length; triggerIndex++)
        {
            Collider trigger = _padTriggers[triggerIndex];
            if (!IsUsable(trigger)) continue;

            for (int playerIndex = 0; playerIndex < _playerColliders.Length; playerIndex++)
            {
                Collider player = _playerColliders[playerIndex];
                if (!IsUsable(player) || !trigger.bounds.Intersects(player.bounds)) continue;
                if (Physics.ComputePenetration(
                        trigger, trigger.transform.position, trigger.transform.rotation,
                        player, player.transform.position, player.transform.rotation,
                        out _, out _))
                    return true;
            }
        }
        return false;
    }

    private static bool IsUsable(Collider collider) =>
        collider != null && collider.enabled && collider.gameObject.activeInHierarchy;

    private void ApplyStatusColor(Color color)
    {
        if (_statusRenderer == null) return;
        _statusRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetColor("_BaseColor", color);
        _propertyBlock.SetColor("_EmissionColor", color * 1.6f);
        _statusRenderer.SetPropertyBlock(_propertyBlock);
    }
}
