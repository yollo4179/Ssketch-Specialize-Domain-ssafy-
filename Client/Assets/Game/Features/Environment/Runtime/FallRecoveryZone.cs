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

    public static bool TryGetReturnPosition(Vector3 position, out Vector3 destination) =>
        TryGetReturnPosition(position, out destination, out _);

    /// <summary>
    /// 복귀 지점과, 함께 걸 기절 시간입니다.
    /// </summary>
    /// <remarks>
    /// 기절 시간을 영역이 함께 들고 있는 것은, 부르는 쪽(모터)이 "여기가 대기실인지 용암
    /// 바깥인지"를 몰라도 되게 하려는 것입니다. 맵마다 다른 값은 설정 에셋에 있습니다.
    /// </remarks>
    public static bool TryGetReturnPosition(
        Vector3 position, out Vector3 destination, out float stunSeconds)
    {
        foreach (FallRecoveryZone zone in Zones)
        {
            if (zone == null || !zone.isActiveAndEnabled || zone._config == null) continue;
            if (!zone._config.RecoveryBounds.Contains(zone.transform.InverseTransformPoint(position))) continue;
            if (zone.transform.InverseTransformPoint(position).y >
                zone._config.RecoveryBounds.max.y - zone._config.PresentationFallDepth) continue;
            destination = zone.transform.TransformPoint(zone._config.ReturnLocalPosition);
            stunSeconds = zone._config.StunSecondsOnRecovery;
            return true;
        }
        destination = default;
        stunSeconds = 0f;
        return false;
    }

    public static bool TryGetFallProgress(Vector3 position, out float progress)
    {
        foreach (var zone in Zones)
        {
            if (zone == null || !zone.isActiveAndEnabled || zone._config == null) continue;
            var config = zone._config;
            if (config.PresentationFallDepth <= 0f) continue;
            Vector3 local = zone.transform.InverseTransformPoint(position);
            if (!config.RecoveryBounds.Contains(local)) continue;
            progress = Mathf.Clamp01((config.RecoveryBounds.max.y - local.y) / config.PresentationFallDepth);
            return true;
        }
        progress = 0f;
        return false;
    }
}
