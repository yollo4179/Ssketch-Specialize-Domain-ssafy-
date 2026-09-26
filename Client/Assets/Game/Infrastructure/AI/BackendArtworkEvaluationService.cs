using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 우리 판정 프록시(<c>AiService/server.py</c>)에 그림을 보내 점수를 받아 옵니다.
/// 프록시가 GMS Key를 들고 외부 비전 모델을 부릅니다 —
/// <c>Drawing → Backend 클라이언트 → 우리 서버 → 외부 AI API</c>
/// (<c>Client/Docs/PROJECT_STRUCTURE.md</c>).
///
/// 실패했을 때 <b>대체 점수를 여기서 만들지 않습니다.</b> 무엇을 대신 보여 줄지는
/// 게임 규칙이지 인프라의 판단이 아니고, 여기서 조용히 숫자를 지어내면 화면에는
/// 판정이 된 것처럼 보이면서 실제로는 아무도 그림을 본 적이 없는 상태가 됩니다.
/// 대체값이 필요하면 <see cref="CoverageArtworkEvaluationService"/>를 함께 쓰십시오.
/// </summary>
public sealed class BackendArtworkEvaluationService : IArtworkEvaluationService
{
    private readonly BackendApiClient _client;
    private readonly string _evaluateUrl;

    public BackendArtworkEvaluationService(BackendApiClient client, string baseUrl)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));

        string trimmed = string.IsNullOrWhiteSpace(baseUrl)
            ? "http://127.0.0.1:8765"
            : baseUrl.TrimEnd('/');
        _evaluateUrl = trimmed + "/evaluate";
    }

    public async Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!request.IsValid)
        {
            return ArtworkVerdict.Failure("주제나 그림이 비어 있습니다");
        }

        var payload = new EvaluateRequestPayload
        {
            promptText = request.PromptText,
            imagePngBase64 = Convert.ToBase64String(request.PngBytes),
            artworkId = request.ArtworkIdentifier.ToString(),
            roundIndex = request.RoundIndex,
            // 판정 서버가 이 페르소나의 기준(0~5점)으로 채점해 0.5점 단위로 돌려줍니다.
            persona = request.PersonaId,
        };

        BackendResponse response = await _client.PostJsonAsync(
            _evaluateUrl, JsonUtility.ToJson(payload), cancellationToken);

        if (!response.Reached)
        {
            return ArtworkVerdict.Failure(response.FailureReason);
        }

        if (!response.IsSuccess)
        {
            return ArtworkVerdict.Failure(
                $"판정 서버 오류 {response.StatusCode}: {ReadError(response.Body)}");
        }

        EvaluateResponsePayload parsed;
        try
        {
            parsed = JsonUtility.FromJson<EvaluateResponsePayload>(response.Body);
        }
        catch (Exception error)
        {
            return ArtworkVerdict.Failure($"응답을 읽을 수 없습니다: {error.Message}");
        }

        if (parsed == null)
        {
            return ArtworkVerdict.Failure("응답이 비었습니다");
        }

        return ArtworkVerdict.Success(
            Mathf.Clamp(parsed.score, 0, EvaluationProtocol.MaximumScore),
            parsed.matched,
            parsed.seen,
            TruncateComment(parsed.comment),
            string.IsNullOrEmpty(parsed.source) ? "gms" : parsed.source,
            parsed.elapsedMs);
    }

    /// <summary>실패 본문에서 사람이 읽을 부분만 꺼냅니다. JSON이 아니면 앞부분을
    /// 그대로 씁니다 — 무엇이 왔는지 보이는 편이 "알 수 없는 오류"보다 낫습니다.</summary>
    private static string ReadError(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "본문 없음";
        }

        try
        {
            var error = JsonUtility.FromJson<EvaluateErrorPayload>(body);
            if (error != null && !string.IsNullOrWhiteSpace(error.error))
            {
                return error.error;
            }
        }
        catch (Exception)
        {
            // 아래에서 원문을 그대로 씁니다.
        }

        return body.Length > 200 ? body.Substring(0, 200) : body;
    }

    /// <summary>한 줄 평을 와이어 한도 안으로 자릅니다. 프록시도 자르지만, 프록시가
    /// 바뀌어도 클라이언트가 한도를 넘긴 문자열을 들고 있지 않도록 여기서도 막습니다.
    /// 한글은 한 글자가 3바이트라 글자 단위로 줄입니다.</summary>
    private static string TruncateComment(string comment)
    {
        if (string.IsNullOrEmpty(comment))
        {
            return string.Empty;
        }

        comment = comment.Replace("\n", " ").Trim();

        while (Encoding.UTF8.GetByteCount(comment) > EvaluationProtocol.MaximumCommentByteLength)
        {
            comment = comment.Substring(0, comment.Length - 1);
        }

        return comment;
    }

    // JsonUtility는 public 필드만 봅니다. 이름이 곧 JSON 키이므로 프록시의
    // AiService/README.md 계약과 철자가 같아야 합니다.
    //
    // CS0649를 끄는 이유: 응답 쪽 필드는 코드가 아니라 JsonUtility가 리플렉션으로
    // 채우기 때문에, 컴파일러 눈에는 "아무도 대입하지 않는 필드"로 보입니다.
#pragma warning disable CS0649

    [Serializable]
    private sealed class EvaluateRequestPayload
    {
        public string promptText;
        public string imagePngBase64;
        public string artworkId;
        public int roundIndex;
        public string persona;
    }

    [Serializable]
    private sealed class EvaluateResponsePayload
    {
        public int score;
        public bool matched;
        public string seen;
        public string comment;
        public string model;
        public string source;
        public int elapsedMs;
    }

    [Serializable]
    private sealed class EvaluateErrorPayload
    {
        public string error;
    }

#pragma warning restore CS0649
}
