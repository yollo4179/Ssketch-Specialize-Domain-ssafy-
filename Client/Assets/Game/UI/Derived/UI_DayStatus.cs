using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>날짜, 페이즈 타이머, 공통 주제와 현재 페이즈의 목표를 표시합니다.</summary>
public sealed class UI_DayStatus : UIFixed
{
    private const float NightBackgroundBrightness = 0.80f;

    private enum Texts { DayLabel, PhaseLabel, TimeLabel, ThemeLabel, GoalLabel, ThemeTitle }
    private TextMeshProUGUI _day, _phase, _time, _theme, _goal, _themeTitle;
    private RawImage _phaseIcon;
    private GameObject _body;
    private RectTransform _themeCard;
    private RawImage[] _backgrounds;
    private Texture2D[] _dayTextures, _nightTextures;
    private bool? _showingNight;
    private bool? _themeCentered;

    // 기존 음성 HUD처럼 런타임에 조립하므로 Resources 에셋을 사용합니다.
    public static UI_DayStatus Create()
    {
        var root = new GameObject(nameof(UI_DayStatus), typeof(RectTransform));
        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0) root.layer = uiLayer;
        return root.AddComponent<UI_DayStatus>();
    }

    protected override void OnInitialize()
    {
        base.OnInitialize();
        RectTransform.anchorMin = Vector2.zero;
        RectTransform.anchorMax = Vector2.one;
        RectTransform.offsetMin = RectTransform.offsetMax = Vector2.zero;
        var body = Rect("Body", RectTransform, Vector2.zero, Vector2.zero, Vector2.one);
        body.anchorMin = Vector2.zero;
        body.anchorMax = Vector2.one;
        body.offsetMin = body.offsetMax = Vector2.zero;
        _body = body.gameObject;

        var time = Picture("TimeBackground", body, "main-time-displayer", 26, -21, 370, 247);
        _phaseIcon = Picture("PhaseIcon", time.transform, "time-icon", 48, -93, 76, 76);
        Label(nameof(Texts.PhaseLabel), time.transform, "", 134, -96, 186, 42, 29);
        Label(nameof(Texts.TimeLabel), time.transform, "", 134, -143, 186, 42, 28);
        var day = Picture("DayBackground", body, "main-day-displayer", 33, -21, 350, 117);
        Label(nameof(Texts.DayLabel), day.transform, "", 60, -29, 230, 58, 30);

        var theme = Picture("ThemeBackground", body, "main-today-theme", -366, -16, 340, 250,
            Vector2.one);
        _themeCard = theme.rectTransform;
        Label(nameof(Texts.ThemeTitle), theme.transform, "오늘의 주제", 52, -82, 236, 44, 25);
        Label(nameof(Texts.ThemeLabel), theme.transform, "", 48, -128, 244, 80, 32);

        var goal = Picture("GoalBackground", body, "main-today-goal", -3.3f, 265, 420, 307,
            Vector2.zero);
        Label("GoalTitle", goal.transform, "오늘의 목표", 100, -80, 254, 46, 28);
        Label(nameof(Texts.GoalLabel), goal.transform, "", 101, -130, 250, 100, 24);

        _backgrounds = new[] { day, time, goal, theme };
        string[] assets = { "main-day-displayer", "main-time-displayer", "main-today-goal", "main-today-theme" };
        _dayTextures = new Texture2D[assets.Length];
        _nightTextures = new Texture2D[assets.Length];
        for (int i = 0; i < assets.Length; i++)
        {
            _dayTextures[i] = (Texture2D)_backgrounds[i].texture;
            _nightTextures[i] = LoadTexture(assets[i] + "-night");
        }

        Bind<TextMeshProUGUI>(typeof(Texts));
        _day = Get<TextMeshProUGUI>((int)Texts.DayLabel);
        _phase = Get<TextMeshProUGUI>((int)Texts.PhaseLabel);
        _time = Get<TextMeshProUGUI>((int)Texts.TimeLabel);
        _theme = Get<TextMeshProUGUI>((int)Texts.ThemeLabel);
        _goal = Get<TextMeshProUGUI>((int)Texts.GoalLabel);
        _themeTitle = Get<TextMeshProUGUI>((int)Texts.ThemeTitle);
        if (_day == null || _phase == null || _time == null || _theme == null || _goal == null || _themeTitle == null)
            throw new InvalidOperationException("날짜 HUD 텍스트 바인딩에 실패했습니다.");
        Render();
    }

    private void Update() { if (IsInitialized) Render(); }

    private void Render()
    {
        var phase = PhaseController.Current;
        // 결투는 마지막 라운드의 낮/밤/평가 HUD를 이어받는 페이즈가 아닙니다.
        // PhaseController의 일반 페이즈 값은 결투 중에도 직전 값을 유지하므로,
        // 실제 결투 무대가 열려 있는지를 별도로 확인해야 잔상이 남지 않습니다.
        bool visible = phase != null && !phase.IsMatchOver && !phase.IsDeathmatchRunning &&
            !PhaseTransitionCutscene.IsPlaying;
        _body.SetActive(visible);
        if (!visible) return;
        // 그림 편집 중에는 오른쪽 그리기 패널이 주제를 보여 주고, 가운데 카드는 그림 면을 가린다.
        _themeCard.gameObject.SetActive(!PaintingEasel.AnyPaintingActive);
        ApplyThemeCardPlacement(EvaluationCutscene.IsResultPanelVisible);
        ApplyBackgrounds(phase.CurrentPhase == GamePhase.Night);
        _day.text = $"DAY {phase.RoundNumber} / {phase.TotalRounds}";
        int index = phase.CurrentPhase == GamePhase.Day ? 0 : phase.CurrentPhase == GamePhase.Night ? 1 : 2;
        // time-icon은 가로로 나열된 세 아이콘입니다. 원본을 수정하지 않고 UV로 선택합니다.
        _phaseIcon.uvRect = new Rect(index / 3f, 0, 1f / 3f, 1);
        _phase.text = index == 0 ? "낮 (그리기)" : index == 1 ? "밤 (도둑질)" : "아침 (평가)";
        int seconds = Mathf.Max(0, Mathf.CeilToInt(phase.TimeRemaining));
        _time.text = $"{seconds / 60:00}:{seconds % 60:00}";
        _theme.text = phase.CurrentPrompt;
        _goal.text = phase.CurrentGoal;
    }

    /// <summary>
    /// 평가 결과 패널이 떠 있는 동안에는 주제 카드를 화면 상단 중앙에 놓습니다.
    /// 결과 패널이 닫히면 생성 당시의 오른쪽 위 배치로 되돌립니다.
    /// </summary>
    private void ApplyThemeCardPlacement(bool centered)
    {
        if (_themeCentered == centered) return;
        _themeCentered = centered;

        if (centered)
        {
            _themeCard.anchorMin = _themeCard.anchorMax = new Vector2(0.5f, 1f);
            _themeCard.pivot = new Vector2(0.5f, 1f);
            _themeCard.anchoredPosition = new Vector2(0f, -16f);
            return;
        }

        _themeCard.anchorMin = _themeCard.anchorMax = Vector2.one;
        _themeCard.pivot = new Vector2(0f, 1f);
        _themeCard.anchoredPosition = new Vector2(-366f, -16f);
    }

    private void ApplyBackgrounds(bool night)
    {
        if (_showingNight == night) return;
        _showingNight = night;
        for (int i = 0; i < _backgrounds.Length; i++)
        {
            _backgrounds[i].texture = night ? _nightTextures[i] : _dayTextures[i];
            _backgrounds[i].color = night
                ? new Color(NightBackgroundBrightness, NightBackgroundBrightness, NightBackgroundBrightness, 1f)
                : Color.white;
        }

        // 밤 시간 배경은 가로로 긴 종이이므로 원본 비율과 내부 여백을 맞춥니다.
        var timeBackground = _backgrounds[1].rectTransform;
        timeBackground.anchoredPosition = new Vector2(26, night ? -85 : -21);
        timeBackground.sizeDelta = new Vector2(370, night ? 370f * _nightTextures[1].height / _nightTextures[1].width : 247);
        _phaseIcon.rectTransform.anchoredPosition = new Vector2(48, night ? -18 : -93);
        _phase.rectTransform.anchoredPosition = new Vector2(134, night ? -22 : -96);
        _time.rectTransform.anchoredPosition = new Vector2(134, night ? -62 : -143);
        _themeTitle.rectTransform.anchoredPosition = night
            ? new Vector2(56.3f, -74.1f)
            : new Vector2(52f, -82f);
        _themeTitle.fontSize = night ? 22f : 25f;
        _themeTitle.fontSizeMax = night ? 22f : 25f;
        _day.color = night ? new Color32(255, 239, 207, 255) : new Color32(58, 42, 26, 255);
        Quaternion themeRotation = Quaternion.Euler(0, 0, night ? 10f : 5.7f);
        _themeTitle.rectTransform.localRotation = themeRotation;
        _theme.rectTransform.localRotation = themeRotation;
        _themeTitle.alignment = night ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size, Vector2 anchor)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RawImage Picture(string name, Transform parent, string asset, float x, float y, float w, float h,
        Vector2? anchor = null)
    {
        var texture = LoadTexture(asset);
        var image = Rect(name, parent, new Vector2(x, y), new Vector2(w, h), anchor ?? Vector2.up)
            .gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }

    private static Texture2D LoadTexture(string asset)
    {
        var texture = Resources.Load<Texture2D>("Art/UI/Extra/" + asset);
        if (texture == null) throw new InvalidOperationException($"날짜 HUD 에셋을 찾을 수 없습니다: {asset}");
        return texture;
    }

    private static void Label(string name, Transform parent, string text, float x, float y, float w, float h, float size)
    {
        var label = Rect(name, parent, new Vector2(x, y), new Vector2(w, h), Vector2.up)
            .gameObject.AddComponent<TextMeshProUGUI>();
        UIFonts.TryApplyBold(label);
        label.text = text;
        label.color = new Color32(58, 42, 26, 255);
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMax = size;
        label.fontSizeMin = 18;
        label.alignment = TextAlignmentOptions.Center;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
    }
}
