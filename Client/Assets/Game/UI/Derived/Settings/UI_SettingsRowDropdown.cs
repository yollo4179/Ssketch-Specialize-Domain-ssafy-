using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 후보가 여럿인 설정을 드롭다운으로 고르는 행입니다. 해상도처럼 값이 길어서 선택기의
/// 좁은 값 칸에 안 들어가고, 화살표를 여러 번 눌러 훑기에는 칸이 많은 항목에 씁니다.
/// </summary>
/// <remarks>
/// <para>
/// 펼친 목록은 이 행이 들고 있지 않습니다. 행은 스크롤 뷰(RectMask2D) 안에 있어 목록이
/// 잘리므로, <see cref="UI_Settings"/>가 창 루트에 둔
/// <see cref="UI_SettingsDropdownList"/> 하나를 여러 행이 돌려 씁니다.
/// </para>
/// <para>
/// <b>키보드는 목록을 열지 않습니다.</b> 선택기와 같이 ←/→로 값을 바로 옮깁니다
/// (SETTINGS_UI.md §9.1의 "설정에서는 순환하지 않는다"도 그대로 지킵니다). 목록은
/// 마우스로 펼치는 길입니다.
/// </para>
/// </remarks>
public sealed class UI_SettingsRowDropdown : UI_SettingsRowBase
{
    [Tooltip("닫힌 상태의 상자입니다. 누르면 목록이 펼쳐지고, 목록을 놓을 자리의 기준이 됩니다.")]
    [SerializeField] private Button _field;

    [SerializeField] private TextMeshProUGUI _valueLabel;

    private readonly List<string> _values = new List<string>();
    private int _index;
    private Action<int> _changed;
    private Action<UI_SettingsRowDropdown> _openRequested;

    /// <summary>목록을 붙일 기준 사각형입니다.</summary>
    public RectTransform Field => (RectTransform)_field.transform;

    public IReadOnlyList<string> Values => _values;
    public int Index => _index;

    public void Configure(string label, string description, IReadOnlyList<string> values, int index,
        Action<int> changed, Action<UI_SettingsRowBase, MoveDirection> moveRequested,
        Action<UI_SettingsRowDropdown> openRequested)
    {
        if (values == null || values.Count == 0)
            throw new ArgumentException("드롭다운에 표시할 값이 하나도 없습니다.", nameof(values));

        base.Configure(label, description, moveRequested);
        _values.Clear();
        for (int i = 0; i < values.Count; i++) _values.Add(values[i]);
        _changed = changed;
        _openRequested = openRequested;
        _index = Mathf.Clamp(index, 0, _values.Count - 1);
        HeritageFonts.TryApply(_valueLabel);
        _field.onClick.RemoveAllListeners();
        _field.onClick.AddListener(RequestOpen);
        Render();
    }

    /// <summary>목록에서 고른 값을 반영합니다.</summary>
    public void SetIndex(int index, bool notify)
    {
        int next = Mathf.Clamp(index, 0, Mathf.Max(0, _values.Count - 1));
        if (next == _index) return;
        _index = next;
        Render();
        if (notify) _changed?.Invoke(_index);
    }

    /// <summary>
    /// ←/→ 입니다. 목록을 열지 않고 값만 옮기며, <b>양 끝에서 멈춥니다</b> — 설정에서
    /// 순환은 해롭습니다(끝에서 한 번 더 누르면 반대쪽 끝으로 튑니다).
    /// </summary>
    public override void Nudge(int direction) => SetIndex(_index + Math.Sign(direction), true);

    /// <summary>
    /// 잠긴 행에서는 상자도 못 누르게 합니다. 기반 클래스는 포커스 버튼만 끄기 때문에,
    /// 이 덮어쓰기가 없으면 흐리게 잠긴 행을 마우스로는 그대로 펼칠 수 있습니다.
    /// </summary>
    public override void SetInteractable(bool value)
    {
        base.SetInteractable(value);
        if (_field != null) _field.interactable = value;
    }

    private void RequestOpen()
    {
        if (!IsInteractable) return;
        _openRequested?.Invoke(this);
    }

    private void Render()
    {
        if (_valueLabel != null && _values.Count > 0) _valueLabel.text = _values[_index];
    }

    public override void OnSelect(BaseEventData eventData)
    {
        base.OnSelect(eventData);
    }
}
