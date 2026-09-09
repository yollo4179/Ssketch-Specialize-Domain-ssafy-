using UnityEngine;

/// <summary>
/// 화면이 작아 캔버스 스케일이 내려가도, 이 요소만은 최소 크기 아래로 줄어들지 않게 합니다.
///
/// <para><b>왜 필요한가.</b> StartScene의 CanvasScaler는 <c>ScaleWithScreenSize</c>이고
/// 기준 해상도가 1920×1080입니다. 창을 절반으로 줄이면 <c>scaleFactor</c>가 0.5가 되어
/// UI 전체가 절반으로 줄어듭니다. 비율은 유지되지만 로고처럼 "읽혀야 하는" 요소는
/// 작은 창에서 알아보기 어려워집니다.</para>
///
/// <para>이 컴포넌트는 캔버스 스케일이 <see cref="_minEffectiveScale"/> 아래로 떨어질 때만
/// 그 차이를 <c>localScale</c>로 되돌립니다. 기준 해상도 이상에서는 아무것도 하지 않으므로
/// 큰 화면의 레이아웃은 그대로입니다.</para>
///
/// <para><b>피벗을 확인하세요.</b> 스케일은 피벗을 중심으로 커집니다. 로고처럼 화면
/// 모서리에 붙는 요소는 피벗을 그 모서리(예: 좌상단 = (0,1))에 두어야 커질 때 화면 밖으로
/// 밀려나지 않습니다.</para>
/// </summary>
[RequireComponent(typeof(RectTransform))]
[DisallowMultipleComponent]
public sealed class MinCanvasScaleGuard : MonoBehaviour
{
    [Tooltip("이 값보다 캔버스 스케일이 낮아지면 그만큼 요소를 키웁니다. "
        + "1이면 기준 해상도(1920×1080)와 같은 픽셀 크기를 항상 유지한다는 뜻이라 "
        + "작은 창에서 화면을 다 덮습니다. 0.8~0.9가 실용적입니다.")]
    [SerializeField, Range(0.1f, 1f)] private float _minEffectiveScale = 0.85f;

    [Tooltip("보정 배율의 상한입니다. 창을 극단적으로 줄였을 때 요소 하나가 "
        + "화면을 가리는 것을 막습니다. 메인페이지 로고는 1.3이 상한입니다 — 1.42를 넘기면 "
        + "1152×648 이하에서 로고 아래끝이 맨 위 간판을 덮습니다.")]
    [SerializeField, Range(1f, 3f)] private float _maxCompensation = 1.3f;

    private RectTransform _rect;
    private Canvas _canvas;
    private float _appliedForScale = -1f;

    private void OnEnable()
    {
        _rect = GetComponent<RectTransform>();
        _canvas = GetComponentInParent<Canvas>();
        _appliedForScale = -1f;
        Apply();
    }

    private void OnDisable()
    {
        if (_rect != null) _rect.localScale = Vector3.one;
    }

    // 창 크기는 언제든 바뀔 수 있고 Unity가 알려주는 이벤트가 없어서 매 프레임 확인합니다.
    // 값이 그대로면 아무것도 하지 않으므로 비용은 부동소수점 비교 한 번입니다.
    private void Update() => Apply();

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (!Application.isPlaying) return;
        _appliedForScale = -1f;
        Apply();
    }
#endif

    private void Apply()
    {
        // OnValidate 는 OnEnable 보다 먼저 돌 수 있습니다(플레이 모드 진입 시 역직렬화
        // 직후). 그때 _rect 가 아직 비어 있어 아래 대입이 NullReferenceException 을
        // 냈습니다 — 캔버스와 같은 방식으로 여기서도 늦게 채웁니다.
        if (_rect == null)
        {
            _rect = GetComponent<RectTransform>();
            if (_rect == null) return;
        }

        if (_canvas == null)
        {
            _canvas = GetComponentInParent<Canvas>();
            if (_canvas == null) return;
        }

        float canvasScale = _canvas.scaleFactor;
        if (canvasScale <= 0f || Mathf.Approximately(canvasScale, _appliedForScale)) return;
        _appliedForScale = canvasScale;

        float boost = Mathf.Clamp(_minEffectiveScale / canvasScale, 1f, _maxCompensation);
        _rect.localScale = new Vector3(boost, boost, 1f);
    }
}
