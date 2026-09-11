using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 그리기 모드에서 화면에 뜨는 도구 UI입니다 — 왼쪽에 그림판식 색 팔레트, 마우스 자리에
/// 붓 커서.
/// </summary>
/// <remarks>
/// <para>
/// 이젤에 상호작용하면 <see cref="PaintingEasel.IsPainting"/>이 켜지고 커서 잠금이
/// 풀립니다(그 순간부터 시점이 고정되고 마우스가 자유로워집니다). 이 컴포넌트는 그
/// 상태에서만 그려집니다.
/// </para>
/// <para>
/// <b>프로토타입에서 되살린 것입니다.</b> 그리기가 네트워크로 옮겨가면서 빠져 있었고,
/// 그동안은 색을 숫자키로만 고를 수 있어 무엇을 고른 건지 화면에 보이지 않았습니다.
/// 배치(왼쪽 168px 패널·44px 색 칸·붓 커서)는 프로토타입 그대로지만, 코드는 지금
/// <see cref="CanvasPainter"/> API 에 맞춰 다시 썼습니다.
/// </para>
/// <para>
/// <b>RGB 슬라이더는 되살리지 않았습니다.</b> 네트워크가 색을 팔레트 인덱스(byte)로만
/// 보내기 때문에(<c>NetworkCanvasBinding</c>), 슬라이더로 섞은 자유 색은 그린 사람에게만
/// 보이고 남에게는 엉뚱한 색으로 갑니다. 자유 색을 쓰려면 먼저 와이어 포맷을 바꿔야
/// 합니다. 같은 이유로 "전체 지우기"도 무르기(Ctrl+Z)로 대신합니다 — 캔버스를 통째로
/// 비우는 연산이 프로토콜에 없습니다.
/// </para>
/// <para>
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
    private const float PanelWidth = 168f;
    private const float SwatchSize = 44f;
    private const float SwatchGap = 8f;
    private const float PanelPadding = 14f;

    private CanvasPainter _painter;
    private PaintingEasel _easel;

    private Texture2D _pixel;
    private GUIStyle _label;
    private GUIStyle _button;

    private void Awake()
    {
        _painter = GetComponent<CanvasPainter>();
        _easel = GetComponent<PaintingEasel>();
    }

    private void OnDestroy()
    {
        if (_pixel != null) Destroy(_pixel);
    }

    private void OnGUI()
    {
        // 이젤이 없는 캔버스(밤에 보강하는 그림)에서는 PaintingEasel 이 붙어 있지 않습니다.
        // 그때는 CanvasPainter 가 켜 두는 플래그를 봅니다.
        bool active = _easel != null ? _easel.IsPainting : _painter.ExternalPaintingActive;
        if (!active) return;

        EnsureResources();

        int count = _painter.PaletteColors.Count;
        float panelHeight = PanelPadding * 2f + count * (SwatchSize + SwatchGap) - SwatchGap;

        var panel = new Rect(24f, (Screen.height - panelHeight) * 0.5f, PanelWidth, panelHeight);
        DrawRect(panel, new Color(0.10f, 0.09f, 0.11f, 0.82f));

        DrawPalette(panel);
        DrawBrushCursor();
    }

    /// <summary>색 칸입니다. 고른 칸에는 밝은 테두리를 둘러 어느 색인지 보이게 합니다.</summary>
    private void DrawPalette(Rect panel)
    {
        var colors = _painter.PaletteColors;
        float x = panel.x + PanelPadding;
        float y = panel.y + PanelPadding;

        for (int i = 0; i < colors.Count; i++)
        {
            var cell = new Rect(x, y, PanelWidth - PanelPadding * 2f, SwatchSize);

            bool selected = !_painter.EraserActive && _painter.SelectedColorIndex == i;
            if (selected) DrawRect(Grow(cell, 3f), new Color(1f, 0.95f, 0.75f, 0.95f));

            DrawRect(cell, colors[i]);

            // 클릭 판정은 그리는 것과 같은 사각형으로 봅니다.
            if (Event.current.type == EventType.MouseDown
                && Event.current.button == 0
                && cell.Contains(Event.current.mousePosition))
            {
                _painter.SelectColor(i);
                Event.current.Use();
            }

            GUI.Label(new Rect(cell.x + 6f, cell.y + 12f, 40f, 20f), (i + 1).ToString(), _label);
            y += SwatchSize + SwatchGap;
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
        if (_pixel == null)
        {
            _pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _pixel.SetPixel(0, 0, Color.white);
            _pixel.Apply();
        }

        if (_label == null)
        {
            _label = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            _label.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        }

        _button = _button ?? new GUIStyle(GUI.skin.button);
    }
}
