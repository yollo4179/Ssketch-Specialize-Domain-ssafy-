using System;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class UIRoot : MonoBehaviour
{
    /*
     * FixedRoot  : PlayerHud, Crosshair처럼 항상 고정된 UI
     * WindowRoot : InventoryWindow, ShopWindow처럼 포커스 순서가 필요한 일반 창
     * PopupRoot  : QuestCompletePopup, RewardPopup처럼 플레이를 막지 않는 강조 알림
     * ModalRoot  : PurchaseConfirmModal, DeleteConfirmModal처럼 뒤쪽 입력을 차단하는 확인 창
     * ToastRoot  : ExperienceToast, FriendOnlineToast처럼 잠시 표시된 뒤 사라지는 짧은 알림
     * SystemRoot : LoadingView, ScreenFade처럼 항상 최상단에 표시되는 시스템 UI
     */
    [SerializeField] private RectTransform _fixedRoot;
    [SerializeField] private RectTransform _windowRoot;
    [SerializeField] private RectTransform _popupRoot;
    [SerializeField] private RectTransform _modalRoot;
    [SerializeField] private RectTransform _toastRoot;
    [SerializeField] private RectTransform _systemRoot;

    public RectTransform FixedRoot => _fixedRoot;
    public RectTransform WindowRoot => _windowRoot;
    public RectTransform PopupRoot => _popupRoot;
    public RectTransform ModalRoot => _modalRoot;
    public RectTransform ToastRoot => _toastRoot;
    public RectTransform SystemRoot => _systemRoot;

    /// <summary>
    /// 시작 씬을 거치지 않고 특정 게임 씬을 직접 실행할 때 사용할 UI 계층을 만듭니다.
    /// 일반 실행에서는 StartScene에 배치된 UIRoot를 그대로 사용합니다.
    /// </summary>
    public static UIRoot CreateRuntime(Transform parent)
    {
        GameObject rootObject = new GameObject("@UIRoot");
        rootObject.transform.SetParent(parent, false);
        UIRoot uiRoot = rootObject.AddComponent<UIRoot>();

        GameObject canvasObject = new GameObject(
            "Canvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(rootObject.transform, false);

        int uiLayer = LayerMask.NameToLayer("UI");
        if (uiLayer >= 0)
        {
            canvasObject.layer = uiLayer;
        }

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform canvasTransform =
            canvasObject.GetComponent<RectTransform>();
        uiRoot._fixedRoot = CreateLayer("FixedRoot", canvasTransform, uiLayer);
        uiRoot._windowRoot = CreateLayer("WindowRoot", canvasTransform, uiLayer);
        uiRoot._popupRoot = CreateLayer("PopupRoot", canvasTransform, uiLayer);
        uiRoot._modalRoot = CreateLayer("ModalRoot", canvasTransform, uiLayer);
        uiRoot._toastRoot = CreateLayer("ToastRoot", canvasTransform, uiLayer);
        uiRoot._systemRoot = CreateLayer("SystemRoot", canvasTransform, uiLayer);
        return uiRoot;
    }

    internal void ValidateConfiguration()
    {
        if (_fixedRoot == null)
        {
            throw new InvalidOperationException("UIRoot에 FixedRoot가 연결되지 않았습니다.");
        }

        if (_windowRoot == null)
        {
            throw new InvalidOperationException("UIRoot에 WindowRoot가 연결되지 않았습니다.");
        }

        if (_popupRoot == null)
        {
            throw new InvalidOperationException("UIRoot에 PopupRoot가 연결되지 않았습니다.");
        }

        if (_modalRoot == null)
        {
            throw new InvalidOperationException("UIRoot에 ModalRoot가 연결되지 않았습니다.");
        }

        if (_toastRoot == null)
        {
            throw new InvalidOperationException("UIRoot에 ToastRoot가 연결되지 않았습니다.");
        }

        if (_systemRoot == null)
        {
            throw new InvalidOperationException("UIRoot에 SystemRoot가 연결되지 않았습니다.");
        }
    }

    private static RectTransform CreateLayer(
        string name,
        RectTransform parent,
        int layer)
    {
        GameObject layerObject = new GameObject(name, typeof(RectTransform));
        if (layer >= 0)
        {
            layerObject.layer = layer;
        }

        RectTransform layerTransform =
            layerObject.GetComponent<RectTransform>();
        layerTransform.SetParent(parent, false);
        layerTransform.anchorMin = Vector2.zero;
        layerTransform.anchorMax = Vector2.one;
        layerTransform.offsetMin = Vector2.zero;
        layerTransform.offsetMax = Vector2.zero;
        return layerTransform;
    }
}
