using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using TMPro;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)] //Awake 순서 지정 ( 우선순위 가장 높음(우선 실행)
//단, -1000보다 작은 값이 지정된 스크립트가 있으면 해당 스크립트가 먼저 실행됩니다.
public class GameInstance : MonoBehaviour
{
    private static GameInstance _instance = null;

    [SerializeField] private UIRoot _uiRoot;
    [SerializeField] private PrefabCatalog _prefabCatalog;

    [Tooltip("서버 접속·heartbeat·Vivox 수치입니다. 반드시 연결해야 합니다 — "
        + "비어 있으면 AppCompositionRoot.Build가 서비스를 만들지 못해 Services가 null이 되고, "
        + "그 씬의 EntryPoint가 전부 NullReferenceException으로 무너집니다. "
        + "Create > Game > App > Project Config로 에셋을 만들어 연결하세요.")]
    [SerializeField] private ProjectConfig _projectConfig;

    //서비스 초기화가 중복 실행되는 것을 방지합니다.
    private bool _isInitialized = false;

    public AppServices Services { get; private set; }
    public bool IsInitialized => _isInitialized;
    public bool HasConfiguration => _uiRoot != null && _prefabCatalog != null;
    public Func<bool> EscapeHandler { get; set; }

    public static GameInstance Instance
    {
        get
        {
            Initialize();
            return _instance;
        }
    }

    /// <summary>
    /// 이미 살아 있는 인스턴스입니다. <b>없으면 null 이고, 만들지 않습니다.</b>
    /// </summary>
    /// <remarks>
    /// <see cref="Instance"/>는 없으면 <c>@GameInstance</c>를 새로 만들고
    /// <see cref="Object.DontDestroyOnLoad"/>까지 부릅니다. 게임이 돌 때는 그게 방어책이지만,
    /// <b>부수 효과를 감당할 수 없는 자리</b>에서는 곤란합니다 - 에디트 모드 테스트에서
    /// DontDestroyOnLoad 는 오류이고, 소리 한 번 내려다 게임 인스턴스가 통째로 생깁니다.
    ///
    /// 서비스가 있으면 좋고 없으면 그냥 넘어가는 쪽(<see cref="UIClickSfx"/>)은 이것을 씁니다.
    /// </remarks>
    public static GameInstance Current => _instance;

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

        // 에디터 포커스가 없으면 Unity가 프레임을 멈춥니다. 그러면 Play Mode 중에
        // 인스펙터에서 Config 수치를 만지는 순간 Game 뷰가 정지해 "바꾸면서 체감하기"가
        // 성립하지 않고, Destroy()나 타이머처럼 시간에 의존하는 코드도 같이 멈춰
        // 디버깅 결과를 오해하게 됩니다. Player Settings 대신 여기서 켜는 이유는
        // 빌드에서도 동일하게 적용되고, 프로젝트 설정 파일을 건드리지 않기 때문입니다.
        Application.runInBackground = true;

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
    public void Configure(
        UIRoot uiRoot, PrefabCatalog prefabCatalog, ProjectConfig projectConfig)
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
        // ProjectConfig도 필수다. Vivox 자격 증명이 비어 있으면 VivoxSdkGateway 생성자가
        // 던지므로, 코드 기본값 인스턴스로는 서비스 조립이 성립하지 않는다.
        _projectConfig = projectConfig != null
            ? projectConfig
            : throw new ArgumentNullException(nameof(projectConfig));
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

        Services = AppCompositionRoot.Build(_uiRoot, _prefabCatalog, _projectConfig);
    }

    private void Update()
    {
        Services?.Network.Pump();
        Services?.UdpNetwork.Pump();
        Services?.NetworkDebug.PumpNotifications();

        // 호스트 시계 probe 주기입니다. Pump 뒤에 두는 것은, 이번 프레임에 도착한
        // 응답을 반영한 뒤 다음 probe를 보내기 위해서입니다.
        Services?.HostSession.Tick();

        Services?.Input.Update();

        PumpEscape();
    }

    /// <summary>
    /// Esc를 맨 위 UI 하나에만 전달합니다. 모달이 있으면 일반 창보다 우선하며, 각 UI가
    /// 키를 직접 읽지 않도록 입력은 여기 한 곳에서만 읽습니다.
    /// </summary>
    private void PumpEscape()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            return;

        // 텍스트 입력 중 ESC는 해당 입력을 벗어나는 데 먼저 사용합니다. 여기서 일반 창을
        // 닫으면 WaitingRoom 채팅 ESC 한 번에 음성 창까지 함께 닫힙니다.
        GameObject selected = EventSystem.current?.currentSelectedGameObject;
        TMP_InputField selectedInput = selected != null
            ? selected.GetComponent<TMP_InputField>()
            : null;
        if (selectedInput != null)
            return;

        if (EscapeHandler?.Invoke() == true)
            return;

        UIModal topModal = Services?.UI?.TopModal;
        if (topModal != null && topModal.IsOpen)
        {
            topModal.OnEscape();
            return;
        }

        UIWindow topWindow = Services?.UI?.TopWindow;
        if (topWindow != null && topWindow.IsOpen)
            topWindow.OnEscape();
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
