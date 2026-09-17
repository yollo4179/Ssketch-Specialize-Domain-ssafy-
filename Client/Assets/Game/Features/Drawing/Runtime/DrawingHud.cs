using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 그리기 모드에서 화면에 뜨는 도구 UI입니다 — 왼쪽에 그림판식 색 팔레트, 마우스 자리에
/// 붓 커서.
/// </summary>
/// <remarks>
/// <para>
/// 낮 이젤이나 밤 그림에 상호작용하면 <see cref="CanvasPainter.IsEditing"/>이 켜지고
/// 커서 잠금이 풀립니다(그 순간부터 캔버스 정면에 시점이 고정되고 마우스가 자유로워집니다).
/// 이 컴포넌트는 그 상태에서만 그려집니다.
/// </para>
/// <para>
/// <b>프로토타입에서 되살린 것입니다.</b> 그리기가 네트워크로 옮겨가면서 빠져 있었고,
/// 그동안은 색을 숫자키로만 고를 수 있어 무엇을 고른 건지 화면에 보이지 않았습니다.
/// 왼쪽 나무 팔레트 이미지 위에 원형 색상·선택 테두리·체크·숫자 키 안내를 표시합니다.
/// 색상 값과 선택 상태는 <see cref="CanvasPainter"/> API를 공유합니다.
/// </para>
/// <para>
/// <b>RGB 슬라이더는 되살리지 않았습니다.</b> 네트워크가 색을 팔레트 인덱스(byte)로만
/// 보내기 때문에(<c>NetworkCanvasBinding</c>), 슬라이더로 섞은 자유 색은 그린 사람에게만
/// 보이고 남에게는 엉뚱한 색으로 갑니다. 자유 색을 쓰려면 먼저 와이어 포맷을 바꿔야
/// 합니다. 같은 이유로 "전체 지우기"도 무르기(Ctrl+Z)로 대신합니다 — 캔버스를 통째로
/// 비우는 연산이 프로토콜에 없습니다.
/// </para>
/// <para>
/// <b>도구 버튼은 두지 않습니다.</b> <see cref="CanvasPainter"/>가 이미 <c>OnGUI</c>로
/// 도구·굵기·단축키 안내를 화면 아래에 띄우고 있어, 여기에 버튼을 또 만들면 같은 정보가
/// 두 곳에 생깁니다. 빠져 있던 것은 <b>색을 눈으로 고르는 수단</b> 하나였습니다.
/// </para>
/// <para>
/// uGUI 프리팹 대신 IMGUI 로 그립니다 — <c>UIManager</c>에 위젯을 등록하는 절차 없이
/// 스크립트 하나로 끝나고, 붙였다 떼기도 쉽습니다. 저장소 규칙상 <c>OnGUI</c>는
/// 프로토타입·디버그 UI 이므로, 이 화면을 유지하기로 정해지면 uGUI 로 옮겨야 합니다.
/// </para>
/// <para>
/// <see cref="CanvasPainter"/>가 스스로 붙이므로 프리팹에 달 필요가 없습니다.
/// </para>
/// </remarks>
[RequireComponent(typeof(CanvasPainter))]
public sealed class DrawingHud : MonoBehaviour
{
    private const float PanelWidth = 290f;
    private const float SwatchSize = 44f;

    private CanvasPainter _painter;

    private Texture2D _pixel;
    private Texture2D _palette;
    private Texture2D _circle;
    // 320 x 300 원본 기준. 엄지 홈을 피해 기존 색상 인덱스 순서로 배치합니다.
    private static readonly Vector2[] SwatchCenters =
    {
        new Vector2(67, 66), new Vector2(50, 138), new Vector2(77, 208), new Vector2(155, 254),
        new Vector2(239, 226), new Vector2(278, 150), new Vector2(198, 120), new Vector2(132, 132),
    };
    private GUIStyle _label;

    private void Awake()
    {
        _painter = GetComponent<CanvasPainter>();
        _palette = Resources.Load<Texture2D>("Art/UI/Prototypes/InGameHUD/v8-art/palette@2x");
    }

    private void OnDestroy()
    {
        if (_pixel != null) Destroy(_pixel);
        if (_circle != null) Destroy(_circle);
    }

    private static Rect PaletteRect()
    {
        float scale = Mathf.Min(1f, Screen.width / 640f, Screen.height / 480f);
        float height = PanelWidth * 300f / 320f * scale;
        return new Rect(24f * scale, (Screen.height - height) * 0.5f, PanelWidth * scale, height);
    }

    public bool ContainsScreenPoint(Vector2 point) => isActiveAndEnabled && _painter.IsEditing
        && PaletteRect().Contains(new Vector2(point.x, Screen.height - point.y));

    private void OnGUI()
    {
        if (!_painter.IsEditing) return;

        EnsureResources();

        var panel = PaletteRect();
        if (_palette != null) GUI.DrawTexture(panel, _palette, ScaleMode.ScaleToFit, true);
        else DrawRect(panel, new Color(0.72f, 0.58f, 0.38f));

        DrawPalette(panel);
        DrawBrushCursor();
    }

    /// <summary>색 칸입니다. 고른 칸에는 밝은 테두리를 둘러 어느 색인지 보이게 합니다.</summary>
    private void DrawPalette(Rect panel)
    {
        var colors = _painter.PaletteColors;
        float scale = panel.width / 320f;
        float size = SwatchSize * scale;
        _label.fontSize = Mathf.Max(10, Mathf.RoundToInt(19f * scale));

        for (int i = 0; i < Mathf.Min(colors.Count, SwatchCenters.Length); i++)
        {
            Vector2 center = panel.position + SwatchCenters[i] * scale;
            var cell = new Rect(center.x - size / 2f, center.y - size / 2f, size, size);
            bool hovered = (Event.current.mousePosition - center).sqrMagnitude <= size * size / 4f;

            bool selected = !_painter.EraserActive && _painter.SelectedColorIndex == i;
            if (selected || hovered) DrawCircle(Grow(cell, (selected ? 7f : 4f) * scale), new Color(1f, 0.95f, 0.75f));
            DrawCircle(Grow(cell, 3f * scale), new Color(0.46f, 0.32f, 0.20f));
            DrawCircle(cell, colors[i]);
            if (selected)
            {
                Color check = colors[i].grayscale > 0.55f ? new Color(0.27f, 0.19f, 0.13f) : Color.white;
                DrawLine(center + new Vector2(-9, 0) * scale, center + new Vector2(-2, 7) * scale, 3f * scale, check);
                DrawLine(center + new Vector2(-2, 7) * scale, center + new Vector2(11, -8) * scale, 3f * scale, check);
            }
            var badge = new Rect(cell.xMax - 10f * scale, cell.yMax - 12f * scale, 23f * scale, 26f * scale);
            DrawRect(Grow(badge, 2f * scale), new Color(0.57f, 0.43f, 0.28f));
            DrawRect(badge, new Color(1f, 0.95f, 0.82f));
            GUI.Label(badge, (i + 1).ToString(), _label);

            // 물감 원과 숫자 배지를 클릭하면 기존 팔레트 인덱스를 선택합니다.
            if (Event.current.type == EventType.MouseDown
                && Event.current.button == 0
                && (hovered || badge.Contains(Event.current.mousePosition)))
            {
                _painter.SelectColor(i);
                Event.current.Use();
            }

        }
    }

    /// <summary>
    /// 마우스 자리에 지금 색의 동그라미를 그립니다. 캔버스를 겨누고 있을 때만 나옵니다 —
    /// 어디를 찍으면 칠해지는지 알려 주는 것이 목적이라, 빗나갔을 때 보이면 거짓말이
    /// 됩니다.
    /// </summary>
    private void DrawBrushCursor()
    {
        if (!_painter.TryGetBrushScreenPoint(out Vector2 screenPoint)) return;
        if (ContainsScreenPoint(screenPoint)) return;

        // IMGUI 의 y 는 위에서부터, 입력의 y 는 아래에서부터입니다.
        var point = new Vector2(screenPoint.x, Screen.height - screenPoint.y);
        const float Radius = 9f;
        var box = new Rect(point.x - Radius, point.y - Radius, Radius * 2f, Radius * 2f);

        DrawRect(Grow(box, 2f), new Color(0f, 0f, 0f, 0.45f));
        DrawRect(box, _painter.EraserActive ? new Color(1f, 1f, 1f, 0.85f) : _painter.CurrentColor);
    }

    private static Rect Grow(Rect rect, float amount) => new Rect(
        rect.x - amount, rect.y - amount, rect.width + amount * 2f, rect.height + amount * 2f);

    private void DrawRect(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _pixel);
        GUI.color = previous;
    }

    private void EnsureResources()
    {
        if (_circle == null)
        {
            const int resolution = 64;
            _circle = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[resolution * resolution];
            for (int y = 0; y < resolution; y++)
                for (int x = 0; x < resolution; x++)
                {
                    float distance = new Vector2(x + 0.5f - 32f, y + 0.5f - 32f).magnitude;
                    pixels[y * resolution + x] = new Color(1, 1, 1, Mathf.Clamp01(32f - distance));
                }
            _circle.SetPixels(pixels);
            _circle.Apply(false, true);
        }
        if (_pixel == null)
        {
            _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply();
        }

        if (_label == null)
        {
            _label = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(),
            };
            _label.normal.textColor = new Color(0.27f, 0.19f, 0.13f);
        }

    }

    private void DrawCircle(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, _circle);
        GUI.color = previous;
    }

    private void DrawLine(Vector2 start, Vector2 end, float thickness, Color color)
    {
        Matrix4x4 previous = GUI.matrix;
        Vector2 direction = end - start;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, start);
        DrawRect(new Rect(start.x, start.y - thickness / 2f, direction.magnitude, thickness), color);
        GUI.matrix = previous;
    }
}
