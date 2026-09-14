using System.Collections.Generic;
using UnityEngine;

/// <summary>모터의 동일한 이동 tick에서 호스트/예측 모두 적용하는 맵 아래 복귀 영역.</summary>
[DisallowMultipleComponent]
public sealed class FallRecoveryZone : MonoBehaviour
{
    [SerializeField] private FallRecoveryConfig _config;
    private static readonly List<FallRecoveryZone> Zones = new List<FallRecoveryZone>();

    public void Configure(FallRecoveryConfig config) => _config = config;

    /// <summary>
    /// 이 영역이 쓰는 복귀 지점입니다. 개울을 피해 사람이 고른 평지라 대기실 스폰 자리로도
    /// 씁니다. 두 곳에 같은 좌표를 적어 두면 한쪽만 고쳐져 물 위에 서게 됩니다.
    /// </summary>
    public bool TryGetReturnLocalPosition(out Vector3 localPosition)
    {
        localPosition = _config != null ? _config.ReturnLocalPosition : default;
        return _config != null;
    }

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
