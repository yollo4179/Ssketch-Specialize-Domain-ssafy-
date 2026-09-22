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
    /// <summary>설정 에셋이 없을 때 AI 판정을 돌릴지입니다. <b>false 입니다.</b>
    ///
    /// develop 에 올라간 상태에서는 <c>Resources/ArtworkEvaluationConfig</c> 에셋이
    /// 없으므로 판정이 <b>아예 돌지 않습니다</b> — 외부 호출도, 크레딧 소모도, 점수
    /// 변화도 없습니다. 켜려면 그 에셋을 만들고 <see cref="Enabled"/>를 체크하면 됩니다
    /// (에셋은 커밋하지 않습니다).
    ///
    /// 기본을 "켜짐"으로 두지 않는 이유는, 설정을 깜빡한 사람의 판에서 조용히 외부
    /// 호출이 나가고 순위가 달라지기 때문입니다. 없는 것이 기본이어야 합니다.</summary>
    public const bool EnabledWithoutConfig = false;

    [Header("켜기/끄기")]
    [Tooltip("끄면 판정을 부르지 않습니다. AI 점수가 없으므로 순위는 사람 점수만으로 " +
             "정해집니다(0점으로 처리되지 않습니다).")]
    [SerializeField] private bool _enabled = true;

    [Header("판정 서버 (AiService/server.py)")]
    [Tooltip("프록시 주소입니다. 기본값은 같은 PC에서 띄운 경우입니다.")]
    [SerializeField] private string _baseUrl = "http://127.0.0.1:8765";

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

    public bool UseRemoteEvaluation => _useRemoteEvaluation;

    public TimeSpan RequestTimeout => TimeSpan.FromSeconds(_requestTimeoutSeconds);

    public int MaximumImageSize => _maximumImageSize;

    private void OnValidate()
    {
        _maximumImageSize = Mathf.Clamp(_maximumImageSize, 64, 2048);
        _requestTimeoutSeconds = Mathf.Clamp(_requestTimeoutSeconds, 1f, 60f);
    }
}
