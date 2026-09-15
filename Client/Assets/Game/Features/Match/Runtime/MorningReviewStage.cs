using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 아침 상호 평가 한 판을 진행합니다. 마을 한가운데 야외 전시장
/// (<see cref="ReviewGallery"/>)에 그 라운드의 그림을 걸고, 사람이 어느 그림 앞에서 E를
/// 누르면 그 그림의 평가 카드(<see cref="UI_MorningReview"/>)를 엽니다. 평가가 끝나면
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

    /// <summary>전시장에 걸린 그림 수입니다.</summary>
    public int SlotCount => _gallery != null ? _gallery.Stands.Count : 0;

    /// <summary>이 클라이언트가 점수를 낸 그림 수입니다.</summary>
    public int ReviewedCount => _gallery != null ? _gallery.ReviewedCount : 0;

    /// <summary>
    /// 마을 한가운데 전시장에 그림을 걸고 평가를 시작합니다. 걸 그림이 하나도 없으면
    /// 곧바로 <see cref="Completed"/>입니다 — 평가할 것이 없는데 아침 내내 기다릴 이유가
    /// 없습니다.
    /// </summary>
    /// <param name="slotSeed">자리 순열의 씨앗입니다(넷이 같은 값을 써야 합니다).</param>
    public void Open(
        IReadOnlyList<PaintingReview> reviews,
        string prompt,
        uint slotSeed,
        int roundNumber)
    {
        Close();

        _prompt = prompt;
        _completedRaised = false;

        _gallery = ReviewGallery.Build(reviews, slotSeed, roundNumber);

        if (_gallery == null)
        {
            RaiseCompleted();
            return;
        }

        _gallery.ReviewRequested += OnReviewRequested;

        AlarmToast.Show(
            "마을 한가운데 전시장에 오늘의 그림이 걸렸습니다 — 다가가 E로 평가하세요.");
    }

    /// <summary>전시와 카드를 치웁니다. 여러 번 불러도 안전합니다.</summary>
    public void Close()
    {
        CloseCard();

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
    public void EndEvaluation()
    {
        CloseCard();
        if (_gallery == null) return;

        _gallery.ReviewRequested -= OnReviewRequested;
        _gallery.SetInteractionEnabled(false);

        // 점수가 공개되는 순간을 화면에 보여 줍니다. 이것이 없으면 결과 페이즈 동안
        // 전시장이 그대로 서 있을 뿐이라 아무 일도 안 일어난 것으로 보입니다.
        _cutscene = EvaluationCutscene.Play(_gallery.Stands);
    }

    private void OnReviewRequested(ReviewStand stand)
    {
        if (stand == null || stand.Review == null) return;

        EnsureCard();
        if (_card == null) return;

        _services.UI.Open<UI_MorningReview>();
        _card.BeginReview(stand.Review, _prompt, stand.SlotNumber, SlotCount);
    }

    /// <summary>
    /// 평가 카드를 처음 쓸 때 만들어 UI 시스템에 등록합니다. <c>InGameEntryPoint</c>가
    /// 상호작용 프롬프트를 다루는 것과 같은 절차입니다(Prefab 생성 → RegisterAll → Open).
    /// </summary>
    private void EnsureCard()
    {
        if (_card != null) return;

        GameObject cardObject = _services.Prefabs.Create(ePrefabId.MORNING_REVIEW);
        _card = cardObject.GetComponent<UI_MorningReview>();
        if (_card == null)
        {
            throw new InvalidOperationException(
                "MORNING_REVIEW 프리팹에 UI_MorningReview 컴포넌트가 없습니다.");
        }

        _services.UI.RegisterAll(new List<UIBase> { _card });
        _card.Submitted += OnCardSubmitted;
        _card.CloseRequested += CloseCard;
    }

    private void OnCardSubmitted(PaintingReview review)
    {
        // 점수를 먼저 내보내고 카드를 닫습니다 — 닫기가 먼저면 이 프레임에 라운드가
        // 넘어가는 경로(마지막 한 장)에서 제출이 묻힙니다.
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

    /// <summary>페이즈 컨트롤러가 파괴될 때 구독을 끊습니다.</summary>
    public void Dispose()
    {
        Close();

        if (_card != null)
        {
            _card.Submitted -= OnCardSubmitted;
            _card.CloseRequested -= CloseCard;
            _card = null;
        }

        Completed = null;
        Submitted = null;
    }
}
