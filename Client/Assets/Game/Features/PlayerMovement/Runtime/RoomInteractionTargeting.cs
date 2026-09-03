using UnityEngine;

/// <summary>
/// 근처 상호작용 대상을 찾습니다.
/// </summary>
/// <remarks>
/// <see cref="PlayerInteractor"/>를 쓰지 않습니다. 그쪽은 그림 훔치기 홀드 판정, 무기
/// 홀스터, 이젤 붓질처럼 InGame 게임플레이에 묶여 있어 대기실에 끌고 오면 Painting과
/// Combat 슬라이스가 통째로 딸려옵니다. 대기실에 필요한 것은 "가장 가까운 사람"뿐이라
/// 그것만 여기서 봅니다.
///
/// 물리 질의를 쓰지 않고 이미 들고 있는 원격 캐릭터 목록을 훑습니다. 최대 6명이라
/// <c>OverlapSphere</c>보다 싸고, 콜라이더 설정에 의존하지 않아 프리팹이 바뀌어도
/// 그대로 동작합니다.
/// </remarks>
public static class RoomInteractionTargeting
{
    /// <summary>
    /// <paramref name="origin"/>에서 가장 가까운 원격 캐릭터를 찾습니다.
    /// </summary>
    /// <param name="maximumDistance">이 거리 안에 있어야 대상으로 봅니다.</param>
    /// <param name="maximumAngle">
    /// 정면에서 벗어난 각도의 상한(도)입니다. 등 뒤 사람이 잡히지 않게 합니다.
    /// 360을 주면 방향을 보지 않습니다.
    /// </param>
    public static OnlineCharacter FindNearest(
        NetworkCharacterManager manager,
        Vector3 origin,
        Vector3 forward,
        float maximumDistance = 3f,
        float maximumAngle = 120f)
    {
        if (manager == null) return null;

        OnlineCharacter nearest = null;
        float nearestSquared = maximumDistance * maximumDistance;
        float cosineLimit = Mathf.Cos(Mathf.Deg2Rad * maximumAngle * 0.5f);
        Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;

        foreach (OnlineCharacter candidate in manager.Characters)
        {
            // 아직 첫 snapshot을 못 받은 캐릭터는 스폰 자리에 서 있을 뿐이라 제외합니다.
            if (candidate == null || candidate.IsWaitingForFirstSnapshot) continue;

            Vector3 offset = candidate.transform.position - origin;
            offset.y = 0f;

            float squared = offset.sqrMagnitude;
            if (squared > nearestSquared) continue;

            if (maximumAngle < 360f && squared > 0.0001f && flatForward.sqrMagnitude > 0.0001f)
            {
                if (Vector3.Dot(flatForward, offset.normalized) < cosineLimit) continue;
            }

            nearest = candidate;
            nearestSquared = squared;
        }

        return nearest;
    }
}
