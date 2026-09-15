using UnityEngine;

/// <summary>
/// 평가 라운지(라운드 결과를 컷신처럼 보여 주는 방)의 배치 수치입니다.
///
/// 라운드의 평가가 끝나면 <see cref="DrawingSessionPhase.EvaluationResult"/> 페이즈가
/// 잠깐 흐릅니다. 지금은 그 동안 광장의 평가 기둥과 그림이 그대로 서 있을 뿐이라,
/// <b>점수가 공개되는 순간이 화면에서 드러나지 않습니다</b>. 그 순간을 보여 줄 방입니다 —
/// 넷이 소파에 앉아 앞의 액자에 걸린 그림과 점수를 함께 봅니다.
///
/// <b>지하 300m 간격 규칙을 따릅니다.</b> 마을과 같은 XZ 원점을 쓰되 y만 내려
/// (<see cref="OriginY"/>) 마을의 산·나무·길 계산과 간섭하지 않습니다. 이미
/// 대기 마당 -300m · 버드나무 마을 -600m · 개울 숲 -900m · 결투장 -1200m 이 자리를
/// 잡고 있어 라운지는 그 아래 <b>-1500m</b> 입니다. 바닥 콜라이더가 세로로 겹치면
/// 한쪽에서 떨어진 사람이 다른 쪽 바닥에 착지합니다.
///
/// <b>방향은 +Z 가 앞입니다.</b> 전시 벽이 +Z 쪽에 서고 소파는 그것을 바라봅니다.
/// 좌석과 액자를 같은 기준으로 계산해야 "앉은 사람이 자기 앞 그림을 본다"가 성립합니다.
///
/// 설정 에셋을 연결하지 않아도 <see cref="CreateDefault"/>의 코드 기본값으로 동작합니다
/// (Docs/PREFAB_AUTHORING_RULES.md 2-2).
/// </summary>
[CreateAssetMenu(fileName = "EvaluationLoungeConfig", menuName = "Game/Map/Evaluation Lounge Config")]
public sealed class EvaluationLoungeConfig : ScriptableObject
{
    [Header("위치")]
    [Tooltip("마을(y=0)에서 얼마나 아래에 라운지를 둘지. 지하는 300m 간격으로 대기 마당"
        + "(-300) · 버드나무 마을(-600) · 개울 숲(-900) · 결투장(-1200)이 잡고 있어 "
        + "그 아래입니다. 겹치면 떨어진 사람이 그 맵 바닥에 착지합니다.")]
    [SerializeField] private float _originY = -1500f;

    [Header("방")]
    [Tooltip("방의 가로(X) 길이(m). 액자 넷이 늘어설 만큼은 되어야 합니다.")]
    [SerializeField, Min(6f)] private float _roomWidth = 14f;

    [Tooltip("방의 세로(Z) 길이(m). 소파와 전시 벽 사이 거리가 여기서 나옵니다.")]
    [SerializeField, Min(6f)] private float _roomDepth = 11f;

    [Tooltip("벽 높이(m). 샹들리에가 천장에 닿지 않을 만큼은 되어야 합니다.")]
    [SerializeField, Min(2.5f)] private float _wallHeight = 4f;

    [SerializeField, Min(0.1f)] private float _wallThickness = 0.3f;

    [Header("좌석")]
    [Tooltip("소파에 앉힐 인원입니다. 방 인원과 같습니다.")]
    [SerializeField, Min(1)] private int _seatCount = 4;

    [Tooltip("좌석 사이 간격(m). 캐릭터 어깨 너비보다 넉넉해야 서로 겹쳐 보이지 않습니다.")]
    [SerializeField, Min(0.4f)] private float _seatSpacing = 1.3f;

    [Tooltip("앉는 면의 높이(m). 소파 에셋의 방석 윗면을 실제로 재서 넣은 값입니다"
        + "(바닥에서 0.39m). 이보다 높이면 캐릭터가 방석 위에 떠 있고, 낮추면 방석에 "
        + "박힙니다. 앉는 애니메이션이 붙어도 뿌리 위치는 방석 면이라 이 값이 그대로 "
        + "쓰입니다.")]
    [SerializeField, Min(0f)] private float _seatHeight = 0.39f;

    [Tooltip("소파가 놓이는 Z 자리(방 중심 기준). 음수면 전시 벽에서 멀어집니다.")]
    [SerializeField] private float _sofaZ = -2.2f;

    [Header("전시 벽")]
    [Tooltip("액자 개수입니다. 보통 좌석 수와 같습니다 — 한 사람당 그림 한 점.")]
    [SerializeField, Min(1)] private int _frameCount = 4;

    [Tooltip("액자 사이 간격(m).")]
    [SerializeField, Min(0.5f)] private float _frameSpacing = 2.2f;

    [Tooltip("액자 중심의 높이(m). 소파에 앉은 눈높이보다 조금 위가 보기 좋습니다.")]
    [SerializeField, Min(0.5f)] private float _frameCenterHeight = 1.9f;

    [Tooltip("액자를 벽면에서 얼마나 띄울지(m). 0 이면 벽과 z-파이팅이 납니다.")]
    [SerializeField, Min(0.01f)] private float _frameWallGap = 0.06f;

    public float OriginY => _originY;
    public Vector3 Origin => new Vector3(0f, _originY, 0f);
    public float RoomWidth => _roomWidth;
    public float RoomDepth => _roomDepth;
    public float WallHeight => _wallHeight;
    public float WallThickness => _wallThickness;
    public int SeatCount => _seatCount;
    public float SeatSpacing => _seatSpacing;
    public float SeatHeight => _seatHeight;
    public float SofaZ => _sofaZ;
    public int FrameCount => _frameCount;
    public float FrameSpacing => _frameSpacing;
    public float FrameCenterHeight => _frameCenterHeight;
    public float FrameWallGap => _frameWallGap;

    /// <summary>전시 벽 안쪽 면의 Z 입니다. 액자는 이 앞에 걸립니다.</summary>
    public float DisplayWallInnerZ => _roomDepth * 0.5f - _wallThickness;

    /// <summary>
    /// 한 사람이 앉을 자리입니다(라운지 원점 기준 월드 좌표). 가운데를 기준으로
    /// 좌우 대칭이라 인원이 줄어도 가운데가 비지 않습니다.
    /// </summary>
    public Vector3 SeatPoint(int seatIndex, int seatCount)
    {
        if (seatCount <= 0) seatCount = 1;

        float offset = (seatIndex - (seatCount - 1) * 0.5f) * _seatSpacing;
        return Origin + new Vector3(offset, _seatHeight, _sofaZ);
    }

    /// <summary>앉은 사람이 바라보는 방향입니다 — 전시 벽 쪽(+Z)입니다.</summary>
    public Quaternion SeatRotation => Quaternion.identity;

    /// <summary>그림 한 점이 걸릴 자리입니다(라운지 원점 기준 월드 좌표).</summary>
    public Vector3 FramePoint(int frameIndex, int frameCount)
    {
        if (frameCount <= 0) frameCount = 1;

        float offset = (frameIndex - (frameCount - 1) * 0.5f) * _frameSpacing;
        return Origin + new Vector3(
            offset, _frameCenterHeight, DisplayWallInnerZ - _frameWallGap);
    }

    /// <summary>
    /// 액자가 방 안쪽을 보게 하는 회전입니다. 그림 면이 로컬 -Z 를 향하므로
    /// 180도 돌려 답니다.
    /// </summary>
    public Quaternion FrameRotation => Quaternion.Euler(0f, 180f, 0f);

    public static EvaluationLoungeConfig CreateDefault() =>
        CreateInstance<EvaluationLoungeConfig>();

    private void OnValidate()
    {
        float seatRowWidth = (_seatCount - 1) * _seatSpacing;
        if (seatRowWidth > _roomWidth - _wallThickness * 2f)
        {
            Debug.LogWarning(
                $"[EvaluationLounge] 좌석 줄({seatRowWidth:0.##}m)이 방 폭({_roomWidth}m)을 "
                + "넘습니다. 끝자리가 벽에 박힙니다.", this);
        }

        float frameRowWidth = (_frameCount - 1) * _frameSpacing;
        if (frameRowWidth > _roomWidth - _wallThickness * 2f)
        {
            Debug.LogWarning(
                $"[EvaluationLounge] 액자 줄({frameRowWidth:0.##}m)이 방 폭({_roomWidth}m)을 "
                + "넘습니다. 끝 액자가 벽 밖으로 나갑니다.", this);
        }

        if (_sofaZ >= DisplayWallInnerZ)
        {
            Debug.LogWarning(
                $"[EvaluationLounge] 소파(z {_sofaZ})가 전시 벽(z {DisplayWallInnerZ:0.##}) "
                + "너머에 있습니다. 앉으면 벽을 등지게 됩니다.", this);
        }

        if (_frameCenterHeight > _wallHeight)
        {
            Debug.LogWarning(
                $"[EvaluationLounge] 액자 높이({_frameCenterHeight}m)가 벽({_wallHeight}m)보다 "
                + "높습니다.", this);
        }
    }
}
