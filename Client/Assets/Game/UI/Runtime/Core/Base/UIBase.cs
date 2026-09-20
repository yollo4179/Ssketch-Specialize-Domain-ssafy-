using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public abstract class UIBase : MonoBehaviour
{
    private readonly Dictionary<Type, UnityEngine.Object[]> _bindings =
        new Dictionary<Type, UnityEngine.Object[]>();

    public bool IsInitialized { get; private set; }
    public bool IsOpen { get; private set; }
    public RectTransform RectTransform { get; private set; }
    public abstract eUILayer Layer { get; }

    internal void Initialize()
    {
        if (IsInitialized)
        {
            throw new InvalidOperationException($"{name} UI는 이미 초기화되었습니다.");
        }

        RectTransform = transform as RectTransform;
        IsInitialized = true;
        OnInitialize();

        // OnInitialize 뒤입니다. 파생 화면이 여기서 버튼을 켜거나 옮기는 일이 있어서,
        // 먼저 훑으면 그때 드러나는 버튼을 놓칩니다.
        UIClickSfx.Attach(gameObject);
    }
    

    internal void OpenFromManager()
    {
        SetOpenState(true);
    }

    internal void CloseFromManager()
    {
        SetOpenState(false);
    }

    protected virtual void OnInitialize()
    {
        //깡통
    }

    protected virtual void OnOpened()
    {
        //깡통
    }

    protected virtual void OnClosed()
    {
        //깡통
    }

    protected void Bind<T>(Type enumType) where T : UnityEngine.Object
    {
        if (enumType == null)
        {
            throw new ArgumentNullException(
                nameof(enumType), "바인딩에 사용할 enum 타입이 전달되지 않았습니다.");
        }

        if (!enumType.IsEnum)
        {
            throw new ArgumentException(
                "바인딩 타입은 enum이어야 합니다.", nameof(enumType));
        }

        string[] names = Enum.GetNames(enumType); //이넘 멤버들을 가져옵니다.( 이름을 문자열로)
        UnityEngine.Object[] objects = new UnityEngine.Object[names.Length]; //배열을 동적할당

        for (int i = 0; i < names.Length; i++)
        {

            //리플랙션 수행,클래스 이름과 타입이 동일한지? 재귀로 가져옵니다.
            objects[i] = typeof(T) == typeof(GameObject) //T가 GameObject인 경우,
                ? Utils.FindChild(gameObject, names[i], true) //GameObject를 찾습니다.
                : Utils.FindChild<T>(gameObject, names[i], true); //Component를 찾습니다.

            if (objects[i] == null)
            {
                LogPrinter.LogWarning(
                    $"[{GetType().Name}] Failed to bind {typeof(T).Name}: {names[i]}",
                    this);
            }
        }

        _bindings[typeof(T)] = objects; //Enum ... eEnd
    }

    protected T Get<T>(int index) where T : UnityEngine.Object  //Enum의 인덱스를 받아서 해당 타입의 오브젝트를 반환합니다.
    {
        if (!_bindings.TryGetValue(typeof(T), out UnityEngine.Object[] objects))
        {
            return null;
        }

        if (index < 0 || index >= objects.Length)
        {
            LogPrinter.LogWarning($"[{GetType().Name}] UI binding index is out of range: {index}", this);
            return null;
        }

        return objects[index] as T;
    }

    //BaseUI 가져오기

    protected GameObject GetObject(int index) => Get<GameObject>(index);
    protected Text GetText(int index) => Get<Text>(index);
    protected Button GetButton(int index) => Get<Button>(index);
    protected Image GetImage(int index) => Get<Image>(index);

    private void SetOpenState(bool isOpen)
    {
        if (IsOpen == isOpen)
        {
            if (gameObject.activeSelf != isOpen)
            {
                gameObject.SetActive(isOpen);
            }

            return;
        }

        IsOpen = isOpen;
        gameObject.SetActive(isOpen);

        if (isOpen)
        {
            // 열 때마다 다시 훑습니다. 닫혀 있는 동안 목록 행처럼 새로 생긴 버튼을
            // 잡기 위해서입니다. 이미 단 버튼은 UIClickSfx 가 표시를 보고 건너뜁니다.
            UIClickSfx.Attach(gameObject);
            OnOpened();
        }
        else
        {
            OnClosed();
        }
    }
}
