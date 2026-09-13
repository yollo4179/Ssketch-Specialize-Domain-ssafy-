using System.Collections.Generic;
using UnityEngine;

/// <summary>모터의 동일한 이동 tick에서 호스트/예측 모두 적용하는 맵 아래 복귀 영역.</summary>
[DisallowMultipleComponent]
public sealed class FallRecoveryZone : MonoBehaviour
{
    [SerializeField] private FallRecoveryConfig _config;
    private static readonly List<FallRecoveryZone> Zones = new List<FallRecoveryZone>();

    public void Configure(FallRecoveryConfig config) => _config = config;

    private void OnEnable()
    {
        if (!Zones.Contains(this)) Zones.Add(this);
    }

    private void OnDisable() => Zones.Remove(this);

    public static bool TryGetReturnPosition(Vector3 position, out Vector3 destination)
    {
        foreach (FallRecoveryZone zone in Zones)
        {
            if (zone == null || !zone.isActiveAndEnabled || zone._config == null) continue;
            if (!zone._config.RecoveryBounds.Contains(zone.transform.InverseTransformPoint(position))) continue;
            destination = zone.transform.TransformPoint(zone._config.ReturnLocalPosition);
            return true;
        }
        destination = default;
        return false;
    }
}
