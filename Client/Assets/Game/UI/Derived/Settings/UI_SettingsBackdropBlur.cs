using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 판 뒤를 차분하게 눌러 주는 반투명 베일입니다.
/// 화면 캡처를 확대하면 Game View의 여백과 이전 프레임까지 함께 늘어나므로,
/// 원본 화면은 그대로 유지하고 색 베일만 겹칩니다.
/// </summary>
public sealed class UI_SettingsBackdropBlur : MonoBehaviour
{
    private static readonly Color BackdropColor = new Color(.08f, .065f, .045f, .42f);

    [SerializeField] private RawImage _image;
    [SerializeField] private GameObject _foreground;

    private void OnEnable()
    {
        if (_image != null)
        {
            _image.texture = null;
            _image.color = BackdropColor;
            _image.enabled = true;
        }
        if (_foreground != null)
            _foreground.SetActive(true);
    }

    private void OnDisable()
    {
        if (_foreground != null) _foreground.SetActive(true);
        if (_image != null) _image.texture = null;
    }
}
