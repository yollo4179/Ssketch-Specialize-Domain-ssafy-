using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 좌우 화살표로 값 하나를 고르는 선택기입니다. 라운드(1/3/5)와 공개 여부(공개/비공개)처럼
/// 값이 두세 개뿐인 항목에 씁니다.
/// </summary>
/// <remarks>
/// 기본값은 순환입니다 — 기존 방 UI 동작을 보존합니다. 설정 화면에서는
/// <see cref="SetWrapAround"/>를 false로 지정해 양 끝에서 멈춥니다.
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
    [SerializeField] private bool _wrapAround = true;
    private int _index;
    private bool _interactable = true;
    private bool _listenersRegistered;

    /// <summary>선택이 바뀌면 새 인덱스를 보냅니다. <see cref="Configure"/>는 쏘지 않습니다.</summary>
    public event Action<int> ValueChanged;

    public int Index => _index;
    public int Count => _labels.Count;

    public void ApplyFont(TMP_FontAsset font)
    {
        if (_valueLabel != null && font != null)
            _valueLabel.font = font;
    }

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
        _interactable = value;
        UpdateButtonStates();
    }

    /// <summary>기존 방 UI는 순환을 유지하고, 설정 선택기만 양 끝에서 멈추게 합니다.</summary>
    public void SetWrapAround(bool value)
    {
        _wrapAround = value;
        UpdateButtonStates();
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

    public void MoveBy(int direction) => Move(direction);

    private void Move(int direction)
    {
        if (!_interactable || _labels.Count <= 1)
            return;

        int next = _wrapAround
            ? (_index + direction + _labels.Count) % _labels.Count
            : Mathf.Clamp(_index + direction, 0, _labels.Count - 1);
        if (next == _index)
            return;

        _index = next;
        Render();
        ValueChanged?.Invoke(_index);
    }

    private void Render()
    {
        if (_valueLabel != null && _labels.Count > 0)
            _valueLabel.text = _labels[_index];
        UpdateButtonStates();
    }

    private void UpdateButtonStates()
    {
        if (_previousButton != null)
            _previousButton.interactable = _interactable && _labels.Count > 1 &&
                (_wrapAround || _index > 0);
        if (_nextButton != null)
            _nextButton.interactable = _interactable && _labels.Count > 1 &&
                (_wrapAround || _index < _labels.Count - 1);
    }

    private void OnDestroy()
    {
        if (_previousButton != null)
            _previousButton.onClick.RemoveListener(OnPreviousClicked);
        if (_nextButton != null)
            _nextButton.onClick.RemoveListener(OnNextClicked);
    }
}
