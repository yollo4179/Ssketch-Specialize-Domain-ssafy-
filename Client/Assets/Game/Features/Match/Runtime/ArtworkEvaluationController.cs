using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 한 라운드의 그림들을 AI 판정기에 보내 점수를 채웁니다.
/// (<c>LIRI_FINAL_ARCHITECTURE.md</c> §15가 이 이름으로 자리를 지정해 둔 클래스입니다.)
///
/// 아침 평가가 열릴 때 한 번 돌고, 결과는 각 <see cref="PaintingReview"/>에 들어갑니다.
/// 점수 반영은 <see cref="PaintingReview.CombinedRoundScore"/>가 하고, 화면 표기는
/// 평가 UI가 합니다 — 이 클래스는 "누구의 그림을 어떤 주제로 언제 보내는가"만 맡습니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>인코딩은 전부 먼저, 전송은 동시에</b> 합니다. 텍스처를 읽는 일은 메인 스레드에서만
/// 되지만 HTTP 대기는 아니므로, 네 장을 차례로 보내면 4초가 걸리고 동시에 보내면 1초에
/// 끝납니다. 아침 페이즈가 60초라 이 차이가 화면 연출에 그대로 드러납니다.
/// </para>
/// <para>
/// <b>알려진 한계 — 4인이 각자 판정합니다.</b> 지금은 클라이언트마다 자기 판정기를 불러
/// 점수를 채우므로, 같은 그림에 서로 다른 점수가 나오면 순위가 사람마다 갈립니다.
/// 측정에서는 같은 그림 3회가 같은 점수였지만(temperature 0.2), "거대한" 같은 크기
/// 형용사는 ±3까지 흔들린 적이 있습니다. 근본 해결은 호스트만 판정하고 결과를 방에
/// 뿌리는 것이며 <b>새 패킷이 필요해 역할 A와 합의해야 합니다</b>
/// (2300번대 다음 번호 또는 2710 변경 kind 17).
/// </para>
/// </remarks>
public sealed class ArtworkEvaluationController
{
    private readonly IArtworkEvaluationService _service;
    private readonly int _maximumImageSize;

    public ArtworkEvaluationController(IArtworkEvaluationService service,
        int maximumImageSize = ArtworkPngEncoder.DefaultMaximumSize)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _maximumImageSize = maximumImageSize;
    }

    /// <summary>마지막으로 돌린 판정에서 성공한 건수입니다. 화면이 "AI 판정 3/4"처럼
    /// 진행을 보여줄 수 있게 남깁니다.</summary>
    public int LastSucceededCount { get; private set; }

    public int LastRequestedCount { get; private set; }

    /// <summary>마지막 실패 이유입니다. 전부 성공했으면 비어 있습니다.</summary>
    public string LastFailureReason { get; private set; } = string.Empty;

    /// <summary>라운드의 그림들을 판정해 각 <see cref="PaintingReview"/>에 채웁니다.
    /// 이미 AI 점수가 있는 그림은 다시 보내지 않습니다 — 아침 화면이 여러 번 열려도
    /// 크레딧을 두 번 쓰지 않습니다.</summary>
    /// <param name="reviews">이번 라운드 평가 목록.</param>
    /// <param name="promptText">이번 라운드 주제(<c>RoundPrompt.Text</c>). 비어 있으면
    /// 판정하지 않습니다 — 주제 없이 낸 점수는 근거가 없습니다.</param>
    /// <param name="personaId">이 라운드를 채점할 AI 평가자 페르소나 id 입니다
    /// (<see cref="AiJudgePersonas"/>). 라운드 안의 모든 그림을 같은 페르소나가 봅니다.</param>
    public async Task EvaluateRoundAsync(IReadOnlyList<PaintingReview> reviews,
        string promptText, CancellationToken cancellationToken = default, string personaId = null)
    {
        LastSucceededCount = 0;
        LastRequestedCount = 0;
        LastFailureReason = string.Empty;

        if (reviews == null || reviews.Count == 0)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(promptText) || promptText == RoundPrompt.MissingPoolText)
        {
            LastFailureReason = "주제가 없어 판정하지 않았습니다";
            LogPrinter.LogWarning("[Evaluation][AI] " + LastFailureReason);
            return;
        }

        // 1단계 — 메인 스레드에서 전부 인코딩합니다.
        var targets = new List<PaintingReview>();
        var requests = new List<ArtworkEvaluationRequest>();

        foreach (PaintingReview review in reviews)
        {
            if (review == null || review.HasAiScore)
            {
                continue;
            }

            byte[] png = EncodePainting(review);
            if (png == null)
            {
                LogPrinter.LogWarning(
                    $"[Evaluation][AI] {review.ArtistLabel}의 그림에서 캔버스를 찾지 못해 건너뜁니다.");
                continue;
            }

            targets.Add(review);
            requests.Add(new ArtworkEvaluationRequest(
                promptText, png, review.TargetPlayerIdentifier, review.RoundNumber, personaId));

            SaveSentImage(png, promptText, review);
        }

        if (targets.Count == 0)
        {
            return;
        }

        LastRequestedCount = targets.Count;

        // 2단계 — 동시에 보냅니다.
        var calls = new Task<ArtworkVerdict>[targets.Count];
        for (int index = 0; index < targets.Count; index++)
        {
            calls[index] = _service.EvaluateAsync(requests[index], cancellationToken);
        }

        ArtworkVerdict[] verdicts;
        try
        {
            verdicts = await Task.WhenAll(calls);
        }
        catch (Exception error)
        {
            // EvaluateAsync는 실패를 결과로 돌려주도록 되어 있지만, 예외가 새어 나와도
            // 아침 페이즈가 멈추지는 않아야 합니다.
            LastFailureReason = error.Message;
            LogPrinter.LogError("[Evaluation][AI] 판정 중 예외: " + error);
            return;
        }

        // 3단계 — 결과를 채웁니다.
        for (int index = 0; index < targets.Count; index++)
        {
            ArtworkVerdict verdict = verdicts[index];
            PaintingReview review = targets[index];

            if (review.ApplyAiVerdict(verdict))
            {
                LastSucceededCount++;
                LogPrinter.Log(LogTag.Evaluation,
                    $"[Evaluation][AI] {review.ArtistLabel} score={verdict.Score} " +
                    $"matched={verdict.Matched} source={verdict.Source} " +
                    $"{verdict.ElapsedMilliseconds}ms seen='{verdict.Seen}'");
            }
            else
            {
                string reason = verdict != null ? verdict.FailureReason : "결과 없음";
                LastFailureReason = reason;
                LogPrinter.LogWarning(
                    $"[Evaluation][AI] {review.ArtistLabel} 판정 실패: {reason}");
            }
        }
    }

    /// <summary>
    /// 판정기에 <b>실제로 보낸</b> 그림을 파일로 남깁니다
    /// (<c>AiService/eval/samples/</c>). 개발 중에만 씁니다.
    /// </summary>
    /// <remarks>
    /// 점수가 이상할 때 "판정기가 못 알아본 것"인지 "우리가 엉뚱한 그림(예: 백지)을
    /// 보낸 것"인지는 <b>보낸 그림을 보지 않으면 구분할 수 없습니다.</b> 실제로 한 번
    /// 백지를 보내 0점을 받은 적이 있어서 남깁니다.
    ///
    /// 저장 실패는 무시합니다 — 판정을 방해할 이유가 없습니다.
    /// </remarks>
    private static void SaveSentImage(byte[] png, string promptText, PaintingReview review)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        try
        {
            var assets = new System.IO.DirectoryInfo(Application.dataPath);
            string repositoryRoot = assets.Parent?.Parent?.FullName;
            if (string.IsNullOrEmpty(repositoryRoot)) return;

            string directory = System.IO.Path.Combine(
                repositoryRoot, "AiService", "eval", "samples");
            System.IO.Directory.CreateDirectory(directory);

            string safePrompt = (promptText ?? "주제없음").Replace(' ', '_');
            foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
            {
                safePrompt = safePrompt.Replace(invalid, '_');
            }

            string fileName =
                $"{DateTime.Now:yyyyMMdd-HHmmss}_R{review.RoundNumber}_{safePrompt}_" +
                $"{review.ArtistLabel}.png";

            System.IO.File.WriteAllBytes(
                System.IO.Path.Combine(directory, fileName), png);
        }
        catch (Exception)
        {
            // 부수 기능입니다.
        }
#endif
    }

    /// <summary>그림에서 캔버스 텍스처를 찾아 PNG로 만듭니다.</summary>
    /// <remarks><see cref="PaintingSurface"/>는 바뀐 픽셀을 <c>LateUpdate</c>에서
    /// 올리므로, <b>붓질이 끝난 다음 프레임 이후</b>에 불러야 합니다. 아침 페이즈로
    /// 넘어가는 시점이면 이미 여러 프레임이 지난 뒤라 안전합니다.</remarks>
    private byte[] EncodePainting(PaintingReview review)
    {
        if (review.Painting == null)
        {
            return null;
        }

        PaintingSurface surface = review.Painting.GetComponentInChildren<PaintingSurface>(true);
        if (surface == null || surface.Texture == null)
        {
            return null;
        }

        return ArtworkPngEncoder.Encode(surface.Texture, _maximumImageSize);
    }
}
