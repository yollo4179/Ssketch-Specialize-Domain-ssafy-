using System;
using UnityEngine;

/// <summary>
/// 그림 판정 설정입니다. 주소·모델·제한 시간을 코드에 박지 않습니다
/// (<c>HowToUseNetworkClasses.md</c> §6.3과 같은 이유).
///
/// 판정 서버(<c>AiService/server.py</c>)는 GMS Key를 들고 있는 우리 프록시입니다.
/// <b>클라이언트는 GMS를 직접 부르지 않습니다</b> — GMS 문서가 클라이언트 코드에 키를
/// 넣지 말라고 명시하고, 4인이 각자 부르면 같은 그림에 다른 점수가 나오기 때문입니다.
/// </summary>
[CreateAssetMenu(fileName = "ArtworkEvaluationConfig", menuName = "Game/AI/Artwork Evaluation Config")]
public sealed class ArtworkEvaluationConfig : ScriptableObject
{
    /// <summary>옛 기본값입니다. 지금은 쓰지 않습니다.</summary>
    /// <remarks>2026-09-25 부터 AI 판정을 켜고 끄는 것은 방을 만들 때 고르는 "인공지능
    /// 평가자"입니다(<c>AiEvaluatorRoomSetting</c>, 기본 끄기). 이 에셋은 저장소에 없고
    /// (각 PC 전용), 없으면 기본값 인스턴스로 판정합니다 — 주소는 게임 서버와 같은 호스트의
    /// <see cref="DefaultProxyPort"/> 입니다(<c>AiReviewCoordinator</c>).</remarks>
    public const bool EnabledWithoutConfig = false;

    /// <summary>판정 서버(프록시)의 기본 포트입니다. 배포 서버에서도 같은 포트를 씁니다
    /// (<c>.gitlab/ci/variables.yml</c> 의 <c>AI_PORT</c>).</summary>
    public const int DefaultProxyPort = 8765;

    /// <summary>판정 서버가 요구하는 요청 토큰의 기본값입니다(헤더 <c>X-SSketch-Token</c>).</summary>
    /// <remarks><b>비밀이 아닙니다.</b> 게임 빌드에서 꺼낼 수 있어, 주소만 알고 두드리는 호출을
    /// 막는 정도입니다. 배포 서버의 GitLab CI 변수 <c>AI_CLIENT_TOKEN</c> 과 같아야 합니다.
    /// 로컬 프록시는 토큰을 확인하지 않습니다.</remarks>
    public const string DefaultClientToken = "ssketch-ai-7f3c9e21b4d8";

    [Header("켜기/끄기")]
    [Tooltip("끄면 판정을 부르지 않습니다. AI 점수가 없으므로 순위는 사람 점수만으로 " +
             "정해집니다(0점으로 처리되지 않습니다).")]
    [SerializeField] private bool _enabled = true;

    [Header("판정 서버 (AiService/server.py)")]
    [Tooltip("프록시 주소입니다. 기본값은 같은 PC에서 띄운 경우입니다.")]
    [SerializeField] private string _baseUrl = "http://127.0.0.1:8765";

    [Tooltip("판정 서버에 보낼 요청 토큰입니다. 배포 서버의 AI_CLIENT_TOKEN 과 같아야 합니다.")]
    [SerializeField] private string _clientToken = DefaultClientToken;

    [Tooltip("끄면 서버를 부르지 않고 로컬 대체 채점(칠한 넓이)을 씁니다. " +
             "서버 없이 화면을 붙여 볼 때 사용합니다.")]
    [SerializeField] private bool _useRemoteEvaluation = true;

    [Header("제한")]
    [Tooltip("아침 페이즈가 60초라 그보다 한참 짧아야 합니다. " +
             "측정된 응답은 0.8~1.2초입니다(gpt-4o-mini, 2026-09-18).")]
    [SerializeField, Min(1f)] private float _requestTimeoutSeconds = 15f;

    [Tooltip("보내기 전에 줄일 한 변 크기입니다. 토큰 비용이 해상도에 붙습니다.")]
    [SerializeField, Min(64)] private int _maximumImageSize = ArtworkPngEncoder.DefaultMaximumSize;

    /// <summary>이 설정으로 판정을 돌릴지입니다.</summary>
    public bool Enabled => _enabled;

    public string BaseUrl => string.IsNullOrWhiteSpace(_baseUrl)
        ? "http://127.0.0.1:8765"
        : _baseUrl.TrimEnd('/');

    public string ClientToken => _clientToken ?? string.Empty;

    public bool UseRemoteEvaluation => _useRemoteEvaluation;

    public TimeSpan RequestTimeout => TimeSpan.FromSeconds(_requestTimeoutSeconds);

    public int MaximumImageSize => _maximumImageSize;

    private void OnValidate()
    {
        _maximumImageSize = Mathf.Clamp(_maximumImageSize, 64, 2048);
        _requestTimeoutSeconds = Mathf.Clamp(_requestTimeoutSeconds, 1f, 60f);
    }
}
