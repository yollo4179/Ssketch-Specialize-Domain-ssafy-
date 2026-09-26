using System;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 그림 한 장을 판정해 달라는 요청입니다.
///
/// 벡터 원본(<c>PaintStroke</c> 리스트)이 아니라 <b>PNG 바이트</b>를 보냅니다. 판정하는
/// 쪽은 사람이 보는 것과 같은 결과물을 봐야 하고, 스트로크 목록을 해석하게 만들면 붓
/// 종류가 늘어날 때마다 판정기까지 고쳐야 하기 때문입니다.
/// </summary>
public readonly struct ArtworkEvaluationRequest
{
    public ArtworkEvaluationRequest(string promptText, byte[] pngBytes,
        ulong artworkIdentifier = 0UL, int roundIndex = 0, string personaId = null)
    {
        PromptText = promptText;
        PngBytes = pngBytes;
        ArtworkIdentifier = artworkIdentifier;
        RoundIndex = roundIndex;
        PersonaId = personaId ?? string.Empty;
    }

    /// <summary>이 그림을 채점할 AI 평가자 페르소나 id 입니다(<c>AiJudgePersonas</c>).
    /// 비어 있으면 판정 서버의 기본 규칙으로 채점합니다. 기기 내 판정기는 쓰지 않습니다.</summary>
    public string PersonaId { get; }

    /// <summary>이번 라운드의 주제입니다(<c>RoundPrompt.Text</c>, 예: "새콤한 고양이").
    /// 4인이 같은 주제를 봐야 하므로 씨앗으로 뽑힌 문장 그대로를 넘깁니다.</summary>
    public string PromptText { get; }

    /// <summary>캔버스를 그대로 인코딩한 PNG입니다.</summary>
    public byte[] PngBytes { get; }

    /// <summary>그림을 <b>그린 사람</b>의 PlayerId입니다. 도둑질 때문에 그린 사람과 집
    /// 주인이 달라질 수 있는데, 작품의 정체성은 그린 사람 쪽이 라운드 내내 고정됩니다
    /// (<c>EVALUATION_ROUND_CONTRACT.md</c> 안건 9). 로그 대조용이며 판정에는 쓰이지
    /// 않습니다.</summary>
    public ulong ArtworkIdentifier { get; }

    public int RoundIndex { get; }

    public bool IsValid =>
        !string.IsNullOrWhiteSpace(PromptText) && PngBytes != null && PngBytes.Length > 0;
}

/// <summary>
/// 판정 한 건의 결과입니다.
///
/// <b>실패를 점수 0점으로 표현하지 않습니다.</b> 서버가 죽었거나 시간이 초과된 것과,
/// 판정기가 실제로 "백지라 0점"이라고 답한 것은 완전히 다른 사건인데, 둘을 같은 값으로
/// 뭉치면 화면이 플레이어에게 거짓말을 하게 됩니다. 실패는 <see cref="IsSuccess"/>가
/// false이고 <see cref="FailureReason"/>에 이유가 들어옵니다.
///
/// 이름이 <c>…Result</c>가 아닌 이유: <c>ArtworkEvaluationResult</c>는 2301 패킷이 쓰는
/// 이름입니다(<c>ReviewMessages.cs</c> — 사람들이 준 점수의 평균과 한 줄 평 목록).
/// 그쪽은 <b>여러 사람의 집계</b>, 이쪽은 <b>판정기 한 번의 판단</b>이라 실제로 다른
/// 것이므로 이름을 갈랐습니다.
/// </summary>
public sealed class ArtworkVerdict
{
    private ArtworkVerdict(bool isSuccess, int score, bool matched, string seen,
        string comment, string source, int elapsedMilliseconds, string failureReason)
    {
        IsSuccess = isSuccess;
        Score = score;
        Matched = matched;
        Seen = seen ?? string.Empty;
        Comment = comment ?? string.Empty;
        Source = source ?? string.Empty;
        ElapsedMilliseconds = elapsedMilliseconds;
        FailureReason = failureReason ?? string.Empty;
    }

    public bool IsSuccess { get; }

    /// <summary>0~10 정수입니다. 상호평가와 같은 눈금을 씁니다
    /// (<c>EvaluationProtocol.MaximumScore</c>).</summary>
    public int Score { get; }

    /// <summary>주제를 알아볼 수 있다고 판정했는지입니다. 점수만으로는 "6점이 맞힌
    /// 것인지 애매한 것인지"를 화면이 구분할 수 없어 따로 받습니다.</summary>
    public bool Matched { get; }

    /// <summary>판정기가 그림에서 실제로 알아본 것입니다. 비어 있을 수 있습니다.</summary>
    public string Seen { get; }

    /// <summary>한 줄 평입니다. UTF-8 120바이트를 넘지 않습니다
    /// (<c>EvaluationProtocol.MaximumCommentByteLength</c>).</summary>
    public string Comment { get; }

    /// <summary>어디서 나온 점수인가 — <c>gms</c> · <c>mock</c> · <c>coverage</c>.
    /// 개발 중 "지금 보고 있는 점수가 진짜 AI 판정인가"를 화면과 로그에서 구분하기
    /// 위한 값입니다.</summary>
    public string Source { get; }

    public int ElapsedMilliseconds { get; }

    public string FailureReason { get; }

    public static ArtworkVerdict Success(int score, bool matched, string seen,
        string comment, string source, int elapsedMilliseconds) =>
        new ArtworkVerdict(true, score, matched, seen, comment, source,
            elapsedMilliseconds, string.Empty);

    public static ArtworkVerdict Failure(string reason, int elapsedMilliseconds = 0) =>
        new ArtworkVerdict(false, 0, false, string.Empty, string.Empty,
            string.Empty, elapsedMilliseconds, reason);
}

/// <summary>
/// 그림을 판정해 점수를 내는 경계입니다. 구현은 <c>Infrastructure/AI</c>에 있고,
/// 부르는 쪽은 그것이 외부 AI인지 로컬 대체값인지 몰라야 합니다
/// (<c>LIRI_FINAL_ARCHITECTURE.md</c> §15).
/// </summary>
public interface IArtworkEvaluationService
{
    /// <summary>판정합니다. 전송 실패·시간 초과는 예외가 아니라 실패 결과로 돌아옵니다 —
    /// 아침 페이즈는 60초짜리라 예외를 잡아 화면을 멈출 여유가 없기 때문입니다.</summary>
    Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
        CancellationToken cancellationToken = default);
}
