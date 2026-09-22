using TMPro;
using UnityEngine;

public static class UIFonts
{
    private const string DefaultFontResourcePath = "Fonts/Binggrae SDF";
    private const string BoldFontResourcePath = "Fonts/Binggrae-Bold SDF";

    private static TMP_FontAsset _default;
    private static TMP_FontAsset _bold;
    private static Font _legacy;
    private static Font _legacyBold;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        _default = null;
        _bold = null;
        _legacy = null;
        _legacyBold = null;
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

    public static Font Legacy => _legacy != null
        ? _legacy
        : _legacy = Resources.Load<Font>("Fonts/Binggrae");

    public static Font LegacyBold => _legacyBold != null
        ? _legacyBold
        : _legacyBold = Resources.Load<Font>("Fonts/Binggrae-Bold");

    public static TMP_FontAsset Bold => _bold != null
        ? _bold
        : _bold = Resources.Load<TMP_FontAsset>(BoldFontResourcePath);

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

    public static bool TryApplyBold(TMP_Text text)
    {
        if (text == null)
        {
            return false;
        }

        TMP_FontAsset font = Bold;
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
