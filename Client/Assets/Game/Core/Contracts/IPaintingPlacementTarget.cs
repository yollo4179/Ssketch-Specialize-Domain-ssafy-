using UnityEngine;

/// <summary>
/// 들고 있는 그림을 <b>걸 수 있는 자리</b>입니다. 지금은 오두막 실내 화판 하나뿐입니다.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="IInteractable"/>로 만들지 않은 이유: 그 계약은 <b>맨손일 때</b> 눈앞의
/// 대상을 찾는 데 쓰입니다. <c>PlayerInteractor</c>는 무언가를 들고 있으면 그 탐색을
/// 아예 건너뛰므로, 화판을 <c>IInteractable</c>로 만들어도 그림을 든 동안에는 절대
/// 잡히지 않습니다. "들고 있는 동안에만 보이는 대상"은 반대 조건이라 계약을 따로 둡니다.
/// </para>
/// <para>
/// <b>자리 번호를 싣지 않습니다.</b> 한때 배치 전용 확정(<c>Mode=Placed</c>)으로 자리를
/// 서버에 보내려 했는데, 서버가 그 모드를 파싱 단계에서 버립니다(로그도 남지 않습니다).
/// 그리고 그럴 필요가 없었습니다 — 걸 자격이 "내 집 화판에 내 그림만"이라, 이미 방 전체에
/// 흐르는 2415 소유권 레코드의 두 값(원작자 · 지금 있는 집의 주인)이 같은지로 그대로
/// 표현됩니다. 실제로 거는 것은 <c>HousePaintingDisplay.RefreshLayout</c>이고, 여기서는
/// <b>E가 무엇이 되는지 안내</b>하고 중재자 없는 씬에서 바로 거는 일만 합니다.
/// </para>
/// </remarks>
public interface IPaintingPlacementTarget
{
    /// <summary>이 자리에 걸 수 있는 거리입니다.</summary>
    float PlacementRange { get; }

    /// <summary>프롬프트에 띄울 문구입니다.</summary>
    string PlacementPromptText { get; }

    /// <summary>거리 판정과 조준 강조의 기준이 되는 지점입니다.</summary>
    Transform PlacementAnchor { get; }

    /// <summary>
    /// 이 사람이 지금 이것을 여기에 걸 수 있는지입니다. 거리도 여기서 봅니다.
    /// </summary>
    bool CanAccept(CarryableObject held, Vector3 interactorPosition);

    /// <summary>
    /// 중재자가 없는 씬(샌드박스·싱글)에서 바로 겁니다. 네트워크 방에서는 부르지
    /// 않습니다 — 서버 확정을 받아 <c>PaintingNetworkBridge</c>가 겁니다.
    /// </summary>
    void PlaceLocally(CarryableObject held);
}

/// <summary>
/// 지금 씬에 있는 걸 자리들입니다.
/// </summary>
/// <remarks>
/// 물리 탐색을 쓰지 않는 이유: 화판은 콜라이더가 없어도 되고(오두막 실내 가구입니다),
/// 무엇보다 <c>PlayerInteractor</c>가 <c>House</c>를 직접 참조하지 않아야 합니다 —
/// Player Feature 는 Drawing Feature 를 모릅니다. 집은 사람 수만큼이라 선형 검색으로
/// 충분합니다.
/// </remarks>
public static class PaintingPlacementTargets
{
    private static readonly System.Collections.Generic.List<IPaintingPlacementTarget> Targets =
        new System.Collections.Generic.List<IPaintingPlacementTarget>(8);

    public static void Register(IPaintingPlacementTarget target)
    {
        if (target != null && !Targets.Contains(target)) Targets.Add(target);
    }

    public static void Unregister(IPaintingPlacementTarget target) => Targets.Remove(target);

    /// <summary>
    /// 이 사람이 지금 들고 있는 것을 걸 수 있는 가장 가까운 자리입니다. 없으면 null.
    /// </summary>
    public static IPaintingPlacementTarget FindFor(CarryableObject held, Vector3 interactorPosition)
    {
        if (held == null) return null;

        IPaintingPlacementTarget best = null;
        float bestDistance = float.MaxValue;

        for (int index = 0; index < Targets.Count; index++)
        {
            IPaintingPlacementTarget target = Targets[index];
            if (target == null || !target.CanAccept(held, interactorPosition)) continue;

            Transform anchor = target.PlacementAnchor;
            float distance = anchor == null
                ? float.MaxValue
                : (anchor.position - interactorPosition).sqrMagnitude;
            if (distance >= bestDistance) continue;

            best = target;
            bestDistance = distance;
        }

        return best;
    }
}
