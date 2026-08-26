using UnityEngine;
using UnityEngine.EventSystems;

public class UIDraggable : UIWindow,
    IBeginDragHandler,
    IDragHandler,
    IEndDragHandler
{
    /*
     * UIWindow의 포커스 정책을 그대로 사용하면서 포인터 드래그로 위치를 옮길 수 있는 창입니다.
     * 실제 이동 대상과 Canvas는 지정하지 않으면 부모 계층에서 자동으로 찾습니다.
     */
    [SerializeField] private RectTransform _dragTarget;
    [SerializeField] private Canvas _canvas;

    private bool _isDragging;

    protected override void OnInitialize()
    {
        base.OnInitialize();

        _dragTarget ??= RectTransform;
        _canvas ??= GetComponentInParent<Canvas>();
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _isDragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!_isDragging || _dragTarget == null || _canvas == null)
        {
            return;
        }

        _dragTarget.anchoredPosition += eventData.delta / _canvas.scaleFactor;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        _isDragging = false;
    }
}
