using System;
using UnityEngine;

/// <summary>
/// 대기방 Pad가 공통으로 사용하는 로컬 플레이어 겹침 판정과 상태등 갱신을 제공합니다.
/// </summary>
public abstract class PadBase : MonoBehaviour
{
    private MaterialPropertyBlock _propertyBlock;
    private Collider[] _padTriggers = Array.Empty<Collider>();
    private Collider[] _playerColliders = Array.Empty<Collider>();

    protected MaterialPropertyBlock PropertyBlock => _propertyBlock;
    protected int PadTriggerCount => _padTriggers.Length;
    protected int PlayerColliderCount => _playerColliders.Length;

    protected virtual void Awake()
    {
        _propertyBlock = new MaterialPropertyBlock();
    }

    protected void ConfigurePad(Transform localPlayer)
    {
        if (localPlayer == null) throw new ArgumentNullException(nameof(localPlayer));
        CacheColliders(localPlayer);
    }

    protected bool IsLocalPlayerOverlapping()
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

    protected void SetStatusColor(Renderer target, Color color)
    {
        if (target == null) return;
        target.GetPropertyBlock(PropertyBlock);
        PropertyBlock.SetColor("_BaseColor", color);
        PropertyBlock.SetColor("_EmissionColor", color * 1.6f);
        target.SetPropertyBlock(PropertyBlock);
    }

    protected void SetStatusColor(Renderer[] targets, Color color)
    {
        if (targets == null) return;
        for (int i = 0; i < targets.Length; i++)
            SetStatusColor(targets[i], color);
    }

    private void CacheColliders(Transform localPlayer)
    {
        _padTriggers = Array.FindAll(
            GetComponentsInChildren<Collider>(true),
            collider => collider != null && collider.isTrigger);

        CharacterController controller = localPlayer.GetComponentInChildren<CharacterController>(true);
        _playerColliders = controller != null
            ? new Collider[] { controller }
            : Array.FindAll(
                localPlayer.GetComponentsInChildren<Collider>(true),
                collider => collider != null && !collider.isTrigger);
    }

    private static bool IsUsable(Collider collider) =>
        collider != null && collider.enabled && collider.gameObject.activeInHierarchy;
}
