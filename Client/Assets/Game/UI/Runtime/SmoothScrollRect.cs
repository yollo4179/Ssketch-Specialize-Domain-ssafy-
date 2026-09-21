using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 휠 한 칸을 <b>정해진 거리만큼, 짧게 미끄러지듯</b> 옮기는 세로 ScrollRect입니다.
/// 드래그·스크롤바·관성은 <see cref="ScrollRect"/> 그대로이고 휠만 다릅니다.
/// </summary>
/// <remarks>
/// 기본 ScrollRect는 휠 입력을 받은 그 프레임에 <c>scrollDelta × scrollSensitivity</c>만큼
/// 내용을 <b>순간이동</b>시킵니다. <see cref="InputSystemUIInputModule"/>은 휠 한 칸을
/// <c>scrollDeltaPerTick</c>(기본 6)으로 넘기므로 설정 창(감도 42)은 한 칸에 252 —
/// 394 높이 뷰포트의 64%를 한 번에 뛰었습니다. 한 칸마다 화면 내용이 통째로 바뀌어
/// 어디까지 왔는지 놓치고, 원하는 행에서 멈추기 어려웠습니다("딱딱하다").
///
/// 여기서는 한 칸을 <see cref="_wheelStep"/>으로 정하고 그 목표까지 SmoothDamp로
/// 따라갑니다. 미끄러지는 도중에 또 굴리면 <b>현재 위치가 아니라 목표에서</b> 이어
/// 더하므로, 빠르게 여러 칸 굴리면 그만큼 멀리 한 번에 흘러갑니다.
///
/// 스크롤바를 끌거나 코드가 위치를 직접 옮기면(탭 전환 시 위치 복원, 방향키 포커스
/// 따라가기) 미끄러지던 것을 멈추고 그쪽을 따릅니다.
/// </remarks>
public sealed class SmoothScrollRect : ScrollRect
{
    [Tooltip("휠 한 칸에 움직일 거리(캔버스 단위)입니다. 설정 창은 행 두 줄(78 × 2)입니다.")]
    [SerializeField] private float _wheelStep = 156f;

    [Tooltip("목표 위치까지 따라가는 데 걸리는 대략의 시간(초)입니다. 작을수록 빠릅니다.")]
    [SerializeField] private float _smoothTime = 0.08f;

    private bool _gliding;
    private float _targetY;
    private float _velocityY;
    private float _lastWrittenY;

    public float WheelStep
    {
        get => _wheelStep;
        set => _wheelStep = Mathf.Max(1f, value);
    }

    /// <summary>휠로 미끄러지는 중이면 true입니다.</summary>
    public bool IsGliding => _gliding;

    public override void OnScroll(PointerEventData data)
    {
        // 가로 스크롤은 쓰지 않으므로 기본 동작에 맡깁니다.
        if (!vertical || horizontal || content == null || !IsActive())
        {
            base.OnScroll(data);
            return;
        }

        Vector2 raw = data.scrollDelta;
        float delta = Mathf.Abs(raw.x) > Mathf.Abs(raw.y) ? raw.x : raw.y;
        float ticks = delta / ScrollDeltaPerTick();
        if (Mathf.Approximately(ticks, 0f)) return;

        float from = _gliding ? _targetY : content.anchoredPosition.y;
        // 휠을 아래로(음수) 굴리면 내용이 위로 올라가야 다음 행이 보입니다 — y가 커집니다.
        float target = ClampY(from - ticks * _wheelStep);
        if (Mathf.Approximately(target, content.anchoredPosition.y) && !_gliding) return;

        _targetY = target;
        _lastWrittenY = content.anchoredPosition.y;
        if (!_gliding) _velocityY = 0f;
        _gliding = true;
        // 드래그로 남은 관성이 있으면 휠과 싸웁니다.
        StopMovement();
    }

    public override void OnBeginDrag(PointerEventData eventData)
    {
        _gliding = false;
        base.OnBeginDrag(eventData);
    }

    protected override void OnDisable()
    {
        _gliding = false;
        base.OnDisable();
    }

    protected override void LateUpdate()
    {
        // 기본 LateUpdate보다 먼저 움직여야 같은 프레임에 스크롤바도 따라옵니다.
        Glide();
        base.LateUpdate();
    }

    private void Glide()
    {
        if (!_gliding || content == null) return;

        Vector2 position = content.anchoredPosition;
        if (!Mathf.Approximately(position.y, _lastWrittenY))
        {
            // 지난 프레임 이후 누군가 위치를 옮겼습니다. 그쪽이 우선입니다.
            _gliding = false;
            return;
        }

        float next = Mathf.SmoothDamp(position.y, _targetY, ref _velocityY, _smoothTime,
            Mathf.Infinity, Time.unscaledDeltaTime);
        if (Mathf.Abs(_targetY - next) < 0.5f)
        {
            next = _targetY;
            _gliding = false;
        }

        position.y = next;
        SetContentAnchoredPosition(position);
        _lastWrittenY = content.anchoredPosition.y;
    }

    /// <summary>
    /// 내용이 뷰포트 밖으로 벗어나지 않는 범위로 자릅니다. 계산은 ScrollRect가 쓰는
    /// 경계(뷰포트 지역 좌표)를 그대로 씁니다 — 내용이 뷰포트의 자식이라 anchoredPosition의
    /// 변화량과 단위가 같습니다.
    /// </summary>
    private float ClampY(float y)
    {
        UpdateBounds();
        float current = content.anchoredPosition.y;
        Rect view = viewRect.rect;
        if (m_ContentBounds.size.y <= view.height) return current;

        float maxUp = view.yMin - m_ContentBounds.min.y;
        float maxDown = view.yMax - m_ContentBounds.max.y;
        return current + Mathf.Clamp(y - current, maxDown, maxUp);
    }

    /// <summary>
    /// 휠 한 칸이 <see cref="PointerEventData.scrollDelta"/>에서 얼마로 오는지입니다.
    /// Input System UI 모듈은 설정값(기본 6)을, 옛 입력 모듈은 1을 줍니다.
    /// </summary>
    private static float ScrollDeltaPerTick()
    {
        if (EventSystem.current != null &&
            EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
            module.scrollDeltaPerTick > 0.0001f)
            return module.scrollDeltaPerTick;
        return 1f;
    }
}
