using TMPro;
using UnityEngine;

/// <summary>방 만들기·방 목록·비밀번호 모달에서 사용하는 전용 손글씨 TMP 폰트입니다.</summary>
public static class RoomBrowserFonts
{
    private const string FontResourcePath = "Fonts/KCC-Ganpan SDF";

    private static TMP_FontAsset _font;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => _font = null;

    public static TMP_FontAsset Font
    {
        get
        {
            if (_font == null)
                _font = Resources.Load<TMP_FontAsset>(FontResourcePath);

            return _font;
        }
    }

    public static bool TryApply(TMP_Text text)
    {
        if (text == null || Font == null)
            return false;

        text.font = Font;
        text.fontSharedMaterial = Font.material;
        text.SetAllDirty();
        return true;
    }
}
