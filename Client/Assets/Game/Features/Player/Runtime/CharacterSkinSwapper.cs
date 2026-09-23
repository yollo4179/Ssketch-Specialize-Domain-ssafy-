using UnityEngine;

/// <summary>
/// 로컬 캐릭터의 외형과 CharacterController 설정을 다른 캐릭터의 것으로 갈아 끼웁니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>왜 캐릭터를 새로 만들지 않는가.</b> 로컬 플레이어에는 무대와 EntryPoint가 붙여 놓은
/// 것이 많습니다 — <see cref="PlayerInteractor"/>, 카메라 추적 대상(<c>CameraTarget</c>),
/// 호스트 권위 바인딩, 무기 손 부착점. 프리팹을 지웠다 다시 만들면 그 연결을 전부 다시
/// 걸어야 하고, 하나라도 빠뜨리면 조작이 죽습니다. 그래서 루트(콜라이더·모터·입력·네트워크)는
/// 그대로 두고 <see cref="CharacterRig.VisualRoot"/> 아래 외형 계층을 교체하며,
/// 기존 CharacterController 인스턴스에 새 프리팹의 설정을 적용합니다.
/// </para>
/// <para>
/// <b>왜 공용인가.</b> 스킨을 바꾸는 입구가 여럿입니다 — 대기방의 스킨 패드
/// (<see cref="SkinChangePad"/>)가 지금 쓰는 길이고, 예전에는 대기 마당의 거울만 이
/// 교체를 갖고 있었습니다. 그래서 패드로 바꾸면 <b>남의 화면에서만</b> 바뀌고 자기
/// 화면은 그대로였습니다. 절차를 한곳에 두어 입구가 늘거나 줄어도 동작이 갈리지 않게
/// 합니다.
/// </para>
/// <para>
/// 원격 캐릭터는 이 경로를 쓰지 않습니다. 그쪽은 프리팹을 통째로 다시 세우는 것이 맞고,
/// <see cref="RoomCharacterResolver.ShouldReplace"/>를 보고 스포너가 처리합니다.
/// </para>
/// </remarks>
public static class CharacterSkinSwapper
{
    /// <summary>지금 입고 있는 외형입니다. 모르면 <see cref="ePrefabId.NONE"/>입니다.</summary>
    public static ePrefabId AppliedSkin(GameObject player)
    {
        if (player == null) return ePrefabId.NONE;

        AppliedCharacterSkin applied = player.GetComponent<AppliedCharacterSkin>();
        return applied != null ? applied.Skin : ePrefabId.NONE;
    }

    /// <summary>
    /// 외형을 갈아입히지 않고 "이미 이것을 입고 있다"만 적어 둡니다.
    /// </summary>
    /// <remarks>
    /// 캐릭터를 프리팹째로 <b>새로 만든</b> 쪽이 부릅니다 — 만든 직후에는 갈아입을
    /// 필요가 없는데, 적어 두지 않으면 첫 명단 갱신에서 같은 외형을 한 번 더 입습니다.
    /// </remarks>
    public static void MarkApplied(GameObject player, ePrefabId skin)
    {
        if (player == null) return;

        AppliedCharacterSkin applied = player.GetComponent<AppliedCharacterSkin>();
        if (applied == null) applied = player.AddComponent<AppliedCharacterSkin>();
        applied.Set(skin);
    }

    /// <summary>
    /// <paramref name="player"/>의 외형을 <paramref name="skin"/>의 것으로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 이미 그 외형이면 아무것도 하지 않고 false 입니다 — 거울과 스킨 패드가 같은 씬에
    /// 있어 같은 변경을 두 번 볼 수 있습니다(<see cref="AppliedCharacterSkin"/>).
    /// </remarks>
    /// <param name="animationConfig">없으면 외형만 바뀌고 애니메이터 재연결을 건너뜁니다.</param>
    /// <param name="movementConfig">없으면 외형만 바뀌고 회전 기준 재연결을 건너뜁니다.</param>
    /// <param name="context">경고 로그를 눌렀을 때 선택될 오브젝트입니다.</param>
    /// <returns>바꿨으면 true입니다. 실패하면 캐릭터를 건드리지 않고 false입니다.</returns>
    public static bool TrySwapVisual(
        GameObject player,
        ePrefabId skin,
        PrefabFactory prefabs,
        PlayerAnimationConfig animationConfig,
        PlayerMovementConfig movementConfig,
        Object context = null)
    {
        if (player == null || skin == ePrefabId.NONE) return false;
        if (AppliedSkin(player) == skin) return false;

        if (prefabs == null)
        {
            LogPrinter.LogWarning("[SkinSwap] PrefabFactory 가 없어 외형을 바꿀 수 없습니다.", context);
            return false;
        }

        CharacterRig rig = player.GetComponent<CharacterRig>();
        if (rig == null)
        {
            LogPrinter.LogWarning("[SkinSwap] 로컬 플레이어에 CharacterRig 가 없습니다.", player);
            return false;
        }

        GameObject source = prefabs.Create(skin);
        if (source == null)
        {
            LogPrinter.LogWarning($"[SkinSwap] {skin} 프리팹을 만들지 못했습니다.", context);
            return false;
        }

        // 원본에서 "무엇이 외형이고, 애니메이터는 어느 것이고, 머리·손은 어디인지"를
        // 읽습니다. 계층 이름을 문자열로 뒤지지 않는 이유는 캐릭터마다 이름이 다르기
        // 때문입니다 (UnityChanVisual / CatVisual / DogVisual ...).
        //
        // 필요한 것이 다 있는지 <b>건드리기 전에</b> 확인합니다. 옮기기 시작한 뒤에 알면
        // 되돌릴 수가 없습니다 — 옛 외형을 이미 지운 상태에서 rig.Rebind 가 예외를
        // 던지면 외형도 애니메이터도 없는 캐릭터가 남습니다.
        CharacterRig sourceRig = source.GetComponent<CharacterRig>();
        CharacterController sourceController = source.GetComponent<CharacterController>();
        CharacterController playerController = player.GetComponent<CharacterController>();
        if (sourceRig == null || sourceRig.VisualRoot == null || sourceRig.Animator == null ||
            sourceController == null || playerController == null)
        {
            LogPrinter.LogWarning(
                $"[SkinSwap] {skin} 의 CharacterRig 또는 CharacterController 참조가 모자라 교체할 수 없습니다.",
                context);
            Object.Destroy(source);
            return false;
        }

        Transform newVisual = sourceRig.VisualRoot;
        Animator newAnimator = sourceRig.Animator;
        Transform newHead = sourceRig.Head;
        Transform newLeftHand = sourceRig.LeftHand;
        Transform newRightHand = sourceRig.RightHand;

        Transform oldVisual = rig.VisualRoot;
        Transform oldNameplateAnchor = player.transform.Find(PlayerNameplate.AnchorName);
        Transform newNameplateAnchor = source.transform.Find(PlayerNameplate.AnchorName);
        Vector3 localPosition = oldVisual != null ? oldVisual.localPosition : Vector3.zero;
        Quaternion localRotation = oldVisual != null ? oldVisual.localRotation : Quaternion.identity;
        Vector3 localScale = oldVisual != null ? oldVisual.localScale : Vector3.one;

        // 새 외형을 먼저 옮겨 붙이고 나서 옛 외형을 버립니다. 순서를 바꾸면 한 프레임
        // 동안 외형이 없는 캐릭터가 보입니다.
        newVisual.SetParent(player.transform, false);
        newVisual.localPosition = localPosition;
        newVisual.localRotation = localRotation;
        newVisual.localScale = localScale;

        // 이름표 마커는 프리팹 루트의 자식입니다. 새 프리팹을 파괴하기 전에 함께 옮겨
        // 스킨마다 저작한 위치를 유지합니다.
        if (newNameplateAnchor != null)
            newNameplateAnchor.SetParent(player.transform, false);

        if (oldVisual != null) Object.Destroy(oldVisual.gameObject);
        if (oldNameplateAnchor != null)
        {
            // Destroy 는 프레임 끝까지 지연되므로 그 사이 Find 가 옛 마커를 잡지 않게 합니다.
            oldNameplateAnchor.name = "RetiredNicknamePlaceholder";
            Object.Destroy(oldNameplateAnchor.gameObject);
        }
        ApplyControllerSettings(playerController, sourceController);
        Object.Destroy(source);

        rig.Rebind(newVisual, newAnimator, newHead, newLeftHand, newRightHand);

        // 1인칭에서 Renderer 를 꺼도 뼈가 계속 돌도록. DevWaitingRoomStage.BuildLocalPlayer 와
        // 같은 이유입니다.
        newAnimator.applyRootMotion = false;
        newAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        RebindDependents(player, rig, animationConfig, movementConfig, newNameplateAnchor);

        // 누가 다음에 물어도 같은 답이 나오게 캐릭터에 적어 둡니다.
        MarkApplied(player, skin);
        return true;
    }

    /// <summary>기존 컴포넌트 참조를 유지하면서 새 프리팹의 충돌체 설정을 적용합니다.</summary>
    private static void ApplyControllerSettings(CharacterController target, CharacterController source)
    {
        target.sharedMaterial = source.sharedMaterial;
        target.includeLayers = source.includeLayers;
        target.excludeLayers = source.excludeLayers;
        target.layerOverridePriority = source.layerOverridePriority;
        target.providesContacts = source.providesContacts;
        target.radius = source.radius;
        target.height = source.height;
        target.center = source.center;
        target.slopeLimit = source.slopeLimit;
        target.stepOffset = source.stepOffset;
        target.skinWidth = source.skinWidth;
        target.minMoveDistance = source.minMoveDistance;
        target.detectCollisions = source.detectCollisions;
        target.enableOverlapRecovery = source.enableOverlapRecovery;
    }

    /// <summary>외형을 참조하던 부품들을 새 외형으로 다시 겁니다.</summary>
    /// <remarks>
    /// <para>
    /// 하나라도 빠지면 조용히 고장납니다 — 몸이 안 돌거나, 상체 모션만 안 나오거나,
    /// 1인칭에서 제 머리가 보입니다. 예외가 나지 않으므로 빠뜨려도 로그에 안 잡힙니다.
    /// </para>
    /// <para>
    /// 다시 걸어야 할 것이 <b>두 종류</b>입니다. 루트에 붙어 새 외형을 바라봐야 하는
    /// 부품(애니메이터 드라이버·모터·1인칭 숨김)과, <b>외형 안쪽에 붙어 있으면서 부모를
    /// 캐시해 둔</b> 부품(<see cref="LocomotionAnimatorSync"/>)입니다. 뒤쪽을 빠뜨려
    /// 걷기 배속이 0이 되고 걸음이 얼어붙은 적이 있습니다.
    /// </para>
    /// </remarks>
    private static void RebindDependents(
        GameObject player,
        CharacterRig rig,
        PlayerAnimationConfig animationConfig,
        PlayerMovementConfig movementConfig,
        Transform nameplateAnchor)
    {
        // rig 가 이미 새 외형을 물고 있으므로 Animator 도 여기서 꺼냅니다. 따로 받으면
        // 서로 다른 짝을 넘길 수 있는 자리가 생깁니다.
        Animator animator = rig.Animator;

        PlayerAnimatorDriver animatorDriver = player.GetComponent<PlayerAnimatorDriver>();
        if (animatorDriver != null && animationConfig != null)
            animatorDriver.Configure(animator, animationConfig);

        // 상체 레이어(운반·그리기·아이템)도 Animator를 따로 들고 있으므로 갈아끼웁니다.
        //
        // <b>Configure 를 부르면 안 됩니다.</b> 대기방 무대는 이 컴포넌트를 일부러 켜지
        // 않는데, Configure 는 켜는 함수입니다. 켜면 그 즉시
        // HeldItemUtility.IsEquipped 와 PlayerInteractor.IsCarryingPainting 을 읽기
        // 시작하는데, 둘 다 <b>씬을 넘어 살아남는 static</b> 입니다. 지난 인게임에서 든
        // 아이템이 남아 있으면 대기방에서 상체 레이어가 1로 올라가, 걷는 모션 위에
        // 아이템을 든 자세가 덮여 <b>굳은 것처럼</b> 보입니다.
        //
        // 무엇을 관찰할지는 이 컴포넌트를 세운 쪽이 정할 일입니다. 외형 교체가 할 일은
        // 보던 Animator 를 새 것으로 바꿔 주는 것까지입니다.
        PlayerUpperBodyAnimator upperBody = player.GetComponent<PlayerUpperBodyAnimator>();
        if (upperBody != null && upperBody.IsConfigured) upperBody.RebindAnimator(animator);

        LocalFirstPersonVisibility visibility = player.GetComponent<LocalFirstPersonVisibility>();
        if (visibility != null) visibility.Configure(rig.VisualRoot);

        PlayerNameplate nameplate = player.GetComponent<PlayerNameplate>();
        if (nameplate != null)
            nameplate.RebindAnchor(nameplateAnchor, rig.Head);

        // 외형 계층 <b>안쪽</b>에 있으면서 부모를 캐시해 둔 부품도 다시 걸어 줍니다.
        // LocomotionAnimatorSync 가 그런 경우입니다 — Awake 에서 부모의
        // CharacterController 를 잡아 두는데, 그 부모는 곧 지워지는 원본 프리팹의
        // 루트입니다. 스스로 회복하긴 하지만, 여기서 불러 주면 한 프레임도 0으로
        // 읽히지 않습니다.
        LocomotionAnimatorSync[] locomotion =
            player.GetComponentsInChildren<LocomotionAnimatorSync>(true);
        for (int i = 0; i < locomotion.Length; i++) locomotion[i].RebindOwner();

        CharacterMotor motor = player.GetComponent<CharacterMotor>();
        CharacterController controller = player.GetComponent<CharacterController>();
        Camera camera = Camera.main;
        if (motor != null && controller != null && camera != null && movementConfig != null)
            motor.Configure(controller, rig.VisualRoot, camera.transform, movementConfig);
    }
}
