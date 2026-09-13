using TMPro;
using UnityEngine;

/// <summary>설정 화면 전용 문화재돌봄체. 다른 화면의 서체는 변경하지 않습니다.</summary>
public static class HeritageFonts
{
    private static TMP_FontAsset _font;

    public static TMP_FontAsset Font => _font != null
        ? _font
        : _font = Resources.Load<TMP_FontAsset>("Fonts/HeritageCare SDF");

    public static bool TryApply(TMP_Text text)
    {
        if (text == null || Font == null)
            return false;
        text.font = Font;
        return true;
    }
}
