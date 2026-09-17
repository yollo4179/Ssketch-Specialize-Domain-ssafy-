using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아침 평가를 위해 마을 한가운데 야외 전시장에 그 라운드의 그림을 겁니다. 각 그림 앞에
/// <see cref="ReviewStand"/>를 두어 다가온 사람이 그 자리에서 점수와 한줄평을 남깁니다.
///
/// 예전에는 아침이 시작되면 전체 화면 슬라이드쇼가 떴고, 그다음에는 마을 한가운데 전시
/// 기둥을 세웠습니다. 지금은 <b>상설 전시장</b>입니다 — 평가가 마을 안에서 일어나는 일이
/// 되고, 어느 그림을 볼지 사람이 고르고, 다른 사람이 어느 그림 앞에 서 있는지가 보입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>전시장은 이 클래스가 세우지 않습니다.</b> 갤러리는 씬 시작에 이미 서 있고
/// (<see cref="EvaluationGalleryBootstrap"/>), 여기서는 <b>걸기만</b> 합니다. 기둥 시절에는
/// 평가가 시작될 때 기둥을 세우면서 그 자리에 있던 사람을 밀어내야 했는데, 상설물이 되면서
/// 그 문제가 사라졌습니다.
/// </para>
/// <para>
/// <b>자리는 갤러리가 정합니다.</b> 전시 벽에 걸린 장식 액자
/// (<c>Frames/Frame_NN</c>)가 곧 슬롯입니다. 좌표를 여기서 다시 계산하지 않고 그 자리를
/// 그대로 쓰므로, 프리팹에서 액자를 옮기면 그림도 따라갑니다 — 두 곳에 같은 수치를 두면
/// 한쪽만 고쳐질 자리가 됩니다. 그림이 걸린 슬롯의 장식 액자는 가립니다.
/// </para>
/// <para>
/// <b>자리 순서는 씨앗으로 정합니다.</b> <c>MatchDirector.LockOwnership</c>이 만드는
/// 평가 목록은 <c>FindObjectsByType</c> 순서라 클라이언트마다 다를 수 있는데, 그대로
/// 걸면 같은 "왼쪽 첫 그림"이 사람마다 다른 작품이 됩니다. 그래서 먼저 결정적으로
/// 정렬한 뒤(<see cref="CompareIdentity"/>) 라운드 씨앗으로 섞습니다 — 넷이 같은 순열을
/// 보고, 순열은 라운드마다 바뀝니다.
/// </para>
/// <para>
/// 섞는 이유는 익명성입니다. 정렬 순서를 그대로 쓰면 같은 사람의 그림이 매 라운드 같은
/// 자리에 걸려, 세 라운드만 지나면 누가 어느 그림인지 맞출 수 있습니다.
/// </para>
/// <para>
/// 그림은 갤러리의 자식으로 붙이지 않고 자리만 잡아 줍니다. 자식으로 넣으면 전시를 접을 때
/// 함께 사라지는데, 아침이 끝날 때 <c>PhaseController</c>가 정산과
/// <c>MatchResultBuilder.CaptureRoundBest</c>를 먼저 하고 나서 그림을 다루기 때문입니다.
/// </para>
/// </remarks>
public sealed class ReviewGallery : MonoBehaviour
{
    /// <summary>전시장 루트의 이름입니다 (<see cref="EvaluationGalleryBootstrap"/>가 붙입니다).</summary>
    private const string GalleryRootName = "EvaluationGallery";

    /// <summary>장식 액자가 모여 있는 자식 이름입니다.</summary>
    private const string FramesChildName = "Frames";

    /// <summary>그림을 거는 슬롯 수입니다 — 참가자 한 사람당 한 점.</summary>
    public const int SlotCount = 4;

    /// <summary>그림을 장식 액자보다 얼마나 앞에 걸지(m). 겹쳐 두면 z-파이팅이 납니다.</summary>
    private const float FrameClearance = 0.02f;

    private readonly List<ReviewStand> _stands = new List<ReviewStand>();

    /// <summary>그림이 걸려 가려 둔 장식 액자입니다. 전시를 접을 때 되돌립니다.</summary>
    private readonly List<GameObject> _hiddenFrames = new List<GameObject>();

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
    /// 그 라운드의 그림을 전시장에 겁니다. 걸 그림이 하나도 없으면 아무것도 만들지 않고
    /// null을 돌려줍니다 — 빈 전시는 "평가할 것이 없다"를 잘못 전달합니다.
    /// </summary>
    /// <param name="slotSeed">자리 순열의 씨앗입니다. 넷이 같은 값을 써야 합니다.</param>
    public static ReviewGallery Build(
        IReadOnlyList<PaintingReview> reviews,
        uint slotSeed,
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

                // 슬롯 제한보다 먼저 현재 라운드만 남겨야 합니다. 이 순서가 뒤집히면 이전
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
            LogPrinter.LogWarning(
                $"[ReviewGallery] {roundNumber}라운드 게시에서 다른 라운드 그림 " +
                $"{rejectedRoundCount}점을 제외했습니다.");
        }

        if (hangable.Count == 0) return null;

        // 입력이 잘못 슬롯 수를 넘더라도 식별 순서상 앞의 넷만 결정적으로 남깁니다.
        hangable.Sort(CompareIdentity);
        if (hangable.Count > SlotCount)
        {
            LogPrinter.LogError(
                $"[ReviewGallery] 현재 라운드 그림이 {hangable.Count}점입니다. " +
                $"슬롯 {SlotCount}개만 쓰고 나머지는 걸지 않습니다.");
            hangable.RemoveRange(SlotCount, hangable.Count - SlotCount);
        }

        List<Transform> slots = FindSlots();
        if (slots.Count == 0)
        {
            // 전시장이 없으면 걸 곳이 없습니다. 조용히 넘어가면 아침이 통째로 사라지므로
            // 크게 남깁니다 — PrefabCatalog 등록이나 씬 부트스트랩을 봐야 합니다.
            LogPrinter.LogError(
                "[ReviewGallery] 마을에 평가 전시장이 없어 그림을 걸지 못했습니다. "
                + "EvaluationGalleryBootstrap 이 씬 시작에 불렸는지 확인하십시오.");
            return null;
        }

        List<PaintingReview> ordered = OrderSlots(hangable, slotSeed);

        GameObject root = new GameObject("ReviewGallery");
        ReviewGallery gallery = root.AddComponent<ReviewGallery>();

        for (int i = 0; i < ordered.Count && i < slots.Count; i++)
        {
            Transform slot = slots[i];

            // 장식 액자 자리에 진짜 그림을 겁니다. 살짝 앞으로 빼 겹치지 않게 하고,
            // 그 자리의 장식은 가립니다 — 둘이 겹쳐 보이면 그림이 두 장으로 읽힙니다.
            Vector3 position = slot.position - slot.forward * FrameClearance;
            gallery.HideDecorativeFrame(slot.gameObject);

            ReviewStand stand = ReviewStand.Attach(
                root.transform, position, slot.rotation, ordered[i], i + 1);
            stand.Selected += gallery.OnStandSelected;
            gallery._stands.Add(stand);

            // 원장을 건드리지 않고 화면만 옮깁니다 — 소유권은 밤이 끝날 때 이미
            // 확정됐고(LockOwnership), 여기서 다시 정하면 두 값이 어긋납니다.
            ordered[i].Painting.ApplyEvaluationPlacement(stand.transform);
            LogPrinter.Log(LogTag.ReviewGallery,
                $"[ReviewGallery] slot={i + 1} round={ordered[i].RoundNumber} " +
                $"paintingId={ordered[i].Painting.PaintingId} " +
                $"canvasId={ordered[i].Painting.CanvasId}");
        }

        return gallery;
    }

    /// <summary>
    /// 전시 벽의 장식 액자를 슬롯으로 씁니다. 이름 순서(<c>Frame_00</c>, <c>Frame_01</c> …)가
    /// 곧 왼쪽부터의 자리 순서입니다.
    /// </summary>
    private static List<Transform> FindSlots()
    {
        var slots = new List<Transform>();

        GameObject gallery = GameObject.Find(GalleryRootName);
        if (gallery == null) return slots;

        Transform frames = gallery.transform.Find(FramesChildName);
        if (frames == null) return slots;

        for (int i = 0; i < frames.childCount; i++) slots.Add(frames.GetChild(i));
        return slots;
    }

    private void HideDecorativeFrame(GameObject frame)
    {
        if (frame == null || !frame.activeSelf) return;

        frame.SetActive(false);
        _hiddenFrames.Add(frame);
    }

    /// <summary>
    /// 전시를 접습니다. <b>걸려 있던 그림은 그대로 둡니다</b>(정산이 아직 남았습니다).
    /// 가려 둔 장식 액자는 되돌립니다 — 안 되돌리면 다음 라운드에 빈 벽이 보입니다.
    /// </summary>
    public void Dismiss()
    {
        foreach (ReviewStand stand in _stands)
        {
            if (stand != null) stand.Selected -= OnStandSelected;
        }

        _stands.Clear();
        ReviewRequested = null;

        foreach (GameObject frame in _hiddenFrames)
        {
            if (frame != null) frame.SetActive(true);
        }

        _hiddenFrames.Clear();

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
}
