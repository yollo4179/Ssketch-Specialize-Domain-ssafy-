using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public abstract class UI_SettingsRowBase : MonoBehaviour, IMoveHandler, ISelectHandler
{
    [SerializeField] protected TextMeshProUGUI _label;
    [SerializeField] protected TextMeshProUGUI _description;
    [SerializeField] protected Button _focusButton;

    [Tooltip("잠긴 행의 라벨 옆에 붙는 자물쇠입니다. 흐리게만 두면 왜 못 쓰는지 알 수 없어서 "
        + "표시를 함께 답니다(SETTINGS_UI.md §7.1).")]
    [SerializeField] private GameObject _lockIcon;
    private Action<UI_SettingsRowBase, MoveDirection> _moveRequested;

    public Selectable FocusTarget => _focusButton;
    public bool IsInteractable => _focusButton != null && _focusButton.interactable;

    public virtual void Configure(string label, string description,
        Action<UI_SettingsRowBase, MoveDirection> moveRequested)
    {
        _label.text = label;
        _description.text = description;
        HeritageFonts.TryApply(_label);
        HeritageFonts.TryApply(_description);
        _moveRequested = moveRequested;
        if (_lockIcon != null) _lockIcon.SetActive(false);

        // 행은 설정 화면이 열린 뒤에 찍혀 나오므로 UIBase 의 훑기에 잡히지 않습니다.
        // 파생 다섯 종류가 전부 이 Configure 를 지나므로 여기 한 번이면 됩니다.
        UIClickSfx.Attach(gameObject);
    }

    public virtual void SetInteractable(bool value)
    {
        _focusButton.interactable = value;
        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group != null) group.alpha = value ? 1f : 0.52f;
        if (_lockIcon != null) _lockIcon.SetActive(!value);
    }

    public void Select() => _focusButton?.Select();
    public virtual void Nudge(int direction) { }

    public void OnMove(AxisEventData eventData)
    {
        _moveRequested?.Invoke(this, eventData.moveDir);
        eventData.Use();
    }

    public virtual void OnSelect(BaseEventData eventData)
    {
        GetComponentInParent<UI_Settings>()?.OnRowSelected(this);
    }
}
