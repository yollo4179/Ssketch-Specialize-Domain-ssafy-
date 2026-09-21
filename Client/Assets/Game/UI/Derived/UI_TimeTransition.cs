using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>컷씬 오버레이에 종속되는 시간 전환 표시입니다. 컷씬 진행률로 애니메이션을 동기화합니다.</summary>
public sealed class UI_TimeTransition
{
    private const float Width = 720f;
    private const float NightBackgroundBrightness = 0.80f;
    private readonly RectTransform _root, _arrow;
    private readonly CanvasGroup _group;
    private readonly float _fromX, _toX;

    public UI_TimeTransition(Transform parent, GamePhase from, GamePhase to)
    {
        _root = Rect("TimeTransition", parent, new Vector2(0, 300), new Vector2(Width, 240));
        _root.anchorMin = _root.anchorMax = new Vector2(.5f, 1);
        _root.pivot = new Vector2(.5f, 1);
        _group = _root.gameObject.AddComponent<CanvasGroup>();
        _group.interactable = false;
        _group.blocksRaycasts = false;
        _group.alpha = 0;

        RawImage background = Picture(
            "Background", _root, "change-time-background", new Vector2(0, -120), new Vector2(Width, 240));
        if (from == GamePhase.Night || to == GamePhase.Night)
        {
            background.color = new Color(
                NightBackgroundBrightness, NightBackgroundBrightness, NightBackgroundBrightness, 1f);
        }
        string[] names = { "낮", "밤", "아침" };
        for (int i = 0; i < names.Length; i++)
        {
            float x = IconX(i);
            var icon = Picture("TimeIcon" + i, _root, "time-icon", new Vector2(x, -89), new Vector2(64, 64));
            icon.uvRect = new UnityEngine.Rect(i / 3f, 0, 1f / 3f, 1);
            var label = Rect("TimeLabel" + i, _root, new Vector2(x, -145), new Vector2(130, 40))
                .gameObject.AddComponent<TextMeshProUGUI>();
            RoomBrowserFonts.TryApply(label);
            label.text = names[i];
            label.fontSize = 28;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color32(58, 42, 26, 255);
            label.raycastTarget = false;
        }
        _fromX = IconX(Index(from));
        _toX = IconX(Index(to));
        _arrow = Picture("CurrentTimeArrow", _root, "change-time-arrow", new Vector2(_fromX, -232),
            new Vector2(60, 60)).rectTransform;
        _arrow.localRotation = Quaternion.Euler(0, 0, 180);
    }

    public void Render(float progress)
    {
        // 3.5초 기준: 0.70~1.19 등장, 1.26~2.31 이동, 2.56~2.98 퇴장.
        float enter = Ease(Mathf.InverseLerp(.20f, .34f, progress));
        float leave = Ease(Mathf.InverseLerp(.73f, .85f, progress));
        float visibility = enter * (1 - leave);
        _root.anchoredPosition = new Vector2(0, Mathf.Lerp(300, -140, visibility));
        _group.alpha = visibility;
        float move = Ease(Mathf.InverseLerp(.36f, .66f, progress));
        _arrow.anchoredPosition = new Vector2(Mathf.Lerp(_fromX, _toX, move), -232);
    }

    private static float Ease(float value) => Mathf.SmoothStep(0, 1, value);
    private static int Index(GamePhase phase) => phase == GamePhase.Day ? 0 : phase == GamePhase.Night ? 1 : 2;
    // 배경 에셋의 세 원 중심에 맞춘 좌표입니다.
    private static float IconX(int index) => (index == 0 ? -.288f : index == 1 ? .001f : .286f) * Width;

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.gameObject.layer = parent.gameObject.layer;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static RawImage Picture(string name, Transform parent, string asset, Vector2 position, Vector2 size)
    {
        var texture = Resources.Load<Texture2D>("Art/UI/Extra/" + asset);
        if (texture == null) throw new InvalidOperationException($"시간 전환 UI 에셋을 찾을 수 없습니다: {asset}");
        var image = Rect(name, parent, position, size).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        return image;
    }
}
