using UnityEngine;

/// <summary>
/// 평가 갤러리(라운드 결과를 보고 평가하는 마을 한가운데 야외 전시장)의 배치 수치입니다.
///
/// 라운드의 그림을 여기 걸고 넷이 소파에 앉아 함께 봅니다. 평가가 끝나면 카메라가
/// 액자를 따라 지나며 점수와 평을 보여 줍니다.
///
/// <b>야외입니다.</b> 처음에는 지하에 벽·천장을 두른 방으로 지었는데, 마을 한가운데
/// 놓기로 하면서 열었습니다. 밖에서 보면 상자 하나가 놓인 모양이 되고, 걸어 들어갈 문과
/// 동선이 필요해지기 때문입니다. 지금은 <b>전시 벽 한 장과 소파</b>뿐입니다.
///
/// <b>바닥을 깔지 않습니다.</b> 마을 지면 위에 그대로 섭니다. 마을 중앙은 이미 붐비는
/// 자리라(아이템 링 4.5m · 화판 링 6m · 콘솔 8m) 좌대를 깔면 그것들을 덮습니다.
///
/// <b>+Z 가 앞입니다.</b> 전시 벽이 +Z 쪽에 서고 소파가 그것을 바라봅니다. 좌석과 액자를
/// 같은 기준으로 계산해야 "앉은 사람이 자기 앞 그림을 본다"가 성립합니다.
///
/// 설정 에셋을 연결하지 않아도 <see cref="CreateDefault"/>의 코드 기본값으로 동작합니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-2).
/// </summary>
[CreateAssetMenu(fileName = "EvaluationGalleryConfig", menuName = "Game/Map/Evaluation Gallery Config")]
public sealed class EvaluationGalleryConfig : ScriptableObject
{
    [Header("위치")]
    [Tooltip("마을 지면 기준 높이입니다. 갤러리는 마을 한가운데(0,0,0)에 서므로 보통 0 "
        + "입니다 — 지하에 따로 세워 확인하고 싶을 때만 내립니다.")]
    [SerializeField] private float _originY = 0f;

    [Header("전시 벽")]
    [Tooltip("그림을 거는 벽의 가로 길이(m). <b>액자 줄보다 넉넉히 넓어야 합니다</b> — "
        + "컷신 카메라가 액자와 액자 사이를 지날 때 벽이 배경을 덮어 줍니다.")]
    [SerializeField, Min(2f)] private float _displayWallWidth = 9.4f;

    [Tooltip("전시 벽의 높이(m).")]
    [SerializeField, Min(1f)] private float _displayWallHeight = 3.4f;

    [SerializeField, Min(0.1f)] private float _displayWallThickness = 0.3f;

    [Tooltip("전시 벽이 서는 Z 자리(마을 중앙 기준). 크게 잡으면 마을 화판 링(6m)과 "
        + "부딪힙니다.")]
    [SerializeField] private float _displayWallZ = 3.1f;

    [Header("액자")]
    [Tooltip("액자 개수입니다. 보통 참가자 수와 같습니다 — 한 사람당 그림 한 점.")]
    [SerializeField, Min(1)] private int _frameCount = 4;

    [Tooltip("액자 사이 간격(m).")]
    [SerializeField, Min(0.5f)] private float _frameSpacing = 2.1f;

    [Tooltip("액자 중심의 높이(m). 소파에 앉은 눈높이보다 조금 위가 보기 좋습니다.")]
    [SerializeField, Min(0.5f)] private float _frameCenterHeight = 1.75f;

    [Tooltip("액자를 벽면에서 얼마나 띄울지(m). 0 이면 벽과 z-파이팅이 납니다.")]
    [SerializeField, Min(0.01f)] private float _frameWallGap = 0.06f;

    [Header("좌석")]
    [Tooltip("소파에 앉힐 인원입니다.")]
    [SerializeField, Min(1)] private int _seatCount = 4;

    [Tooltip("좌석 사이 간격(m). 캐릭터 어깨 너비보다 넉넉해야 서로 겹쳐 보이지 않습니다.")]
    [SerializeField, Min(0.4f)] private float _seatSpacing = 1.3f;

    [Tooltip("앉는 면의 높이(m). 소파 에셋의 방석 윗면을 실제로 재서 넣은 값입니다"
        + "(지면에서 0.39m). 앉는 애니메이션이 붙어도 뿌리 위치는 방석 면이라 이 값이 "
        + "그대로 쓰입니다.")]
    [SerializeField, Min(0f)] private float _seatHeight = 0.39f;

    [Tooltip("소파가 놓이는 Z 자리(마을 중앙 기준). 전시 벽에서 멀수록 그림이 작게 "
        + "보입니다.")]
    [SerializeField] private float _sofaZ = -1.9f;

    public float OriginY => _originY;
    public Vector3 Origin => new Vector3(0f, _originY, 0f);
    public float DisplayWallWidth => _displayWallWidth;
    public float DisplayWallHeight => _displayWallHeight;
    public float DisplayWallThickness => _displayWallThickness;
    public float DisplayWallZ => _displayWallZ;
    public int FrameCount => _frameCount;
    public float FrameSpacing => _frameSpacing;
    public float FrameCenterHeight => _frameCenterHeight;
    public float FrameWallGap => _frameWallGap;
    public int SeatCount => _seatCount;
    public float SeatSpacing => _seatSpacing;
    public float SeatHeight => _seatHeight;
    public float SofaZ => _sofaZ;

    /// <summary>전시 벽 안쪽(관객 쪽) 면의 Z 입니다. 액자는 이 앞에 걸립니다.</summary>
    public float DisplayWallInnerZ => _displayWallZ - _displayWallThickness * 0.5f;

    /// <summary>갤러리가 마을 중앙에서 차지하는 반경(m)입니다. 마을 링과 부딪히는지
    /// 가늠할 때 씁니다.</summary>
    public float Footprint =>
        Mathf.Max(_displayWallWidth * 0.5f, Mathf.Abs(_displayWallZ), Mathf.Abs(_sofaZ) + 1f);

    /// <summary>
    /// 한 사람이 앉을 자리입니다. 가운데를 기준으로 좌우 대칭이라 인원이 줄어도
    /// 가운데가 비지 않습니다.
    /// </summary>
    public Vector3 SeatPoint(int seatIndex, int seatCount)
    {
        if (seatCount <= 0) seatCount = 1;

        float offset = (seatIndex - (seatCount - 1) * 0.5f) * _seatSpacing;
        return Origin + new Vector3(offset, _seatHeight, _sofaZ);
    }

    /// <summary>앉은 사람이 바라보는 방향입니다 — 전시 벽 쪽(+Z)입니다.</summary>
    public Quaternion SeatRotation => Quaternion.identity;

    /// <summary>그림 한 점이 걸릴 자리입니다.</summary>
    public Vector3 FramePoint(int frameIndex, int frameCount)
    {
        if (frameCount <= 0) frameCount = 1;

        float offset = (frameIndex - (frameCount - 1) * 0.5f) * _frameSpacing;
        return Origin + new Vector3(
            offset, _frameCenterHeight, DisplayWallInnerZ - _frameWallGap);
    }

    /// <summary>
    /// 액자가 관객 쪽을 보게 하는 회전입니다. 그림 면이 로컬 -Z 를 향하므로 180도
    /// 돌려 답니다.
    /// </summary>
    public Quaternion FrameRotation => Quaternion.Euler(0f, 180f, 0f);

    public static EvaluationGalleryConfig CreateDefault() =>
        CreateInstance<EvaluationGalleryConfig>();

    private void OnValidate()
    {
        float frameRowWidth = (_frameCount - 1) * _frameSpacing;

        // 액자 줄보다 벽이 좁으면 끝 액자가 허공에 뜹니다. 그리고 컷신이 액자 사이를
        // 지날 때 마을 배경이 그대로 보입니다 — 벽이 덮어 주어야 하는 구간입니다.
        if (frameRowWidth + 1.2f > _displayWallWidth)
        {
            Debug.LogWarning(
                $"[EvaluationGallery] 액자 줄({frameRowWidth:0.##}m)에 견주어 전시 벽"
                + $"({_displayWallWidth}m)이 좁습니다. 끝 액자가 벽 밖으로 나가거나 "
                + "컷신에서 배경이 비칩니다.", this);
        }

        if (_frameCenterHeight > _displayWallHeight)
        {
            Debug.LogWarning(
                $"[EvaluationGallery] 액자 높이({_frameCenterHeight}m)가 전시 벽"
                + $"({_displayWallHeight}m)보다 높습니다.", this);
        }

        if (_sofaZ >= DisplayWallInnerZ)
        {
            Debug.LogWarning(
                $"[EvaluationGallery] 소파(z {_sofaZ})가 전시 벽(z {DisplayWallInnerZ:0.##}) "
                + "너머에 있습니다. 앉으면 벽을 등지게 됩니다.", this);
        }

        // 마을 중앙은 아이템 링 4.5m · 화판 링 6m 이 이미 씁니다.
        if (Footprint > 6f)
        {
            Debug.LogWarning(
                $"[EvaluationGallery] 갤러리가 마을 중앙에서 {Footprint:0.##}m 를 차지합니다. "
                + "화판 링(6m)과 겹칠 수 있습니다.", this);
        }
    }
}
