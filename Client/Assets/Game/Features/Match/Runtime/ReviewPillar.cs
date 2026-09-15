using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아침 평가를 위해 마을 한가운데 세우는 전시 기둥입니다. 그 라운드의 그림을 네 방향으로
/// 걸어 두고, 각 그림 앞에 <see cref="ReviewStand"/>를 두어 다가온 사람이 그 자리에서
/// 점수와 한줄평을 남기게 합니다.
///
/// 예전에는 아침이 시작되면 전체 화면 슬라이드쇼가 떠서 네 점을 차례로 넘겼습니다.
/// 기둥으로 바꾼 이유는 <b>평가가 마을 안에서 일어나는 일이 되기 때문</b>입니다 —
/// 어느 그림을 볼지 사람이 고르고, 다른 사람이 어느 그림 앞에 서 있는지가 보입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>자리 순서는 씨앗으로 정합니다.</b> <c>MatchDirector.LockOwnership</c>이 만드는
/// 평가 목록은 <c>FindObjectsByType</c> 순서라 클라이언트마다 다를 수 있는데, 그대로
/// 걸면 같은 "북쪽 그림"이 사람마다 다른 작품이 됩니다. 그래서 먼저 결정적으로
/// 정렬한 뒤(<see cref="CompareIdentity"/>) 라운드 씨앗으로 섞습니다 — 넷이 같은 순열을
/// 보고, 순열은 라운드마다 바뀝니다.
/// </para>
/// <para>
/// 섞는 이유는 익명성입니다. 정렬 순서를 그대로 쓰면 같은 사람의 그림이 매 라운드 같은
/// 방향에 서서, 세 라운드만 지나면 누가 어느 그림인지 맞출 수 있습니다.
/// </para>
/// <para>
/// 그림은 기둥의 자식으로 붙이지 않고 자리만 잡아 줍니다. 자식으로 넣으면 기둥을 치울 때
/// 함께 사라지는데, 아침이 끝날 때 <c>PhaseController</c>가 정산과
/// <c>MatchResultBuilder.CaptureRoundBest</c>를 먼저 하고 나서 그림을 지우기 때문입니다.
/// </para>
/// </remarks>
public sealed class ReviewPillar : MonoBehaviour
{
    /// <summary>그림을 거는 하단 슬롯 수입니다 — 네 방향(동/북/서/남).</summary>
    public const int LowerSlotCount = 4;

    /// <summary>
    /// 첫 층 그림의 중심 높이(m)입니다.
    /// </summary>
    /// <remarks>
    /// 눈높이(약 1.6m)보다 조금 낮게 잡습니다. 예전 담장 기둥은 위로 갈수록 좁아져서
    /// 1.75로 잡으면 그림 윗변이 목 부분까지 올라가 뒤가 비어 보였습니다. 지금 쓰는
    /// PF_ReviewPillar 는 곧은 사각기둥이라 그 제약은 없지만, 조명이 이 높이를 겨냥해
    /// 만들어져 있으므로 바꾸면 <c>ReviewPillarBuilder.PaintingHeight</c> 도 함께 고쳐야
    /// 합니다.
    /// </remarks>
    private const float FirstTierHeight = 1.35f;

    /// <summary>그림 절반 높이(m)입니다 — <c>Painting.CreateFromCanvas</c>의 콜라이더 기준.</summary>
    private const float PaintingHalfHeight = 0.58f;

    /// <summary>맨 위 그림 위로 남겨 두는 여백(m)입니다. 0이면 그림이 기둥 꼭대기에 걸칩니다.</summary>
    private const float TopMargin = 0.35f;

    /// <summary>그림을 기둥 면에서 얼마나 띄울지(m)입니다.</summary>
    private const float FaceClearance = 0.06f;

    /// <summary>기둥이 서면서 사람을 밀어내는 반경(m)입니다.</summary>
    private const float OccupantClearance = 1.6f;

    private readonly List<ReviewStand> _stands = new List<ReviewStand>();

    /// <summary>어느 자리에서 E를 눌렀습니다.</summary>
    public event Action<ReviewStand> ReviewRequested;

    public IReadOnlyList<ReviewStand> Stands => _stands;

    /// <summary>이 클라이언트가 점수를 낸 그림 수입니다.</summary>
    public int ReviewedCount
    {
        get
        {
            int count = 0;
            foreach (ReviewStand stand in _stands)
            {
                if (stand != null && stand.IsReviewed) count++;
            }

            return count;
        }
    }

    /// <summary>걸린 그림을 전부 평가했습니까.</summary>
    public bool AllReviewed => _stands.Count > 0 && ReviewedCount >= _stands.Count;

    /// <summary>
    /// 기둥을 세우고 그림을 겁니다. 걸 그림이 하나도 없으면 아무것도 만들지 않고
    /// null을 돌려줍니다 — 빈 기둥은 "평가할 것이 없다"를 잘못 전달합니다.
    /// </summary>
    /// <param name="slotSeed">자리 순열의 씨앗입니다. 넷이 같은 값을 써야 합니다.</param>
    public static ReviewPillar Build(
        PrefabFactory prefabs,
        IReadOnlyList<PaintingReview> reviews,
        uint slotSeed,
        Vector3 center,
        int roundNumber)
    {
        List<PaintingReview> hangable = new List<PaintingReview>();
        int rejectedRoundCount = 0;
        if (reviews != null)
        {
            foreach (PaintingReview review in reviews)
            {
                // 이미 사라진 그림은 걸 수 없습니다(씬 전환 경계에서 들어올 수 있음).
                if (review == null || review.Painting == null) continue;

                // 4개 제한보다 먼저 현재 라운드만 남겨야 합니다. 이 순서가 뒤집히면 이전
                // 그림 네 점이 먼저 남고, 집에 있는 현재 그림에는 이동 호출이 가지 않습니다.
                if (roundNumber > 0 && review.RoundNumber != roundNumber)
                {
                    rejectedRoundCount++;
                    continue;
                }

                hangable.Add(review);
            }
        }

        if (rejectedRoundCount > 0)
        {
            Debug.LogWarning(
                $"[ReviewPillar] {roundNumber}라운드 게시에서 다른 라운드 그림 " +
                $"{rejectedRoundCount}점을 제외했습니다.");
        }

        if (hangable.Count == 0) return null;

        // 평가 기둥의 상단 네 면은 장식 전용입니다. 입력이 잘못 4개를 넘더라도 상단에
        // 그림을 올리지 않고, 식별 순서상 앞의 네 점만 결정적으로 남깁니다.
        hangable.Sort(CompareIdentity);
        if (hangable.Count > LowerSlotCount)
        {
            Debug.LogError(
                $"[ReviewPillar] 현재 라운드 그림이 {hangable.Count}점입니다. " +
                "하단 슬롯 4개만 사용하고 나머지는 배치하지 않습니다.");
            hangable.RemoveRange(LowerSlotCount, hangable.Count - LowerSlotCount);
        }

        List<PaintingReview> ordered = OrderSlots(hangable, slotSeed);

        GameObject root = new GameObject("ReviewPillar");
        root.transform.position = center;
        ReviewPillar pillar = root.AddComponent<ReviewPillar>();

        Vector3 halfExtents = pillar.BuildProp(prefabs, center);

        for (int i = 0; i < ordered.Count; i++)
        {
            int side = i % LowerSlotCount;

            // 집·이젤과 같은 방향(0/90/180/270도)에 겁니다 — 마을이 그 네 방향으로
            // 읽히므로 기둥만 다른 각도를 쓰면 어느 그림이 어느 쪽인지 말하기 어렵습니다.
            float angle = side * (360f / LowerSlotCount);
            Vector3 outward = new Vector3(
                Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));

            float height = FirstTierHeight;

            // 방향별 반너비는 바운즈로 알 수 없습니다 — 팔각 기둥이라 축마다 다르고,
            // 높이에 따라서도 달라집니다. 바운즈의 최대치를 쓰면 좁은 면의 그림이
            // 20cm 넘게 떠 보였습니다. 그래서 걸 높이에서 실제 면까지 재 봅니다.
            float faceDistance = pillar.MeasureFaceDistance(
                center, outward, height,
                Mathf.Abs(outward.x) * halfExtents.x + Mathf.Abs(outward.z) * halfExtents.z);

            Vector3 localPosition = outward * faceDistance + Vector3.up * height;

            // 그림의 그려진 면은 로컬 +Z입니다. 바깥을 보게 걸어야 다가온 사람이 정면을
            // 봅니다(집의 전시 슬롯이 180도 돌아가 있는 것과 같은 이유).
            Quaternion localRotation = Quaternion.LookRotation(outward, Vector3.up);

            ReviewStand stand = ReviewStand.Attach(
                root.transform, localPosition, localRotation, ordered[i], i + 1);
            stand.Selected += pillar.OnStandSelected;
            pillar._stands.Add(stand);

            // 원장을 건드리지 않고 화면만 옮깁니다 — 소유권은 밤이 끝날 때 이미
            // 확정됐고(LockOwnership), 여기서 다시 정하면 두 값이 어긋납니다.
            ordered[i].Painting.ApplyEvaluationPlacement(stand.transform);
            Debug.Log(
                $"[ReviewPillar] 하단 slot={i + 1} round={ordered[i].RoundNumber} " +
                $"paintingId={ordered[i].Painting.PaintingId} " +
                $"canvasId={ordered[i].Painting.CanvasId}");
        }

        pillar.PushOutOccupants(center);
        return pillar;
    }

    /// <summary>기둥을 치웁니다. 걸려 있던 그림은 그대로 둡니다(정산이 아직 남았습니다).</summary>
    public void Dismiss()
    {
        foreach (ReviewStand stand in _stands)
        {
            if (stand != null) stand.Selected -= OnStandSelected;
        }

        _stands.Clear();
        ReviewRequested = null;

        if (this != null) Destroy(gameObject);
    }

    /// <summary>결과 표시 중에는 그림을 남기되 더 이상 평가 입력을 받지 않습니다.</summary>
    public void SetInteractionEnabled(bool value)
    {
        foreach (ReviewStand stand in _stands)
            if (stand != null) stand.gameObject.SetActive(value);
    }

    /// <summary>
    /// 걸 순서를 정합니다. 같은 목록과 같은 씨앗이면 어느 클라이언트에서도 같은 순서입니다.
    /// </summary>
    public static List<PaintingReview> OrderSlots(IReadOnlyList<PaintingReview> reviews, uint seed)
    {
        List<PaintingReview> ordered = new List<PaintingReview>();
        if (reviews == null) return ordered;

        foreach (PaintingReview review in reviews)
        {
            if (review != null) ordered.Add(review);
        }

        ordered.Sort(CompareIdentity);
        Shuffle(ordered, seed);
        return ordered;
    }

    /// <summary>
    /// 그림을 그린 사람으로 줄을 세웁니다. 표시용이 아니라 <b>섞기 전에 입력을 같게
    /// 만드는</b> 용도입니다 — 클라이언트마다 다른 순서로 들어온 목록을 그대로 섞으면
    /// 씨앗이 같아도 결과가 다릅니다.
    /// </summary>
    /// <remarks>
    /// 방 없이 도는 단독 씬은 PlayerId가 전부 0이라 라벨로 갈립니다. 라벨까지 같으면
    /// 순서를 가릴 근거가 없고, 그 경우 둘은 서로 바뀌어도 무방합니다.
    /// </remarks>
    private static int CompareIdentity(PaintingReview left, PaintingReview right)
    {
        int byIdentifier = left.TargetPlayerIdentifier.CompareTo(right.TargetPlayerIdentifier);
        if (byIdentifier != 0) return byIdentifier;

        return string.CompareOrdinal(
            left.ArtistLabel ?? string.Empty, right.ArtistLabel ?? string.Empty);
    }

    /// <summary>
    /// 씨앗으로 결정되는 Fisher-Yates 셔플입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="UnityEngine.Random"/>도 <see cref="System.Random"/>도 쓰지 않습니다.
    /// 앞의 것은 전역 상태라 이 호출이 다른 곳의 난수 흐름을 바꾸고, 뒤의 것은 런타임
    /// 구현에 따라 같은 씨앗이 다른 수열을 내도 되는 계약입니다. 넷이 같은 순열을
    /// 봐야 하므로 수열을 우리가 고정합니다(xorshift32).
    /// </remarks>
    private static void Shuffle(List<PaintingReview> items, uint seed)
    {
        // xorshift는 0에서 멈춥니다. 씨앗이 0이면(ruleRevision 0 · 1라운드) 섞이지 않습니다.
        uint state = seed == 0u ? 0x9E3779B9u : seed;

        for (int i = items.Count - 1; i > 0; i--)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;

            int j = (int)(state % (uint)(i + 1));
            PaintingReview swap = items[i];
            items[i] = items[j];
            items[j] = swap;
        }
    }

    private void OnStandSelected(ReviewStand stand) => ReviewRequested?.Invoke(stand);

    /// <summary>
    /// 기둥 몸통을 세우고 <b>바운즈 반지름</b>을 돌려줍니다. 그림 자리를 프리팹 크기에서
    /// 계산해야 프리팹을 바꿔도 그림이 허공에 뜨거나 돌에 박히지 않습니다. 이 값은
    /// <see cref="MeasureFaceDistance"/>가 면을 재지 못했을 때의 대비책입니다.
    /// </summary>
    private Vector3 BuildProp(PrefabFactory prefabs, Vector3 center)
    {
        // 그림은 항상 하단 한 층에만 걸고 상단은 프리팹 장식으로 남깁니다.
        float neededHeight = FirstTierHeight + PaintingHalfHeight + TopMargin;

        GameObject prop = null;
        if (prefabs != null && prefabs.TryGetPrefab(ePrefabId.REVIEW_PILLAR, out GameObject _))
        {
            prop = prefabs.Create(ePrefabId.REVIEW_PILLAR, center, Quaternion.identity, transform);
        }

        if (prop == null)
        {
            // 카탈로그에 기둥이 없어도 평가는 돌아가야 합니다. 프리미티브로 대신 세우고
            // 그 사실을 남깁니다 — 조용히 넘어가면 "기둥이 왜 이렇게 생겼지"가 됩니다.
            Debug.LogWarning(
                "[ReviewPillar] REVIEW_PILLAR 프리팹을 찾지 못해 임시 원기둥으로 세웁니다.");
            prop = BuildFallbackProp(center, neededHeight);
        }

        Bounds bounds = MeasureBounds(prop, center);
        if (bounds.size.y <= 0.01f)
        {
            // 렌더러가 없는 프리팹입니다. 크기를 잴 수 없으니 기본 수치로 겁니다.
            return new Vector3(0.7f, neededHeight * 0.5f, 0.7f);
        }

        // 프리팹이 이미 충분히 높으면 그대로 씁니다. 예전에는 담장 기둥(약 2m)을 쓰느라
        // 최소 1.6배로 키웠는데, 전용 프리팹(PF_ReviewPillar)은 걸 높이에 맞춰 만들어져
        // 있어 배율을 걸면 조명 팔과 갓까지 함께 커집니다.
        float scale = bounds.size.y >= neededHeight ? 1f : neededHeight / bounds.size.y;
        prop.transform.localScale = Vector3.one * scale;

        return bounds.extents * scale;
    }

    /// <summary>
    /// 걸 높이에서 기둥 면까지의 거리(m)를 잽니다. 재지 못하면
    /// <paramref name="fallback"/>을 그대로 씁니다.
    /// </summary>
    /// <remarks>
    /// 바깥에서 중심을 향해 쏴서 <b>가장 바깥에 맞은 면</b>을 씁니다. 기둥 자신의
    /// 콜라이더만 봅니다 — 근처의 이젤이나 사람에 맞으면 그림이 마을 한복판 허공에
    /// 걸립니다. 방금 만든 콜라이더는 물리 씬에 아직 반영되지 않았을 수 있어
    /// (Unity 6 기본값 <c>autoSyncTransforms = false</c>) 쏘기 전에 한 번 맞춥니다.
    /// </remarks>
    private float MeasureFaceDistance(
        Vector3 center, Vector3 outward, float height, float fallback)
    {
        const float ProbeDistance = 4f;

        Physics.SyncTransforms();

        Vector3 origin = center + Vector3.up * height + outward * ProbeDistance;
        RaycastHit[] hits = Physics.RaycastAll(
            origin, -outward, ProbeDistance, ~0, QueryTriggerInteraction.Ignore);

        float surface = -1f;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || !hit.collider.transform.IsChildOf(transform)) continue;

            float distanceFromCenter = ProbeDistance - hit.distance;
            if (distanceFromCenter > surface) surface = distanceFromCenter;
        }

        return (surface > 0f ? surface : fallback) + FaceClearance;
    }

    private GameObject BuildFallbackProp(Vector3 center, float height)
    {
        GameObject column = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        column.name = "ReviewPillarFallback";
        column.transform.SetParent(transform, false);

        // 기본 실린더는 높이가 2입니다(스케일 1 = 반높이 1).
        column.transform.localScale = new Vector3(1.2f, height * 0.5f, 1.2f);
        column.transform.position = center + Vector3.up * (height * 0.5f);
        return column;
    }

    /// <summary>렌더러 월드 바운즈를 모읍니다. 렌더러가 없으면 크기 0을 돌려줍니다.</summary>
    private static Bounds MeasureBounds(GameObject prop, Vector3 center)
    {
        Renderer[] renderers = prop.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(center, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    /// <summary>
    /// 기둥 자리에 서 있던 사람을 밖으로 밀어냅니다.
    /// </summary>
    /// <remarks>
    /// 마을 중앙은 스폰 지점 한복판이라, 아침이 시작될 때 거기 서 있는 사람이 있을 수
    /// 있습니다. 기둥에는 콜라이더가 있어서(돌아가며 봐야 하므로 통과시키지 않습니다)
    /// 그대로 두면 돌 안에 갇힙니다. <c>CharacterController.Move</c>로 밀어내는 것은
    /// 위치를 직접 대입하는 것과 달리 벽을 뚫지 않습니다.
    /// </remarks>
    private void PushOutOccupants(Vector3 center)
    {
        Collider[] hits = Physics.OverlapSphere(
            center + Vector3.up, OccupantClearance, ~0, QueryTriggerInteraction.Ignore);

        HashSet<CharacterController> pushed = new HashSet<CharacterController>();
        foreach (Collider hit in hits)
        {
            CharacterController controller = hit.GetComponentInParent<CharacterController>();
            if (controller == null || !pushed.Add(controller)) continue;

            Vector3 away = controller.transform.position - center;
            away.y = 0f;

            // 정확히 중심에 서 있으면 방향이 없습니다. 아무 방향이나 골라 밀어냅니다.
            if (away.sqrMagnitude < 0.0001f) away = Vector3.forward;

            float distance = away.magnitude;
            controller.Move(away.normalized * (OccupantClearance - distance + 0.2f));
        }
    }

    private void OnDestroy()
    {
        ReviewRequested = null;
    }
}
