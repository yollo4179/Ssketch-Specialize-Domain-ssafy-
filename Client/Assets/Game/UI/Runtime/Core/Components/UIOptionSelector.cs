using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 좌우 화살표로 값 하나를 고르는 선택기입니다. 라운드(3/5)와 공개 여부(공개/비공개)처럼
/// 값이 두세 개뿐인 항목에 씁니다.
/// </summary>
/// <remarks>
/// 값을 순환합니다 — 항목이 둘뿐일 때 좌우 화살표가 같은 결과를 내므로, 어느 쪽을 눌러도
/// 사용자가 원하는 값으로 갑니다(디자인 킷 §3 선택기).
///
/// 이 컴포넌트는 <c>UIBase</c> 파생이 아닙니다. 화면이 아니라 화면 안에 조립해 넣는
/// 부품이라, <c>UI_DEVELOPMENT_RULES.md</c> §4의 "기능은 상속 계층이 아니라 컴포넌트로
/// 조립한다"를 따릅니다.
/// </remarks>
public sealed class UIOptionSelector : MonoBehaviour
{
    [SerializeField] private Button _previousButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private TextMeshProUGUI _valueLabel;

    private readonly List<string> _labels = new List<string>();
    private int _index;
    private bool _listenersRegistered;

    /// <summary>선택이 바뀌면 새 인덱스를 보냅니다. <see cref="Configure"/>는 쏘지 않습니다.</summary>
    public event Action<int> ValueChanged;

    public int Index => _index;
    public int Count => _labels.Count;

    private void Awake()
    {
        if (_previousButton == null || _nextButton == null || _valueLabel == null)
        {
            throw new InvalidOperationException(
                "UIOptionSelector의 좌우 버튼과 값 라벨 연결을 확인해 주세요.");
        }

        RoomBrowserFonts.TryApply(_valueLabel);
        RegisterListeners();
    }

    /// <summary>표시할 값 목록과 처음 선택을 정합니다. 이벤트는 쏘지 않습니다.</summary>
    public void Configure(IReadOnlyList<string> labels, int index = 0)
    {
        if (labels == null || labels.Count == 0)
        {
            throw new ArgumentException(
                "선택기에 표시할 값이 하나도 없습니다.", nameof(labels));
        }

        RegisterListeners();

        _labels.Clear();
        for (int i = 0; i < labels.Count; i++)
            _labels.Add(labels[i]);

        _index = Mathf.Clamp(index, 0, _labels.Count - 1);
        Render();
    }

    /// <summary>이벤트 없이 값을 바꿉니다. 창을 다시 열 때 초기값으로 되돌리는 용도입니다.</summary>
    public void SetIndexSilently(int index)
    {
        if (_labels.Count == 0)
            return;

        _index = Mathf.Clamp(index, 0, _labels.Count - 1);
        Render();
    }

    public void SetInteractable(bool value)
    {
        if (_previousButton != null)
            _previousButton.interactable = value;
        if (_nextButton != null)
            _nextButton.interactable = value;
    }

    private void RegisterListeners()
    {
        if (_listenersRegistered)
            return;

        _previousButton.onClick.AddListener(OnPreviousClicked);
        _nextButton.onClick.AddListener(OnNextClicked);
        _listenersRegistered = true;
    }

    private void OnPreviousClicked() => Move(-1);
    private void OnNextClicked() => Move(1);

    private void Move(int direction)
    {
        if (_labels.Count <= 1)
            return;

        // 순환합니다. C#의 % 는 음수를 그대로 두므로 Count를 한 번 더합니다.
        _index = (_index + direction + _labels.Count) % _labels.Count;
        Render();
        ValueChanged?.Invoke(_index);
    }

    private void Render()
    {
        if (_valueLabel != null && _labels.Count > 0)
            _valueLabel.text = _labels[_index];
    }

    private void OnDestroy()
    {
        if (_previousButton != null)
            _previousButton.onClick.RemoveListener(OnPreviousClicked);
        if (_nextButton != null)
            _nextButton.onClick.RemoveListener(OnNextClicked);
    }
}
