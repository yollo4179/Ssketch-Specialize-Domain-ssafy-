using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 마우스를 올리거나 키보드로 선택했을 때 나무 간판이 살짝 커지게 합니다.
///
/// <para><b>왜 색만으로는 안 되는가.</b> Button 의 ColorTint 는 대상 그래픽 색에
/// <c>highlightedColor</c> 를 곱합니다. 간판 스프라이트의 나무색이 이미 밝아
/// (평균 RGB 222/164/92) 1.08 을 곱해도 붉은 채널이 0.87 → 0.94 로 바뀌는 정도라
/// 화면에서 거의 구분되지 않습니다. 반면 밑색을 보정해 둔 닉네임 간판만 상대적으로
/// 변화가 커서, 마치 그 버튼에만 호버가 걸린 것처럼 보였습니다.</para>
///
/// <para>크기 변화는 밝기와 달리 클램프되지 않으므로 어떤 스프라이트에서도 똑같이
/// 읽힙니다. 간판이 살짝 튀어나오는 느낌이라 나무 간판 메뉴와도 어울립니다.</para>
///
/// <para><see cref="Selectable.interactable"/> 이 꺼진 버튼은 반응하지 않습니다.</para>
/// </summary>
[RequireComponent(typeof(RectTransform))]
[DisallowMultipleComponent]
public sealed class SignHoverPop : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [Tooltip("올렸을 때의 배율입니다. 간판이 서로 겹쳐 있어 1.08 을 넘기면 위아래 간판을 침범합니다.")]
    [SerializeField, Range(1f, 1.2f)] private float _hoverScale = 1.05f;

    [Tooltip("배율이 따라붙는 속도입니다. 값이 클수록 즉각적입니다.")]
    [SerializeField, Range(1f, 30f)] private float _speed = 14f;

    private RectTransform _rect;
    private Selectable _selectable;
    private float _target = 1f;
    private float _current = 1f;

    private void Awake()
    {
        _rect = GetComponent<RectTransform>();
        _selectable = GetComponent<Selectable>();
    }

    private void OnDisable()
    {
        _target = 1f;
        _current = 1f;
        if (_rect != null) _rect.localScale = Vector3.one;
    }

    private void Update()
    {
        // 버튼이 비활성화되는 순간(연결 중 등) 커진 채로 남지 않게 한다.
        if (_selectable != null && !_selectable.interactable) _target = 1f;

        if (Mathf.Approximately(_current, _target)) return;
        _current = Mathf.MoveTowards(_current, _target, _speed * Time.unscaledDeltaTime);
        _rect.localScale = new Vector3(_current, _current, 1f);
    }

    public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

    public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

    public void OnSelect(BaseEventData eventData) => SetHovered(true);

    public void OnDeselect(BaseEventData eventData) => SetHovered(false);

    private void SetHovered(bool hovered)
    {
        if (_selectable != null && !_selectable.interactable) return;
        _target = hovered ? _hoverScale : 1f;
    }
}
