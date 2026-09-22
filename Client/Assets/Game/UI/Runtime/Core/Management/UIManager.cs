using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class UIManager
{
    private readonly UIRoot _uiRoot;
    private readonly Transform _fixedRoot;
    private readonly Transform _windowRoot;
    private readonly Transform _popupRoot;
    private readonly Transform _escapeMenuRoot;
    private readonly Transform _modalRoot;
    private readonly Transform _toastRoot;
    private readonly Transform _systemRoot;

    //모든 UI관리
    private readonly Dictionary<Type, UIBase> _registeredViewsMap =
     new Dictionary<Type, UIBase>();

    //각 레이어 내부의 Z-Order를 아래에서 위 순서로 관리
    private readonly List<UIWindow> _windowOrder = new List<UIWindow>();
    private readonly List<UIPopup> _popupStack = new List<UIPopup>();
    private readonly List<UIModal> _modalStack = new List<UIModal>();

    public UIManager(UIRoot uiRoot)
    {
        _uiRoot = uiRoot != null
            ? uiRoot
            : throw new ArgumentNullException(
                nameof(uiRoot), "UIRoot가 전달되지 않았습니다.");
        _uiRoot.ValidateConfiguration();

        _fixedRoot = _uiRoot.FixedRoot;
        _windowRoot = _uiRoot.WindowRoot;
        _popupRoot = _uiRoot.PopupRoot;
        _escapeMenuRoot = _uiRoot.EscapeMenuRoot;
        _modalRoot = _uiRoot.ModalRoot;
        _toastRoot = _uiRoot.ToastRoot;
        _systemRoot = _uiRoot.SystemRoot;
    }

    public UIRoot Root => _uiRoot;
    public int PopupCount => _popupStack.Count;
    public UIPopup TopPopup => _popupStack.Count > 0 ? _popupStack[_popupStack.Count - 1] : null;

    /// <summary>가장 위에 열려 있는 일반 창입니다. 없으면 null입니다.</summary>
    public UIWindow TopWindow =>
        _windowOrder.Count > 0 ? _windowOrder[_windowOrder.Count - 1] : null;

    /// <summary>가장 위에 열려 있는 모달입니다. 없으면 null입니다.</summary>
    /// <remarks>
    /// Esc처럼 "지금 맨 앞 모달 하나"에만 보내야 하는 입력의 수신자를 고르는 데 씁니다.
    /// 입력을 읽는 쪽은 <see cref="GameInstance"/>입니다.
    /// </remarks>
    public UIModal TopModal => _modalStack.Count > 0 ? _modalStack[_modalStack.Count - 1] : null;

   
    /*For External Access 타입으로 접근 or open close*/
    public T Open<T>() where T : UIBase
    {
        T view = Get<T>();
        OpenRegistered(view);
        return view;
    }
    public void Close<T>() where T : UIBase
    {
        T view = Get<T>();
        CloseRegistered(view);
    }
    public T Get<T>() where T : UIBase
    {
        //모든 UI는 타입을 통해 접근할 수 있습니다.
        if (_registeredViewsMap.TryGetValue(typeof(T), out UIBase view))
        {
            // 파괴된 흔적은 "등록되지 않음"과 같게 다룹니다. 그대로 돌려주면 부르는 쪽이
            // 죽은 오브젝트를 만져 MissingReferenceException 을 맞습니다.
            if (view != null)
            {
                return (T)view;
            }

            PurgeDestroyed(typeof(T));
        }

        throw new KeyNotFoundException(
            $"{typeof(T).Name} UI가 등록되지 않았습니다.");
    }
    /*For External Access*/


   

    /*For Internal system*/
    private void OpenRegistered(UIBase view)
    {
        if (view is UIWindow window)
        {
            OpenOrderedView(window, _windowOrder);
            return;
        }

        if (view is UIPopup popup)
        {
            OpenOrderedView(popup, _popupStack);
            return;
        }

        if (view is UIModal modal)
        {
            OpenOrderedView(modal, _modalStack);
            return;
        }

        if (view is UIFixed fixedView)
        {
            fixedView.OpenFromManager();
            return;
        }

        if (view is UIToast toast)
        {
            toast.OpenFromManager();
            return;
        }

        if (view is UISystem systemView)
        {
            systemView.OpenFromManager();
            return;
        }

        throw new InvalidOperationException(
            $"{view.GetType().Name} 타입은 현재 UIManager에서 지원하지 않습니다.");
    }
    private void CloseRegistered(UIBase view)
    {
        if (view is UIWindow window)
        {
            CloseOrderedView(window, _windowOrder);
            return;
        }

        if (view is UIPopup popup)
        {
            CloseOrderedView(popup, _popupStack);
            return;
        }

        if (view is UIModal modal)
        {
            CloseOrderedView(modal, _modalStack);
            return;
        }

        view.CloseFromManager();
    }

    private static void OpenOrderedView<T>(T view, List<T> order)
        where T : UIBase
    {
        order.Remove(view);
        order.Add(view);

        view.OpenFromManager();
        UpdateZOrder(order);
    }

    private static bool CloseOrderedView<T>(T view, List<T> order)
        where T : UIBase
    {
        if (view == null || !order.Remove(view))
        {
            return false;
        }

        view.CloseFromManager();
        UpdateZOrder(order);
        return true;
    }
    /*For Internal system*/



    public void CloseAllPopups()
    {

        //모든 팝업창 닫기
        for (int i = _popupStack.Count - 1; i >= 0; i--)
        {
            _popupStack[i].CloseFromManager();
        }

        _popupStack.Clear();
    }

  
    public void Clear()
    {
        foreach (UIBase view in _registeredViewsMap.Values)
        {
            if (view != null)
            {
                if (view is UIWindow window)
                {
                    window.FocusRequested -= OnWindowFocusRequested;
                }

                UnityEngine.Object.Destroy(view.gameObject);
            }
        }

        _popupStack.Clear();
        _windowOrder.Clear();
        _modalStack.Clear();
        _registeredViewsMap.Clear();
    }

   
    /*For Register*/
    private void Register(UIBase view, Transform parent)
    {
        //Root에 등록하는 작업 (모든 팝업은 같은 루트에 관리 - popup, fixed ...)
        if (view == null)
        {
            throw new ArgumentNullException(
                nameof(view), "등록할 UI가 전달되지 않았습니다.");
        }
        Type viewType = view.GetType();
        if (_registeredViewsMap.TryGetValue(viewType, out UIBase existing))
        {
            // 살아 있는 UI가 이미 있으면 진짜 중복 등록입니다 — 종전대로 막습니다.
            if (existing != null)
            {
                throw new InvalidOperationException(
                    $"{viewType.Name} UI는 이미 등록되어 있습니다.");
            }

            // 파괴된 흔적만 남은 경우입니다. UIManager는 씬보다 오래 살지만 씬에 속한
            // UI는 씬과 함께 사라지므로, 같은 씬에 다시 들어오면 지난 판의 죽은 항목이
            // 새 등록을 막습니다. 한 판 끝내고 다시 시작할 때 진입점이 여기서 예외를
            // 맞고 중단되어 게임이 통째로 올라오지 않았습니다.
            PurgeDestroyed(viewType);
        }

        view.Initialize();
        view.transform.SetParent(parent, false);
        view.CloseFromManager();

        _registeredViewsMap.Add(viewType, view);

        if (view is UIWindow window)
        {
            window.FocusRequested += OnWindowFocusRequested;
        }
    }
    public void RegisterAll(List<UIBase> uiList)
    {
        if (uiList == null)
        {
            throw new ArgumentNullException(
                nameof(uiList), "등록할 UI 목록이 전달되지 않았습니다.");
        }

        for (int i = 0; i < uiList.Count; i++)
        {
            UIBase ui = uiList[i];
            Register(ui, GetLayerRoot(ui));
        }
    }
    /// <summary>
    /// 파괴된 UI가 남긴 등록 흔적을 모든 목록에서 걷어냅니다.
    /// </summary>
    /// <remarks>
    /// 사전만 지우면 Z-Order 목록에 죽은 참조가 남아, 다음에 그 목록을 훑는 코드가
    /// 같은 종류의 예외를 냅니다. 등록 경로가 하나이므로 정리도 여기 한 곳에서 합니다.
    /// </remarks>
    private void PurgeDestroyed(Type viewType)
    {
        _registeredViewsMap.Remove(viewType);
        _windowOrder.RemoveAll(window => window == null);
        _popupStack.RemoveAll(popup => popup == null);
        _modalStack.RemoveAll(modal => modal == null);
    }

    public void Unregister(UIBase view)
    {
        if (view == null)
        {
            return;
        }

        Type viewType = view.GetType();

        if (!_registeredViewsMap.TryGetValue(
                viewType, out UIBase registeredView)
            || registeredView != view)
        {
            //이미 다른 뷰가 등록되어 있는 경우
            return;
        }

        _registeredViewsMap.Remove(viewType);

        if (view is UIWindow registeredWindow)
        {
            registeredWindow.FocusRequested -= OnWindowFocusRequested;
        }

        if (view is UIWindow window)
        {
            CloseOrderedView(window, _windowOrder);
            return;
        }

        if (view is UIPopup popup)
        {
            CloseOrderedView(popup, _popupStack);
            return;
        }

        if (view is UIModal modal)
        {
            CloseOrderedView(modal, _modalStack);
            return;
        }

        view.CloseFromManager();
    }

    private Transform GetLayerRoot(UIBase view)
    {
        if (view == null)
        {
            throw new ArgumentNullException(
                nameof(view), "레이어를 확인할 UI가 전달되지 않았습니다.");
        }

        return view.Layer switch
        {
            eUILayer.Fixed => _fixedRoot,
            eUILayer.Window => _windowRoot,
            eUILayer.Popup => _popupRoot,
            eUILayer.EscapeMenu => _escapeMenuRoot,
            eUILayer.Modal => _modalRoot,
            eUILayer.Toast => _toastRoot,
            eUILayer.System => _systemRoot,
            _ => throw new ArgumentOutOfRangeException(
                nameof(view.Layer), view.Layer, "지원하지 않는 UI 레이어입니다.")
        };
    }

    private void OnWindowFocusRequested(UIWindow window)
    {
        if (window == null || !window.IsOpen)
        {
            return;
        }

        if (!_registeredViewsMap.TryGetValue(window.GetType(), out UIBase registeredView)
            || registeredView != window)
        {
            return;
        }

        _windowOrder.Remove(window);
        _windowOrder.Add(window);
        UpdateZOrder(_windowOrder);
    }

    /*For Register*/
    private static void UpdateZOrder<T>(IReadOnlyList<T> orderedViews)
        where T : UIBase
    {
        for (int i = 0; i < orderedViews.Count; i++)
        {
            orderedViews[i].transform.SetAsLastSibling();
        }
    }

   
   
}
