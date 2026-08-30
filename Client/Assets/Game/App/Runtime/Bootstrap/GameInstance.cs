using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)] //Awake 순서 지정 ( 우선순위 가장 높음(우선 실행)
//단, -1000보다 작은 값이 지정된 스크립트가 있으면 해당 스크립트가 먼저 실행됩니다.
public class GameInstance : MonoBehaviour
{
    private static GameInstance _instance = null;

    [SerializeField] private UIRoot _uiRoot;
    [SerializeField] private PrefabCatalog _prefabCatalog;

    //서비스 초기화가 중복 실행되는 것을 방지합니다.
    private bool _isInitialized = false;

    public AppServices Services { get; private set; }
    public bool IsInitialized => _isInitialized;
    public bool HasConfiguration => _uiRoot != null && _prefabCatalog != null;

    public static GameInstance Instance
    {
        get
        {
            Initialize();
            return _instance;
        }
    }

    /*AppServices 와 extervalServices등을 Has a 관계로 관리할 것임 Initialze 포함 필수*/
    private static void Initialize()
    {
        if (null != _instance )
        {
            // for doublecheck
            _instance.InitializeInstance(); 
            return;
        }
        //인스턴스를 찾습니다. 있으면 ㅇㅋ //MonoBehaviour는 new로 생성할 수 없으므로 FindFirstObjectByType를 사용합니다.
        _instance = FindFirstObjectByType<GameInstance>();

        if (null !=  _instance)
        {
            _instance.InitializeInstance();
            return;
        }
        //방어코드 :  없으면 새로 만듭니다.( 싱글통으로 관리하므로 하나만 있음을 보장해야 합니다.)
        //go에 스크립트 붙습니다( 모든 물체의 최상위 루트라고 보면됨)
        GameObject go = new GameObject("@GameInstance");
        _instance = go.AddComponent<GameInstance>();
        //씬에 있던 객체든 새로 만든 객체든 서비스 초기화를 보장합니다.
        _instance.InitializeInstance();
    }

       

    private void Awake()
    {
        //2번 생성을 방지하는 것임
        if (null != _instance  && this != _instance)
        {
            // 나 (스크립트) 가 붙어있는 오브젝트를 파괴합니다.
            Destroy(gameObject);
            return;
        }

        _instance = this;

        InitializeInstance();
    }

    private void InitializeInstance()
    {
        if (_isInitialized)
        {
            return;
        }
        //InitializeServices 내부에서 Instance를 다시 접근해도
        //초기화가 무한 반복되지 않도록 먼저 설정합니다.
        _isInitialized = true;

        //씬 바뀌어도 안터집니다.
        DontDestroyOnLoad(gameObject);

        EnsureEventSystem();
        InitializeServices();
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("@EventSystem");
        eventSystemObject.transform.SetParent(transform, false);
        eventSystemObject.AddComponent<EventSystem>();

        InputSystemUIInputModule inputModule =
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
        inputModule.AssignDefaultActions();
    }

    /// <summary>
    /// 씬에 직렬화된 GameInstance가 없는 경우 공통 부트스트랩이 의존성을 먼저 주입할 때 사용합니다.
    /// 초기화가 끝난 인스턴스의 구성을 런타임에 바꾸는 용도로는 사용할 수 없습니다.
    /// </summary>
    public void Configure(UIRoot uiRoot, PrefabCatalog prefabCatalog)
    {
        if (_isInitialized)
        {
            throw new InvalidOperationException(
                "초기화가 끝난 GameInstance의 구성은 변경할 수 없습니다.");
        }

        _uiRoot = uiRoot != null
            ? uiRoot
            : throw new ArgumentNullException(nameof(uiRoot));
        _prefabCatalog = prefabCatalog != null
            ? prefabCatalog
            : throw new ArgumentNullException(nameof(prefabCatalog));
    }

    private void InitializeServices()
    {
        if (_uiRoot == null)
        {
            throw new InvalidOperationException(
                "GameInstance에 UIRoot가 연결되지 않았습니다.");
        }

        if (_prefabCatalog == null)
        {
            throw new InvalidOperationException(
                "GameInstance에 PrefabCatalog가 연결되지 않았습니다.");
        }

        Services = AppCompositionRoot.Build(_uiRoot, _prefabCatalog);
    }

    private void Update()
    {
        Services?.Network.Pump();
        Services?.NetworkDebug.PumpNotifications();
        Services?.Input.Update();
    }

    private void OnDestroy()
    {
        if (this ==_instance) 
        {
            // 소유한 멤버 정리
            Services?.Dispose();
            Services = null;

            // 자신을 가리키는 참조 정리
            _instance = null;
            //할당해제 안하면 누수난다
        }
    }
}
