using System;
using UnityEngine;

/// <summary>
/// 대기 마당의 거울입니다. 앞에서 E를 누르면 로컬 캐릭터의 <b>외형만</b> 이 거울이
/// 맡은 캐릭터로 갈아 끼웁니다.
///
/// <b>왜 캐릭터를 새로 만들지 않는가.</b> 로컬 플레이어에는 EntryPoint가 붙여 놓은 것이
/// 많습니다 — <see cref="PlayerInteractor"/>, 카메라 추적 대상(<c>CameraTarget</c>),
/// 호스트 권위 바인딩, 무기 손 부착점. 프리팹을 지웠다 다시 만들면 그 연결을 전부 다시
/// 걸어야 하고, 하나라도 빠뜨리면 조작이 죽습니다. 그래서 루트(콜라이더·모터·입력·네트워크)는
/// 그대로 두고 <see cref="CharacterRig.VisualRoot"/> 아래 외형 계층만 교체합니다.
///
/// 바꾼 뒤에는 외형을 참조하던 부품들을 다시 걸어 줍니다 — <see cref="CharacterRig.Rebind"/>,
/// <see cref="PlayerAnimatorDriver.Configure"/>, <see cref="CharacterMotor.Configure"/>,
/// <see cref="LocalFirstPersonVisibility.Configure"/>. 하나라도 빠지면 몸이 안 돌거나
/// 1인칭에서 제 머리가 보입니다.
///
/// <b>방에도 알립니다.</b> 예전에는 로컬 외형만 바꾸고 끝냈습니다 — 그러면 내 화면에서만
/// 모습이 바뀌고 남들에게는 예전 캐릭터 그대로라, 거울이 "작동하지 않는" 것처럼 보였습니다.
/// 지금은 <see cref="IRoomService.ChangeSkinAsync"/> 로 방 스킨 번호까지 바꿉니다. 번호는
/// <see cref="CharacterSkinCatalog.TryResolveIdentifier"/> 가 캐릭터에서 되찾습니다.
///
/// <b>보내기를 기다리지 않고 먼저 갈아입습니다.</b> 왕복을 기다리면 E 를 누르고도 한
/// 박자 뒤에 바뀌고, 방 없이 도는 단독 씬에서는 영영 안 바뀝니다. 남들 화면이 따라오는
/// 것은 서버가 되돌려 주는 알림(1023)이 맡습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkinMirror : MonoBehaviour, IInteractable
{
    [SerializeField] private ePrefabId _skin = ePrefabId.NONE;
    [SerializeField] private string _skinDisplayName = "";
    [SerializeField, Min(0.5f)] private float _interactionRange = 3.2f;

    private PrefabFactory _prefabs;
    private PlayerAnimationConfig _animationConfig;
    private PlayerMovementConfig _movementConfig;
    private CharacterSkinCatalog _skinCatalog;

    public ePrefabId Skin => _skin;

    public float InteractionRange => _interactionRange;

    public string InteractPromptText =>
        string.IsNullOrEmpty(_skinDisplayName)
            ? "E : 모습 바꾸기"
            : $"E : {_skinDisplayName} 모습으로 바꾸기";

    /// <summary>거울은 한 번에 끝나는 상호작용이라 이동을 잠그지 않습니다.</summary>
    public bool HoldsInteractorInPlace => false;

    /// <summary>마당 부트스트랩이 거울마다 담당 캐릭터와 설정을 넣어 줍니다.
    /// 설정이 없으면 외형은 바뀌지만 애니메이션·회전 재연결을 못 하므로 경고합니다.</summary>
    /// <param name="skinCatalog">
    /// 캐릭터를 방 스킨 번호로 되돌리는 표입니다. 없으면 외형만 바꾸고 방에는 알리지
    /// 않습니다 — 방 없이 도는 단독 씬에서는 그것이 정상입니다.
    /// </param>
    public void Configure(
        PrefabFactory prefabs,
        ePrefabId skin,
        string displayName,
        PlayerAnimationConfig animationConfig,
        PlayerMovementConfig movementConfig,
        CharacterSkinCatalog skinCatalog = null)
    {
        _prefabs = prefabs;
        _skin = skin;
        _skinDisplayName = displayName;
        _animationConfig = animationConfig;
        _movementConfig = movementConfig;
        _skinCatalog = skinCatalog;
    }

    public bool CanInteract(Vector3 interactorPosition) =>
        _skin != ePrefabId.NONE
        && Vector3.Distance(interactorPosition, transform.position) <= _interactionRange;

    /// <summary>
    /// 외형을 갈아입고 방에도 알립니다.
    /// </summary>
    /// <remarks>
    /// 교체 절차 자체는 <see cref="CharacterSkinSwapper"/>가 갖고 있습니다 — 대기방의
    /// 스킨 패드도 같은 절차를 써야 하기 때문입니다. 거울에 남는 몫은 "어느 스킨인가"와
    /// "방에 알리기"뿐입니다.
    /// </remarks>
    public void Interact()
    {
        GameObject player = FindLocalPlayer();
        if (player == null)
        {
            LogPrinter.LogWarning("[SkinMirror] 로컬 플레이어를 찾지 못했습니다.", this);
            return;
        }

        // 이미 그 모습이면 TrySwapVisual 이 false 를 돌려줍니다. 그래도 방에는 알립니다 —
        // 내 화면과 방 명단이 어긋난 상태에서 눌렀을 때 맞춰 줄 길이 필요합니다.
        CharacterSkinSwapper.TrySwapVisual(
            player, _skin, _prefabs, _animationConfig, _movementConfig, this);

        AnnounceToRoom();
    }

    /// <summary>
    /// 바꾼 모습을 방에 알립니다. 이것이 있어야 <b>남들 화면에서도</b> 바뀝니다.
    /// </summary>
    /// <remarks>
    /// 실패해도 로컬 외형은 되돌리지 않습니다. 되돌리면 E 를 눌렀는데 모습이 돌아오는
    /// 것으로 보여 더 헷갈립니다 — 대신 왜 안 갔는지를 로그로 남깁니다.
    ///
    /// <b>서버가 거부하는 경우가 있습니다.</b> 방 상태가 <c>Waiting</c> 이 아니면
    /// 스킨 변경이 <c>InvalidState</c> 로 막힙니다(RoomHandler). 게임이 시작된 뒤에는
    /// 거울이 로컬 외형만 바꾸게 되는데, 그것이 지금의 서버 규칙입니다.
    /// </remarks>
    /// <summary>
    /// 로컬 플레이어를 찾습니다.
    /// </summary>
    /// <remarks>
    /// <see cref="PlayerInteractor"/>를 가진 유일한 캐릭터가 로컬 플레이어입니다 — 원격
    /// 캐릭터에는 붙지 않습니다.
    ///
    /// <b>대기방에서는 null 입니다.</b> 대기방 무대(<c>DevWaitingRoomStage</c>)는 로컬
    /// 플레이어에 <see cref="PlayerInteractor"/>를 붙이지 않습니다 — 인게임
    /// (<c>InGameEntryPoint</c>)만 붙입니다. 그래서 대기방에 세워진 거울은 눌러도 아무
    /// 일도 일어나지 않습니다. 스킨 변경은 대기방에서는 스킨 패드가 담당하고, 그쪽은
    /// 무대가 들고 있는 캐릭터를 직접 넘기므로 이 함수를 쓰지 않습니다.
    ///
    /// 이 찾기를 공용 <see cref="CharacterSkinSwapper"/>에 두지 않는 이유가 그것입니다 —
    /// 대기방에서 부르면 null 이라, 공용에 두면 잘못 쓰기를 부릅니다.
    /// </remarks>
    private static GameObject FindLocalPlayer()
    {
        var interactor = FindFirstObjectByType<PlayerInteractor>();
        return interactor != null ? interactor.gameObject : null;
    }

    private async void AnnounceToRoom()
    {
        if (_skinCatalog == null) return;

        if (!_skinCatalog.TryResolveIdentifier(_skin, out uint skinIdentifier))
        {
            LogPrinter.LogWarning(
                $"[SkinMirror] {_skin} 이 스킨 표에 없어 방에 알리지 못했습니다. "
                + "CharacterSkinCatalog 에 넣으면 남들 화면에도 반영됩니다.", this);
            return;
        }

        GameInstance instance = GameInstance.Instance;
        AppServices services = instance != null ? instance.Services : null;
        if (services == null || services.Room == null) return;

        // 방에 들어와 있지 않으면 알릴 상대가 없습니다. 단독 씬에서 정상입니다.
        if (services.Room.Current == null) return;

        try
        {
            RoomCommandResult result = await services.Room.ChangeSkinAsync(
                skinIdentifier, services.ProjectConfig.RequestTimeout);

            if (!result.IsSuccess)
            {
                LogPrinter.LogWarning(
                    $"[SkinMirror] 방에 스킨 {skinIdentifier} 를 알리지 못했습니다 "
                    + $"({result.Result}). 내 화면에서만 바뀐 상태입니다.", this);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception, this);
        }
    }

}
