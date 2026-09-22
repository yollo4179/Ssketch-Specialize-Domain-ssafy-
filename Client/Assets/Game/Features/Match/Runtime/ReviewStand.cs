using System;
using UnityEngine;

/// <summary>
/// 평가 기둥(<see cref="ReviewPillar"/>)에 걸린 그림 한 점 앞의 자리입니다. 다가와 E를
/// 누르면 그 그림의 평가 카드를 열어 달라고 요청합니다.
///
/// 완전판 §3의 익명 규칙을 여기서도 지킵니다 — 이 컴포넌트는 <see cref="PaintingReview"/>를
/// 통째로 들고 있지만 밖으로 내보내는 문구에는 <see cref="PaintingReview.ArtistLabel"/>을
/// 절대 쓰지 않고 <see cref="SlotLabel"/>("그림 2")만 씁니다.
/// </summary>
/// <remarks>
/// <para>
/// 상호작용 대상으로 잡히려면 콜라이더가 있어야 합니다 —
/// <c>PlayerInteractor.FindNearestInteractable</c>이 <c>Physics.OverlapSphere</c> 뒤에
/// <c>GetComponentInParent</c>로 후보를 찾기 때문입니다. 집 문의
/// <c>DoorLockAnchor</c>와 같은 이유로 전용 트리거 구를 함께 답니다.
/// </para>
/// <para>
/// 구를 그림보다 <see cref="TriggerForwardOffset"/>만큼 앞(바깥)으로 밀어 둡니다. 그림은
/// 기둥에 붙어 있고 사람은 그 앞에 서므로, 구가 그림 자리에 그대로 있으면 정면에 선
/// 사람이 반경 밖으로 밀려납니다.
/// </para>
/// </remarks>
public sealed class ReviewStand : MonoBehaviour, IInteractable
{
    /// <summary>사람을 잡는 트리거 구의 반지름(m)입니다.</summary>
    private const float TriggerRadius = 1.2f;

    /// <summary>트리거 구를 그림 정면(로컬 +Z)으로 얼마나 밀지(m)입니다.</summary>
    private const float TriggerForwardOffset = 0.5f;

    /// <summary>
    /// 상호작용을 받는 최대 거리(m)입니다.
    /// </summary>
    /// <remarks>
    /// 그림을 집는 거리(<c>PlayerInteractor</c>의 3m)보다 넉넉해야 합니다. 짧으면 그림
    /// 앞에 섰을 때 평가가 아니라 <b>집기</b>가 먼저 잡혀, 평가하려다 그림을 들고
    /// 서 있게 됩니다 — 상호작용 대상이 있으면 집기보다 먼저 처리되는 구조라
    /// (<c>PlayerInteractor.UpdateInteract</c>) 이 값만 넉넉하면 그 순서가 보장됩니다.
    /// </remarks>
    private const float Range = 3.5f;

    private PaintingReview _review;
    private int _slotNumber;
    private bool _resultMode;

    public void SetResultMode(bool value) => _resultMode = value;

    /// <summary>이 자리에 걸린 그림의 평가 상태입니다.</summary>
    public PaintingReview Review => _review;

    /// <summary>기둥에서 몇 번째 자리인지(1부터)입니다.</summary>
    public int SlotNumber => _slotNumber;

    /// <summary>화면에 쓸 수 있는 유일한 이름입니다. 원작자는 절대 드러내지 않습니다.</summary>
    public string SlotLabel => "그림 " + _slotNumber;

    /// <summary>이 클라이언트가 이 그림에 점수를 냈습니까.</summary>
    public bool IsReviewed => _review != null && _review.HasLocalReview;

    /// <summary>상호작용 강조 효과를 입힐 실제 그림입니다. ReviewStand 자체는 콜라이더만
    /// 가진 앵커라 렌더러가 없으므로 PlayerInteractor가 이 대상을 사용합니다.</summary>
    public Transform InteractionHighlightTarget =>
        _review != null && _review.Painting != null ? _review.Painting.transform : null;

    /// <summary>E를 받았습니다. 평가 카드를 여는 것은 상위 흐름의 몫입니다.</summary>
    public event Action<ReviewStand> Selected;

    /// <summary>기둥의 한 자리에 평가 지점을 세웁니다.</summary>
    /// <param name="parent">기둥 루트입니다.</param>
    /// <param name="localPosition">그림이 걸리는 자리(기둥 로컬)입니다.</param>
    /// <param name="localRotation">그림 정면(로컬 +Z)이 기둥 바깥을 보는 회전입니다.</param>
    public static ReviewStand Attach(
        Transform parent,
        Vector3 localPosition,
        Quaternion localRotation,
        PaintingReview review,
        int slotNumber)
    {
        if (parent == null) throw new ArgumentNullException(nameof(parent));
        if (review == null) throw new ArgumentNullException(nameof(review));

        GameObject anchor = new GameObject("ReviewStand_" + slotNumber);
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = localPosition;
        anchor.transform.localRotation = localRotation;

        SphereCollider zone = anchor.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = TriggerRadius;
        zone.center = new Vector3(0f, 0f, TriggerForwardOffset);

        ReviewStand stand = anchor.AddComponent<ReviewStand>();
        stand._review = review;
        stand._slotNumber = slotNumber;
        return stand;
    }

    public float InteractionRange => Range;

    public string InteractPromptText =>
        _resultMode ? "E : " + SlotLabel + " 평가 결과 보기" : IsReviewed
            ? "E : " + SlotLabel + " 평가 수정 (" + _review.LocalScore + "점)"
            : "E : " + SlotLabel + " 평가하기";

    /// <summary>평가 카드는 창이 열려 있는 동안만 조작을 막습니다(그 차단은 UI가 켭니다).
    /// 여기서 잠그면 카드를 닫아도 이동이 풀리지 않습니다.</summary>
    public bool HoldsInteractorInPlace => false;

    public bool CanInteract(Vector3 interactorPosition)
    {
        if (_review == null) return false;

        // 평가는 아침에만 합니다. 기둥 자체가 아침에만 서 있지만, 페이즈가 넘어간 뒤
        // 기둥이 정리되기까지의 한 프레임에도 눌리지 않도록 여기서 한 번 더 봅니다.
        PhaseController phase = PhaseController.Current;
        if (phase != null && phase.CurrentPhase != GamePhase.Morning) return false;

        // 높이 차이를 빼고 잽니다 — 그림이 눈높이보다 위에 걸려 있어서, 3차원 거리로
        // 재면 바로 앞에 선 사람도 1.7m 가량 손해를 봅니다.
        Vector3 delta = transform.position - interactorPosition;
        delta.y = 0f;
        return delta.magnitude <= Range;
    }

    public void Interact()
    {
        if (_review == null) return;
        Selected?.Invoke(this);
    }

    private void OnDestroy()
    {
        Selected = null;
    }
}
