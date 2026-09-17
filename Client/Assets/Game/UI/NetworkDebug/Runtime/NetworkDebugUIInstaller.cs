using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class NetworkDebugUIInstaller : MonoBehaviour
{
    [SerializeField] private UI_NetworkDebug debugUIPrefab;
    private UI_NetworkDebug _instance;
    private UIManager _ui;

    private void Start()
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        if (debugUIPrefab == null)
        {
            LogPrinter.LogWarning("NetworkDebugUIInstaller에 Debug UI 프리팹이 연결되지 않았습니다.", this);
            return;
        }
        AppServices services = GameInstance.Instance.Services;
        _ui = services.UI;
        _instance = Instantiate(debugUIPrefab);
        _ui.RegisterAll(new List<UIBase> { _instance });
        _instance.Attach(services.NetworkDebug, _ui);
    }

    private void Update()
    {
        if (_instance == null || Keyboard.current == null || !Keyboard.current.f8Key.wasPressedThisFrame) return;
        if (_instance.IsOpen) _ui.Close<UI_NetworkDebug>(); else _ui.Open<UI_NetworkDebug>();
    }

    private void OnDestroy()
    {
        if (_instance == null || _ui == null) return;
        _instance.Detach();
        _ui.Unregister(_instance);
        Destroy(_instance.gameObject);
    }
}
