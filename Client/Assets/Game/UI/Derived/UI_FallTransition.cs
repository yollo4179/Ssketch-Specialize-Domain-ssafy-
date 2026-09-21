using UnityEngine;

/// <summary>낙하 시 가장자리에서 가운데로 닫히는 시스템 화면.</summary>
public sealed class UI_FallTransition : UISystem
{
    private enum Graphics { Iris }
    private FallIrisGraphic _iris;

    protected override void OnInitialize()
    {
        var child = new GameObject(nameof(Graphics.Iris), typeof(RectTransform), typeof(CanvasRenderer), typeof(FallIrisGraphic));
        child.transform.SetParent(transform, false);
        var rect = (RectTransform)child.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Bind<FallIrisGraphic>(typeof(Graphics));
        _iris = Get<FallIrisGraphic>((int)Graphics.Iris);
        _iris.raycastTarget = false;
    }

    public void SetFrame(float closure, float opacity = 1f)
    {
        _iris.SetFrame(closure, opacity);
    }
}
