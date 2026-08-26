using UnityEngine;

/// <summary>
/// 무기가 조준해야 할 월드 지점을 계산합니다. 항상 화면 중앙(카메라)에서 레이를 쏘고,
/// 총구에서 그 지점으로 수렴하는 방향을 계산합니다 — 총구 자체의 forward는 쓰지 않습니다.
/// </summary>
public static class WeaponAiming
{
    public const float MaxAimRange = 200f;

    public static Vector2 GetAimScreenPoint()
    {
        return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
    }

    public static bool TryResolveAimPoint(
        Camera camera,
        GameObject ignoreRoot,
        out Vector3 aimPoint,
        out Vector3 rayDirection)
    {
        aimPoint = Vector3.zero;
        rayDirection = Vector3.forward;
        if (camera == null)
        {
            return false;
        }

        Ray ray = camera.ScreenPointToRay(GetAimScreenPoint());
        rayDirection = ray.direction;
        aimPoint = ray.GetPoint(MaxAimRange);

        RaycastHit[] hits = Physics.RaycastAll(ray, MaxAimRange, ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (ignoreRoot != null && hit.transform.root.gameObject == ignoreRoot)
            {
                continue;
            }

            if (hit.distance >= nearest)
            {
                continue;
            }

            nearest = hit.distance;
            aimPoint = hit.point;
        }

        return true;
    }

    /// <summary>3인칭 카메라는 총구에서 수 미터 떨어져 있어, 가까운 목표에 수렴시키면
    /// 총구가 거의 뒤쪽을 향하는 극단적인 각도가 나올 수 있습니다. 수렴 방향이 카메라
    /// 레이 방향에서 <paramref name="maxDeviationDegrees"/>보다 크게 벗어나면 카메라 방향과
    /// 평행하게 쏘는 것으로 대체합니다.</summary>
    public static Vector3 ResolveLaunchDirection(
        Vector3 muzzlePosition,
        Vector3 aimPoint,
        Vector3 rayDirection,
        float maxDeviationDegrees = 35f)
    {
        Vector3 toAimPoint = aimPoint - muzzlePosition;
        if (toAimPoint.sqrMagnitude < 0.01f)
        {
            return rayDirection.normalized;
        }

        Vector3 converging = toAimPoint.normalized;
        if (Vector3.Angle(converging, rayDirection) <= maxDeviationDegrees)
        {
            return converging;
        }

        return rayDirection.normalized;
    }
}
