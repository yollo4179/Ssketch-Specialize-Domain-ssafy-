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

    public void Interact()
    {
        GameObject player = FindLocalPlayer();
        if (player == null)
        {
            LogPrinter.LogWarning("[SkinMirror] 로컬 플레이어를 찾지 못했습니다.", this);
            return;
        }

        var rig = player.GetComponent<CharacterRig>();
        if (rig == null)
        {
            LogPrinter.LogWarning("[SkinMirror] 로컬 플레이어에 CharacterRig 가 없습니다.", player);
            return;
        }

        if (_prefabs == null)
        {
            LogPrinter.LogWarning("[SkinMirror] PrefabFactory 가 없습니다. Configure 가 호출되지 않았습니다.", this);
            return;
        }

        GameObject source = _prefabs.Create(_skin);
        if (source == null)
        {
            LogPrinter.LogWarning($"[SkinMirror] {_skin} 프리팹을 만들지 못했습니다.", this);
            return;
        }

        // 원본에서 "무엇이 외형이고 어느 것이 머리·손인지"를 읽습니다. 계층 이름을
        // 문자열로 뒤지지 않는 이유는 캐릭터마다 이름이 다르기 때문입니다
        // (UnityChanVisual / CatVisual / DogVisual ...).
        var sourceRig = source.GetComponent<CharacterRig>();
        if (sourceRig == null || sourceRig.VisualRoot == null)
        {
            LogPrinter.LogWarning($"[SkinMirror] {_skin} 에 CharacterRig 가 없어 외형을 옮길 수 없습니다.", this);
            Destroy(source);
            return;
        }

        Transform newVisual = sourceRig.VisualRoot;
        Animator newAnimator = sourceRig.Animator;
        Transform newHead = sourceRig.Head;
        Transform newLeftHand = sourceRig.LeftHand;
        Transform newRightHand = sourceRig.RightHand;

        Transform oldVisual = rig.VisualRoot;
        Vector3 localPosition = oldVisual != null ? oldVisual.localPosition : Vector3.zero;
        Quaternion localRotation = oldVisual != null ? oldVisual.localRotation : Quaternion.identity;
        Vector3 localScale = oldVisual != null ? oldVisual.localScale : Vector3.one;

        // 새 외형을 먼저 옮겨 붙이고 나서 옛 외형을 버립니다. 순서를 바꾸면 한 프레임
        // 동안 외형이 없는 캐릭터가 보입니다.
        newVisual.SetParent(player.transform, false);
        newVisual.localPosition = localPosition;
        newVisual.localRotation = localRotation;
        newVisual.localScale = localScale;

        if (oldVisual != null) Destroy(oldVisual.gameObject);
        Destroy(source);

        rig.Rebind(newVisual, newAnimator, newHead, newLeftHand, newRightHand);

        // 1인칭에서 Renderer 를 꺼도 뼈가 계속 돌도록. DevWaitingRoomStage.BuildLocalPlayer 와
        // 같은 이유입니다.
        newAnimator.applyRootMotion = false;
        newAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        RebindDependents(player, rig, newAnimator);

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

    /// <summary>외형을 참조하던 부품들을 새 외형으로 다시 겁니다.</summary>
    private void RebindDependents(GameObject player, CharacterRig rig, Animator animator)
    {
        var animatorDriver = player.GetComponent<PlayerAnimatorDriver>();
        if (animatorDriver != null && _animationConfig != null)
            animatorDriver.Configure(animator, _animationConfig);

        // 상체 레이어(운반·그리기·아이템)도 Animator를 따로 들고 있습니다. 빠뜨리면
        // 파괴된 Animator를 계속 가리키는데, Update가 null을 검사해 예외 없이 조용히
        // 멈춥니다 — 스킨을 바꾼 뒤 상체 모션만 안 나오는 형태로 나타납니다.
        // 인자는 InGameEntryPoint가 로컬 플레이어에 거는 것과 같습니다(기본값).
        var upperBody = player.GetComponent<PlayerUpperBodyAnimator>();
        if (upperBody != null) upperBody.Configure(animator);

        var visibility = player.GetComponent<LocalFirstPersonVisibility>();
        if (visibility != null) visibility.Configure(rig.VisualRoot);

        var motor = player.GetComponent<CharacterMotor>();
        var controller = player.GetComponent<CharacterController>();
        Camera camera = Camera.main;
        if (motor != null && controller != null && camera != null && _movementConfig != null)
            motor.Configure(controller, rig.VisualRoot, camera.transform, _movementConfig);
    }

    /// <summary>로컬 플레이어는 <see cref="PlayerInteractor"/>를 가진 유일한 캐릭터입니다
    /// — 원격 캐릭터에는 붙지 않습니다.</summary>
    private static GameObject FindLocalPlayer()
    {
        var interactor = FindFirstObjectByType<PlayerInteractor>();
        return interactor != null ? interactor.gameObject : null;
    }
}
