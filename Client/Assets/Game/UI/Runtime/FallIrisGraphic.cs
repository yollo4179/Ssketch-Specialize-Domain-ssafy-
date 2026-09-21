using UnityEngine;
using UnityEngine.UI;

/// <summary>Aspect-correct circular opening with a soft black edge; no shader dependency.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class FallIrisGraphic : MaskableGraphic
{
    private float _closure;
    public void SetFrame(float closure, float opacity)
    {
        _closure = Mathf.Clamp01(closure);
        color = new Color(0f, 0f, 0f, Mathf.Clamp01(opacity));
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        Vector2 center = rect.center;
        float outside = rect.size.magnitude * .51f;
        float radius = outside * (1f - _closure);
        const int segments = 128;
        for (int i = 0; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Color transparent = color;
            transparent.a = _closure >= 1f ? color.a : 0f;
            vh.AddVert(center + dir * radius, transparent, Vector2.zero);
            vh.AddVert(center + dir * (radius + 24f * (1f - _closure)), color, Vector2.zero);
            vh.AddVert(center + dir * outside, color, Vector2.zero);
            if (i == 0) continue;
            int n = i * 3;
            vh.AddTriangle(n - 3, n, n + 1);
            vh.AddTriangle(n - 3, n + 1, n - 2);
            vh.AddTriangle(n - 2, n + 1, n + 2);
            vh.AddTriangle(n - 2, n + 2, n - 1);
        }
    }
}
