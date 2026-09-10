using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 아이템을 손에 든 동안 화면 중앙에 띄우는 십자 조준선입니다.
///
/// 표시 조건을 무기 타입이 아니라 <see cref="PlayerActionGate.CanShowCrosshair"/>에 연결하기
/// 때문에, 앞으로 추가될 아이템도 획득 시 <c>NotifyPickedUp</c>만 부르면(홀스터·놓기·행동
/// 게이트가 동작하려면 어차피 필수입니다) 별도 작업 없이 조준선이 따라옵니다.
///
/// <b>조준 중에만 보입니다.</b> 1인칭은 화면 중앙이 곧 조준선이라 항상 조준 상태이고,
/// 3인칭에서는 우클릭 견착에 들어갔을 때만 뜹니다. 3인칭에서 그냥 들고 있을 때 조준선을
/// 띄우면, 카메라가 어깨 뒤에 있어 표시 위치와 실제 탄착점이 어긋나 보입니다.
///
/// 조준 기준점은 <see cref="WeaponAiming.GetAimScreenPoint"/>와 같은 화면 중앙이라,
/// 표시 위치와 실제 탄착점이 구조적으로 어긋나지 않습니다.
///
/// 프리팹이 아직 없어 자식 이미지를 절차적으로 만듭니다. 프리팹이 생기면
/// UI_DEVELOPMENT_RULES.md 5절대로 enum 바인딩으로 바꾸면 됩니다.
/// </summary>
public sealed class UI_Crosshair : UIFixed
{
    [Tooltip("십자 막대 하나의 길이(실제 화면 픽셀). 캔버스 배율과 무관하게 유지됩니다.")]
    [SerializeField] private float _armLength = 12f;

    [Tooltip("십자 막대의 두께(실제 화면 픽셀).")]
    [SerializeField] private float _armThickness = 2f;

    [Tooltip("중앙에서 막대가 시작되기까지 비워 두는 간격(실제 화면 픽셀).")]
    [SerializeField] private float _centerGap = 5f;
    [SerializeField] private Color _color = new Color(1f, 1f, 1f, 0.85f);

    private RectTransform _root;
    private Canvas _canvas;

    protected override void OnInitialize()
    {
        base.OnInitialize();
        BuildIfNeeded();
        SetVisible(false);
    }

    private void Update()
    {
        if (!IsInitialized)
        {
            return;
        }

        // 커서 잠금 상태는 조건에 넣지 않습니다. 에디터에서는 Game 뷰 포커스에 따라
        // 수시로 풀려서, 아이템을 들고 있어도 조준선이 안 뜨는 원인이었습니다.
        // 전체 화면 UI나 붓질 중 숨기는 것, 그리고 시점 조건은 PlayerActionGate가 처리합니다.
        SetVisible(PlayerActionGate.CanShowCrosshair);
        ApplyScaleCompensation();
    }

    /// <summary>CanvasScaler가 화면 크기에 따라 UI를 확대·축소하는데, 조준선은 해상도와
    /// 무관하게 같은 픽셀 크기로 보여야 합니다. 캔버스 배율의 역수를 걸어 상쇄합니다.
    ///
    /// 이걸 안 하면 Game 뷰가 작을 때 배율이 0.3배까지 내려가, 막대가 1픽셀 미만이 되어
    /// 화면에 사실상 아무것도 보이지 않습니다.</summary>
    private void ApplyScaleCompensation()
    {
        if (_root == null)
        {
            return;
        }

        if (_canvas == null)
        {
            _canvas = GetComponentInParent<Canvas>();
        }

        float factor = _canvas != null && _canvas.scaleFactor > 0.0001f
            ? _canvas.scaleFactor
            : 1f;

        _root.localScale = Vector3.one / factor;
    }

    private void SetVisible(bool visible)
    {
        if (_root != null && _root.gameObject.activeSelf != visible)
        {
            _root.gameObject.SetActive(visible);
        }
    }

    private void BuildIfNeeded()
    {
        if (_root != null)
        {
            return;
        }

        GameObject rootObject = new GameObject("Crosshair", typeof(RectTransform));
        _root = rootObject.GetComponent<RectTransform>();
        _root.SetParent(transform, false);
        Center(_root);
        _root.sizeDelta = Vector2.zero;

        float offset = _centerGap + _armLength * 0.5f;

        AddArm("ArmUp", new Vector2(_armThickness, _armLength), new Vector2(0f, offset));
        AddArm("ArmDown", new Vector2(_armThickness, _armLength), new Vector2(0f, -offset));
        AddArm("ArmLeft", new Vector2(_armLength, _armThickness), new Vector2(-offset, 0f));
        AddArm("ArmRight", new Vector2(_armLength, _armThickness), new Vector2(offset, 0f));
    }

    private void AddArm(string armName, Vector2 size, Vector2 position)
    {
        GameObject arm = new GameObject(armName, typeof(RectTransform), typeof(Image));
        RectTransform rect = arm.GetComponent<RectTransform>();
        rect.SetParent(_root, false);
        Center(rect);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        Image image = arm.GetComponent<Image>();
        image.color = _color;
        image.raycastTarget = false;
    }

    private static void Center(RectTransform rect)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one;
    }
}
