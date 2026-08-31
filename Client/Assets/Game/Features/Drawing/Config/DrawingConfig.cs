using UnityEngine;

/// <summary>
/// 드로잉 도구의 조정 수치입니다. 완전판 기획서 §2.1(드로잉 도구 사양)이 근거입니다.
///
/// BALANCE_TUNING.md 규칙을 따릅니다 — 파생 수치(텍스처 가로 해상도, 실제 픽셀 굵기)는
/// 노출하지 않고 코드가 계산합니다. 노출하는 것은 사람이 만지면 그림 맛이 달라지는
/// 값뿐입니다.
///
/// 길이 단위는 전부 <b>캔버스 UV(0~1)</b> 기준입니다. 캔버스 실제 해상도가 아직 미정이라
/// (완전판 §7.3 "캔버스 실제 해상도 TBD"), 해상도를 바꿔도 그림이 그대로여야 하기
/// 때문입니다. 같은 이유로 네트워크 전송 단위도 UV가 됩니다.
/// </summary>
[CreateAssetMenu(fileName = "DrawingConfig", menuName = "Game/Drawing/Drawing Config")]
public sealed class DrawingConfig : ScriptableObject
{
    [Header("캔버스 (완전판 §2.1: 고정 크기 / 줌 없음)")]
    [Tooltip("캔버스 텍스처의 세로 해상도입니다. 가로는 캔버스 실제 비율에서 코드가 계산합니다.")]
    [SerializeField, Min(64)] private int _textureHeight = 512;

    [SerializeField] private Color _canvasBaseColor = new Color(0.96f, 0.93f, 0.85f);

    [Header("팔레트 (완전판 §2.1: 고정 팔레트, 컬러피커 미채용)")]
    [Tooltip("색 수 제한은 네트워크 전송량 감소가 목적입니다 — 색은 인덱스 1바이트로 전송됩니다.")]
    [SerializeField]
    private Color[] _paletteColors =
    {
        new Color(0.12f, 0.11f, 0.13f),
        new Color(0.82f, 0.18f, 0.16f),
        new Color(0.95f, 0.55f, 0.18f),
        new Color(0.95f, 0.82f, 0.28f),
        new Color(0.36f, 0.60f, 0.32f),
        new Color(0.30f, 0.50f, 0.85f),
        new Color(0.55f, 0.35f, 0.70f),
        new Color(0.98f, 0.98f, 0.96f),
    };

    [Header("굵기 (완전판 §2.1: 스크롤 연속 조절 + 스트로크 단위 고정)")]
    [SerializeField, Min(0.001f)] private float _minStrokeWidth = 0.008f;
    [SerializeField, Min(0.002f)] private float _maxStrokeWidth = 0.120f;
    [SerializeField, Min(0.001f)] private float _defaultStrokeWidth = 0.030f;

    [Tooltip("휠 한 칸당 굵기 변화량(UV)입니다.")]
    [SerializeField, Min(0.0005f)] private float _widthScrollStep = 0.004f;

    [Header("지우개 (완전판 §2.1: 채용 — 사보타주 복구 수단)")]
    [Tooltip("같은 굵기 설정에서 지우개가 붓보다 몇 배 넓은지입니다.")]
    [SerializeField, Min(1f)] private float _eraserWidthMultiplier = 2f;

    [Header("스프레이 브러시")]
    [SerializeField, Min(1)] private int _sprayDotsPerSegment = 10;
    [Tooltip("설정 굵기 대비 흩뿌려지는 반경 배율입니다.")]
    [SerializeField, Min(0.5f)] private float _sprayScatterMultiplier = 1.6f;
    [Tooltip("설정 굵기 대비 알갱이 하나의 굵기 비율입니다.")]
    [SerializeField, Range(0.05f, 1f)] private float _sprayDotWidthRatio = 0.22f;

    [Header("스테디 펜 (완전판 §2.1: 커서를 천천히 따라오는 보정 도구)")]
    [Tooltip("클수록 커서를 빨리 따라옵니다. 낮을수록 선이 매끄럽고 조작 실력 의존도가 낮아집니다. "
        + "완전판 §5의 '손 떨림' 패널티도 이 값을 흔드는 방식으로 재활용할 수 있습니다.")]
    [SerializeField, Min(0.5f)] private float _steadyPenFollowSpeed = 6f;

    [Header("샘플링")]
    [Tooltip("스트로크에 점을 추가하는 최소 간격(UV)입니다. 작을수록 곡선이 정밀하지만 "
        + "스트로크 데이터와 네트워크 전송량이 커집니다.")]
    [SerializeField, Min(0.001f)] private float _minPointSpacing = 0.004f;

    [Header("채점 (임시 자동 채점용)")]
    [Tooltip("이 비율만큼 칠하면 자동 채점 만점입니다. 실제 상호 평가가 4인 모두 붙으면 사라집니다.")]
    [SerializeField, Range(0.01f, 1f)] private float _coverageForFullScore = 0.22f;

    public int TextureHeight => _textureHeight;
    public Color CanvasBaseColor => _canvasBaseColor;
    public int PaletteCount => _paletteColors.Length;
    public float MinStrokeWidth => _minStrokeWidth;
    public float MaxStrokeWidth => _maxStrokeWidth;
    public float DefaultStrokeWidth => _defaultStrokeWidth;
    public float WidthScrollStep => _widthScrollStep;
    public float EraserWidthMultiplier => _eraserWidthMultiplier;
    public int SprayDotsPerSegment => _sprayDotsPerSegment;
    public float SprayScatterMultiplier => _sprayScatterMultiplier;
    public float SprayDotWidthRatio => _sprayDotWidthRatio;
    public float SteadyPenFollowSpeed => _steadyPenFollowSpeed;
    public float MinPointSpacing => _minPointSpacing;
    public float CoverageForFullScore => _coverageForFullScore;

    public Color GetPaletteColor(int index)
    {
        if (_paletteColors == null || _paletteColors.Length == 0)
        {
            return Color.black;
        }

        return _paletteColors[Mathf.Clamp(index, 0, _paletteColors.Length - 1)];
    }

    public float ClampWidth(float width)
    {
        return Mathf.Clamp(width, _minStrokeWidth, _maxStrokeWidth);
    }

    /// <summary>수치끼리 조용히 어긋나는 사고를 막습니다(BALANCE_TUNING.md §0).</summary>
    private void OnValidate()
    {
        if (_maxStrokeWidth < _minStrokeWidth)
        {
            _maxStrokeWidth = _minStrokeWidth;
        }

        _defaultStrokeWidth = Mathf.Clamp(_defaultStrokeWidth, _minStrokeWidth, _maxStrokeWidth);
    }
}
