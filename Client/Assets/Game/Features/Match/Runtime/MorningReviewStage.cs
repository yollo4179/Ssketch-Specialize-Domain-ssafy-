using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아침 상호 평가 한 판을 진행합니다. 마을 한가운데 야외 전시장
/// (<see cref="ReviewGallery"/>)에 그 라운드의 그림을 걸고 전체 목록 평가 카드
/// (<see cref="UI_MorningReview"/>)는 그림 앞에서 E를 누르면 그 그림부터
/// 열 수 있습니다. 평가가 끝나면
/// 카메라가 그림을 하나씩 지나는 컷신(<see cref="EvaluationCutscene"/>)으로 점수를
/// 보여 줍니다.
/// </summary>
/// <remarks>
/// <para>
/// <c>PhaseController</c>가 직접 하지 않고 이 클래스를 두는 이유는, 페이즈 컨트롤러가
/// 이미 타이머·라운드·정산·HUD를 들고 있는 큰 컴포넌트이기 때문입니다
/// (<c>AGENTS.md</c> "하나의 큰 MonoBehaviour에 책임을 더하지 말 것"). 평가 화면의
/// 조립과 정리는 여기 한 곳에 모으고, 페이즈 컨트롤러는 열고 닫기만 부릅니다.
/// </para>
/// <para>
/// MonoBehaviour가 아닙니다 — 수명이 페이즈 컨트롤러에 매여 있고, 자체 Update가
/// 필요 없습니다. 씬 오브젝트(전시·컷신)의 소유권만 분명히 들고 있습니다.
/// </para>
/// </remarks>
public sealed class MorningReviewStage
{
    private readonly AppServices _services;

    private ReviewGallery _gallery;
    private EvaluationCutscene _cutscene;
    private UI_MorningReview _card;
    private string _prompt;
    private bool _completedRaised;
    private bool _showingResults;

    public MorningReviewStage(AppServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
    }

    /// <summary>걸린 그림을 전부 평가했습니다. 상위 흐름이 라운드를 넘깁니다.</summary>
    public event Action Completed;

    /// <summary>점수를 호스트로 보내는 통로입니다. 연결되지 않았으면 비어 있습니다.</summary>
    public event Action<PaintingReview> Submitted;

    /// <summary>그림이 걸려 있습니까.</summary>
    public bool IsOpen => _gallery != null;

    /// <summary>평가 카드가 화면에 열려 있습니까.</summary>
    public bool IsCardOpen => _card != null && _card.IsOpen;

    /// <summary>전시장에 걸린 그림 수입니다.</summary>
    public int SlotCount => _gallery != null ? _gallery.Stands.Count : 0;

    /// <summary>이 클라이언트가 점수를 낸 그림 수입니다.</summary>
    public int ReviewedCount => _gallery != null ? _gallery.ReviewedCount : 0;

    /// <summary>
    /// 마을 한가운데 전시장에 그림을 걸고 평가를 시작합니다. 걸 그림이 하나도 없으면
    /// 곧바로 <see cref="Completed"/>입니다 — 평가할 것이 없는데 아침 내내 기다릴 이유가
    /// 없습니다.
    /// </summary>
    public void Open(
        IReadOnlyList<PaintingReview> reviews,
        string prompt,
        int roundNumber)
    {
        Close();

        _prompt = prompt;
        _completedRaised = false;
        _showingResults = false;

        _gallery = ReviewGallery.Build(reviews, roundNumber);

        if (_gallery == null)
        {
            RaiseCompleted();
            return;
        }

        _gallery.ReviewRequested += OnReviewRequested;
    }

    /// <summary>전시와 카드를 치웁니다. 여러 번 불러도 안전합니다.</summary>
    public void Close()
    {
        CloseCard();
        _showingResults = false;

        if (_cutscene != null)
        {
            // 다 보지 못하고 끊겼으면 컷신이 남은 장수를 로그로 남깁니다 — 결과 페이즈
            // 길이를 정할 때 쓸 유일한 실측입니다.
            _cutscene.Stop();
            _cutscene = null;
        }

        if (_gallery != null)
        {
            _gallery.ReviewRequested -= OnReviewRequested;
            _gallery.Dismiss();
            _gallery = null;
        }
    }

    /// <summary>
    /// Dawn의 평가 입력만 끝냅니다. 걸린 그림은 EvaluateResult가 끝날 때까지 남겨
    /// 결과 화면(컷신)의 전시로 유지합니다.
    /// </summary>
    /// <remarks>
    /// <b>컷신은 여기서 열지 않습니다.</b> 입력을 닫는 시점(2906 Transition)은 서버가
    /// 전원의 TransitionReady 를 기다리는 중이라 <b>아직 집계 전</b>이고, 그때 컷신을
    /// 열면 점수도 평도 없어 "집계 중..." 만 띄운 채 시작합니다. 여는 것은 집계 결과
    /// (2301)가 도착한 뒤인 <see cref="PlayResultCutscene"/> 입니다.
    /// </remarks>
    public void EndEvaluation()
    {
        CloseCard();
        if (_gallery == null) return;

        _gallery.ReviewRequested -= OnReviewRequested;
        _gallery.SetInteractionEnabled(false);
    }

    /// <summary>
    /// 점수가 공개되는 순간을 화면에 보여 줍니다. 이것이 없으면 결과 페이즈 동안
    /// 전시장이 그대로 서 있을 뿐이라 아무 일도 안 일어난 것으로 보입니다.
    /// </summary>
    /// <remarks>
    /// 서버는 EvaluationResult 에 들어가면서 <b>2301(집계 결과)을 먼저</b> 보내고 그
    /// 다음에 2904(PhaseStart)를 보냅니다. 그래서 2904 에서 부르면 점수와 평이 이미
    /// 도착해 있습니다.
    ///
    /// 이미 돌고 있으면 다시 만들지 않습니다 — 두 번 만들면 앞의 컷신이 참조를 잃은 채
    /// 화면에 계속 그려집니다.
    /// </remarks>
    public void PlayResultCutscene()
    {
        OpenResultCutscene(null);
    }

    private void OpenResultCutscene(ReviewStand startingStand)
    {
        if (_cutscene != null) return;
        if (_gallery == null) return;

        _showingResults = true;
        _gallery.ReviewRequested -= OnReviewRequested;
        _gallery.ReviewRequested += OnReviewRequested;
        _gallery.SetResultInteraction(true);
        int roomPlayerCount = _services.Room?.Current?.PlayerCount ?? 0;
        _cutscene = EvaluationCutscene.Play(_gallery.Stands, roomPlayerCount, startingStand);
        if (_cutscene != null) _cutscene.CloseRequested += CloseResultCutscene;
    }

    private void CloseResultCutscene()
    {
        if (_cutscene == null) return;
        _cutscene.CloseRequested -= CloseResultCutscene;
        _cutscene.Stop();
        _cutscene = null;
    }

    private void OnReviewRequested(ReviewStand stand)
    {
        if (stand == null || stand.Review == null) return;

        if (_showingResults)
        {
            OpenResultCutscene(stand);
            return;
        }

        ShowCard(stand.Review);
    }

    private void OpenFirstCard()
    {
        if (_gallery == null || _gallery.Stands.Count == 0) return;

        for (int i = 0; i < _gallery.Stands.Count; i++)
        {
            PaintingReview review = _gallery.Stands[i].Review;
            if (review == null) continue;

            ShowCard(review);
            return;
        }
    }

    private void ShowCard(PaintingReview review)
    {
        if (review == null || review.Painting == null) return;

        EnsureCard();
        if (_card == null) return;

        _services.UI.Open<UI_MorningReview>();
        _card.BeginReview(review, _prompt, GameInstance.Instance.Services.UserProfile.Nickname);
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>
    /// F3 디버그 토글에서 이미 만들어진 평가 목록만 읽어 카드를 엽니다. 그림·평가 목록·
    /// 전시장을 새로 만들거나 배치를 바꾸지 않습니다.
    /// </summary>
    public bool OpenCardForTesting(
        IReadOnlyList<PaintingReview> reviews,
        string prompt)
    {
        if (_gallery != null)
        {
            OpenFirstCard();
            return IsCardOpen;
        }

        List<PaintingReview> ordered = ReviewGallery.OrderSlots(reviews);
        for (int i = ordered.Count - 1; i >= 0; i--)
        {
            if (ordered[i] == null || ordered[i].Painting == null) ordered.RemoveAt(i);
        }

        if (ordered.Count > 4) ordered.RemoveRange(4, ordered.Count - 4);
        if (ordered.Count == 0) return false;

        _prompt = prompt;
        ShowCard(ordered[0]);
        return IsCardOpen;
    }

    /// <summary>F3 디버그 토글에서 전시는 유지하고 카드만 닫습니다.</summary>
    public void CloseCardForTesting() => CloseCard();
#endif

    /// <summary>
    /// 평가 카드를 처음 쓸 때 만들어 UI 시스템에 등록합니다. <c>InGameEntryPoint</c>가
    /// 상호작용 프롬프트를 다루는 것과 같은 절차입니다(Prefab 생성 → RegisterAll → Open).
    /// </summary>
    private void EnsureCard()
    {
        if (_card != null) return;

        GameObject cardObject = _services.Prefabs.Create(ePrefabId.MORNING_REVIEW);
        UI_MorningReview card = cardObject.GetComponent<UI_MorningReview>();
        if (card == null)
        {
            UnityEngine.Object.Destroy(cardObject);
            throw new InvalidOperationException(
                "MORNING_REVIEW 프리팹에 UI_MorningReview 컴포넌트가 없습니다.");
        }

        try
        {
            // 등록이 끝난 뒤에만 필드에 보관합니다. 등록 중 예외가 나도 다음 호출이
            // 초기화되지 않은 카드를 정상 카드로 오인하지 않아야 합니다.
            _services.UI.RegisterAll(new List<UIBase> { card });
            card.Submitted += OnCardSubmitted;
            card.CloseRequested += CloseCard;
            _card = card;
        }
        catch
        {
            // RegisterAll이 초기화 뒤 실패하는 경우까지 포함해 부분 등록을 되돌립니다.
            _services.UI.Unregister(card);
            UnityEngine.Object.Destroy(cardObject);
            throw;
        }
    }

    private void OnCardSubmitted(PaintingReview review)
    {
        // 점수를 먼저 내보낸 뒤 카드를 닫습니다. 다른 그림은 해당 전시물 앞에서 다시
        // 상호작용해야 하며, 이미 평가한 그림도 같은 방법으로 다시 열어 수정합니다.
        Submitted?.Invoke(review);
        CloseCard();

        if (_gallery != null && _gallery.AllReviewed) RaiseCompleted();
    }

    private void CloseCard()
    {
        if (_card == null || !_card.IsOpen) return;
        _services.UI.Close<UI_MorningReview>();
    }

    /// <summary>
    /// <see cref="Completed"/>는 한 번만 발생시킵니다. 구독자가 라운드를 넘기므로,
    /// 두 번 부르면 라운드가 두 칸 넘어갑니다.
    /// </summary>
    private void RaiseCompleted()
    {
        if (_completedRaised) return;

        _completedRaised = true;
        Completed?.Invoke();
    }

    /// <summary>페이즈 컨트롤러가 파괴될 때 카드의 등록과 구독을 함께 정리합니다.</summary>
    public void Dispose()
    {
        Close();

        if (_card != null)
        {
            _card.Submitted -= OnCardSubmitted;
            _card.CloseRequested -= CloseCard;
            _services.UI.Unregister(_card);
            UnityEngine.Object.Destroy(_card.gameObject);
            _card = null;
        }

        Completed = null;
        Submitted = null;
    }
}
