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
    }

    public virtual void SetInteractable(bool value)
    {
        _focusButton.interactable = value;
        CanvasGroup group = GetComponent<CanvasGroup>();
        if (group != null) group.alpha = value ? 1f : 0.52f;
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
