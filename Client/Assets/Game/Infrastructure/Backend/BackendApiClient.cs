using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 우리 백엔드에 JSON을 주고받는 최소한의 HTTP 클라이언트입니다.
///
/// <see cref="UnityEngine.Networking.UnityWebRequest"/>를 쓰지 않는 이유는 이 저장소의
/// 서비스 계층이 전부 <c>async Task</c>로 되어 있고(코루틴이 아닙니다), 씬 없이
/// EditMode에서 돌려 볼 수 있어야 하기 때문입니다.
///
/// <see cref="HttpClient"/>는 한 번 만들어 재사용합니다 — 요청마다 새로 만들면 소켓이
/// TIME_WAIT로 쌓입니다.
/// </summary>
public sealed class BackendApiClient : IDisposable
{
    private readonly HttpClient _http;
    private bool _disposed;

    public BackendApiClient(TimeSpan timeout)
    {
        _http = new HttpClient
        {
            // HttpClient 자체 timeout은 취소 토큰과 별개로 마지막 안전장치입니다.
            Timeout = timeout <= TimeSpan.Zero ? TimeSpan.FromSeconds(15) : timeout,
        };
    }

    /// <summary>이후 모든 요청에 붙일 헤더를 등록합니다(예: 판정 서버 토큰).</summary>
    public void SetDefaultHeader(string name, string value)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        _http.DefaultRequestHeaders.Remove(name);
        if (!string.IsNullOrEmpty(value)) _http.DefaultRequestHeaders.TryAddWithoutValidation(name, value);
    }

    /// <summary>JSON 한 건을 POST하고 응답 본문을 그대로 돌려줍니다.
    /// 상태 코드가 2xx가 아니어도 본문을 함께 돌려줍니다 — 서버가 실패 이유를 JSON으로
    /// 담아 보내므로, 그것을 읽어야 사용자에게 무엇이 잘못됐는지 말해 줄 수 있습니다.</summary>
    public async Task<BackendResponse> PostJsonAsync(string url, string json,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return BackendResponse.Failure("클라이언트가 이미 해제되었습니다");
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            return BackendResponse.Failure("주소가 비었습니다");
        }

        try
        {
            using (var content = new StringContent(json ?? string.Empty, Encoding.UTF8, "application/json"))
            using (HttpResponseMessage response = await _http.PostAsync(url, content, cancellationToken))
            {
                string body = await response.Content.ReadAsStringAsync();
                return BackendResponse.Completed((int)response.StatusCode, body);
            }
        }
        catch (OperationCanceledException)
        {
            // 취소와 timeout이 같은 예외로 올라옵니다. 부르는 쪽이 구분할 필요가 없어
            // 한 가지 실패로 접습니다.
            return BackendResponse.Failure("요청이 취소되었거나 시간이 초과되었습니다");
        }
        catch (HttpRequestException error)
        {
            // 판정 서버가 안 떠 있는 경우가 대부분입니다. 그대로 화면에 보여 줄 수
            // 있도록 원인을 남깁니다.
            return BackendResponse.Failure($"연결 실패: {error.Message}");
        }
        catch (Exception error)
        {
            return BackendResponse.Failure($"{error.GetType().Name}: {error.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _http.Dispose();
    }
}

/// <summary>HTTP 한 번의 결과입니다. 연결 자체가 실패한 것과 서버가 오류 상태 코드를
/// 돌려준 것을 구분합니다.</summary>
public readonly struct BackendResponse
{
    private BackendResponse(bool reached, int statusCode, string body, string failureReason)
    {
        Reached = reached;
        StatusCode = statusCode;
        Body = body ?? string.Empty;
        FailureReason = failureReason ?? string.Empty;
    }

    /// <summary>서버까지 닿았는지입니다. false면 <see cref="StatusCode"/>는 의미가 없습니다.</summary>
    public bool Reached { get; }

    public int StatusCode { get; }
    public string Body { get; }
    public string FailureReason { get; }

    public bool IsSuccess => Reached && StatusCode >= 200 && StatusCode < 300;

    public static BackendResponse Completed(int statusCode, string body) =>
        new BackendResponse(true, statusCode, body, string.Empty);

    public static BackendResponse Failure(string reason) =>
        new BackendResponse(false, 0, string.Empty, reason);
}
