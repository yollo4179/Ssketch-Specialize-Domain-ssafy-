using TMPro;
using UnityEngine;

public static class UIFonts
{
    private const string DefaultFontResourcePath = "Fonts/StartFont SDF";

    private static TMP_FontAsset _default;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        _default = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        _default = Resources.Load<TMP_FontAsset>(DefaultFontResourcePath);

        if (_default == null)
        {
            LogPrinter.LogError(
                $"Common TMP font was not found at Resources/{DefaultFontResourcePath}.");
        }
    }

    public static TMP_FontAsset Default
    {
        get
        {
            if (_default == null)
            {
                Initialize();
            }

            return _default;
        }
    }

    public static bool TryApplyDefault(TMP_Text text)
    {
        if (text == null)
        {
            return false;
        }

        TMP_FontAsset font = Default;
        if (font == null)
        {
            return false;
        }

        text.font = font;
        text.fontSharedMaterial = font.material;
        text.SetAllDirty();
        return true;
    }
}
