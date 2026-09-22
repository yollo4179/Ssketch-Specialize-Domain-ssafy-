using System;
using UnityEngine;

/// <summary>
/// 새 무기를 주울 때 이미 들고 있던 걸 자동으로 교체(드롭)합니다. 소켓 이름으로 하위
/// 트랜스폼을 탐색하므로(경로 하드코딩 없음), 어떤 캐릭터 리그를 쓰든 동작합니다.
/// </summary>
public static class HeldItemUtility
{
    public const string WeaponSocketName = "WeaponSocket";
    public const string MeleeWeaponSocketName = "MeleeWeaponSocket";
    public const string GunPointName = "GunPoint";

    // ---- 현재 들고 있는 아이템 레지스트리 ----
    //
    // 계층 탐색(FindByName)만으로 "지금 뭘 들고 있는지"를 알아내면 1인칭에서 실패합니다 —
    // 1인칭 소켓은 Camera.main 아래에 붙어서 플레이어 자식 탐색에 걸리지 않기 때문입니다.
    // 그래서 획득/해제 시점에 아이템이 스스로 등록하는 방식으로 바꿉니다.
    //
    // 싱글 프로토타입이라 static입니다. 멀티플레이가 붙으면 플레이어별 인스턴스로
    // 바꿔야 합니다. 맨손 공격 차단은 PlayerActionGate가 IsEquipped를 직접 보고
    // 판단하므로, 여기서 별도 bool을 켜고 끄지 않습니다.
    private static IHeldItem _currentItem;
    private static GameObject _currentObject;
    private static bool _isHolstered;

    /// <summary>실제 장착 아이템 번호가 바뀔 때 발생합니다. 맨손/홀스터 상태는 NONE입니다.</summary>
    public static event Action<ePrefabId> ActiveItemChanged;

    /// <summary>지금 획득해 둔 아이템이 있으면 true입니다(맨손으로 넣어둔 상태 포함).</summary>
    public static bool HasItem => _currentItem != null && _currentObject != null;

    /// <summary>아이템을 갖고는 있지만 맨손 상태로 넣어 두었으면 true입니다.</summary>
    public static bool IsHolstered => _isHolstered;

    /// <summary>실제로 손에 들려 있으면 true입니다.</summary>
    public static bool IsEquipped => HasItem && !_isHolstered;

    public static ePrefabId ActiveItemPrefabId =>
        IsEquipped ? _currentItem.ItemPrefabId : ePrefabId.NONE;

    /// <summary>
    /// 지금 손에 들려 있는 무기의 쿨타임 정보입니다. 없거나(맨손) 넣어 둔 상태면 null입니다.
    ///
    /// HUD가 계층을 뒤지지 않고 여기서 바로 가져가라고 둡니다 — 소켓은 시점에 따라
    /// 플레이어 아래에 있기도 하고 카메라 아래에 있기도 해서, 계층 탐색으로는 1인칭에서
    /// 놓칩니다(이 클래스가 레지스트리를 두게 된 것과 같은 이유).
    /// </summary>
    public static IWeaponCooldown EquippedCooldown =>
        IsEquipped ? _currentItem as IWeaponCooldown : null;

    /// <summary>손에 든 무기의 탄창 정보입니다. 탄창이 없는 무기면 null이고,
    /// 그 경우 HUD는 기존 쿨타임 표시를 그대로 씁니다.</summary>
    public static IWeaponAmmo EquippedAmmo =>
        IsEquipped ? _currentItem as IWeaponAmmo : null;

    /// <summary>현재 장착 확정된 네트워크 Object입니다. 로컬 전용 레지스트리이므로
    /// 입력 생성 시점의 장비 fence를 만드는 데만 사용합니다.</summary>
    public static HostAuthorityObjectReplica EquippedNetworkReplica =>
        IsEquipped && _currentObject != null
            ? _currentObject.GetComponent<HostAuthorityObjectReplica>()
            : null;

    /// <summary>
    /// 지금 손에 든 것이 조준해서 쏘는 무기면 true입니다(권총·바주카·비근접 카탈로그 무기).
    ///
    /// 카메라가 우클릭 견착에 들어갈지 판단하는 조건입니다. 근접무기와 맨손은 조준하지
    /// 않으므로 false이고, 그때 우클릭은 아무 일도 하지 않습니다.
    ///
    /// 무기 목록을 여기 나열하지 않는 이유는 <see cref="EquippedCooldown"/>과 같습니다 —
    /// 새 원거리 무기는 <see cref="IRangedWeapon"/>만 구현하면 별도 등록 없이 조준됩니다.
    /// </summary>
    public static bool IsRangedEquipped =>
        IsEquipped && _currentItem is IRangedWeapon ranged && ranged.IsRanged;

    /// <summary>아이템이 PickUp을 끝낸 직후 스스로 등록합니다.</summary>
    public static void NotifyPickedUp(IHeldItem item, GameObject itemObject)
    {
        _currentItem = item;
        _currentObject = itemObject;
        _isHolstered = false;
        PublishActiveItemChanged();
    }

    /// <summary>아이템이 Drop을 끝낸 직후 스스로 등록을 해제합니다.</summary>
    public static void NotifyDropped(IHeldItem item)
    {
        if (!ReferenceEquals(_currentItem, item))
        {
            return;
        }

        _currentItem = null;
        _currentObject = null;
        _isHolstered = false;
        PublishActiveItemChanged();
    }

    /// <summary>들고 있는 아이템을 그 자리에 내려놓습니다. 맨손으로 넣어 둔 상태였다면
    /// 먼저 다시 꺼낸 뒤 내려놓습니다.</summary>
    public static bool DropCurrent()
    {
        // HasItem 을 봅니다. _currentItem 은 인터페이스라 파괴된 MonoBehaviour 도
        // != null 이 참입니다(Unity 의 == 오버로드는 인터페이스에 적용되지 않습니다).
        // 그대로 Drop() 을 부르면 MissingReferenceException 이 나고, 줍는 도중에 터지면
        // 기존 아이템이 소켓에 남은 채 새 아이템이 붙어 두 개가 겹쳐 보입니다.
        if (!HasItem)
        {
            return false;
        }

        if (_currentObject != null && !_currentObject.activeSelf)
        {
            _currentObject.SetActive(true);
        }

        // Drop() 내부에서 NotifyDropped가 호출되어 레지스트리가 비워집니다.
        _currentItem.Drop();
        return true;
    }

    /// <summary>아이템을 버리지 않고 맨손 상태로 전환합니다(1번 키).</summary>
    public static bool Holster()
    {
        if (!HasItem || _isHolstered)
        {
            return false;
        }

        _currentObject.SetActive(false);
        _isHolstered = true;
        PublishActiveItemChanged();
        return true;
    }

    /// <summary>넣어 둔 아이템을 다시 손에 듭니다(2번 키).</summary>
    public static bool Unholster()
    {
        if (!HasItem || !_isHolstered)
        {
            return false;
        }

        _currentObject.SetActive(true);
        _isHolstered = false;
        PublishActiveItemChanged();
        return true;
    }

    /// <summary>
    /// 판이 끝나거나 시작할 때 레지스트리를 비웁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 이 레지스트리는 <b>static 이라 씬보다 오래 삽니다</b>. 비우지 않으면 다음 판이
    /// 지난 판의 아이템을 들고 있는 것으로 시작합니다. 그러면 <c>IsEquipped</c> 가 참이라
    /// 맨손 공격이 막히고, <c>IsRangedEquipped</c> 가 엉뚱한 무기를 가리켜 조준이 되지
    /// 않으며, <c>EquippedNetworkReplica</c> 가 지난 판의 Object 를 돌려주어 입력에 실리는
    /// 장비 fence 가 어긋나 호스트가 발사를 거부합니다.
    /// </para>
    /// <para>
    /// <see cref="DropCurrent"/> 와 달리 <b>버리지 않고 잊습니다</b>. 씬이 내려가는
    /// 중이라 아이템을 월드에 떨어뜨리는 것이 의미가 없고, 대상이 이미 파괴됐을 수도
    /// 있기 때문입니다.
    /// </para>
    /// </remarks>
    public static void Reset()
    {
        _currentItem = null;
        _currentObject = null;
        _isHolstered = false;
        PublishActiveItemChanged();
    }

    public static void DropCurrentlyHeld(Transform player)
    {
        // 레지스트리 우선 — 1인칭에서도 확실히 동작합니다.
        DropCurrent();

        if (player == null)
        {
            return;
        }

        // 레지스트리에 등록되지 않은 채 소켓에 남아 있는 것이 있으면 함께 정리합니다.
        DropFromSocket(FindByName(player, WeaponSocketName));
        DropFromSocket(FindByName(player, MeleeWeaponSocketName));
    }

    public static Transform FindByName(Transform root, string name)
    {
        foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
        {
            if (candidate.name == name)
            {
                return candidate;
            }
        }

        return null;
    }

    // VisualRoot 기준 실측치(Chest local pos ≈ (0, 0.95, 0.04), RightShoulder ≈ (0, 1.08, 0.04),
    // Hips ≈ (0, 0.78, -0.06))로 검증해서 잡음 — 원래 값(양손무기 y=0.42, 근접무기는
    // RightShoulder 본 로컬축 기준 (0,-0.66,0.05))은 specialized_project 원본을 그대로
    // 가져와 검증 없이 썼다가 무릎 높이/어깨 뒤쪽에 붙는 버그가 났다. 본은 로컬 축이
    // 애니메이션 리그마다 달라 예측 불가능하므로, 본이 아니라 VisualRoot(캐릭터 루트,
    // 이동 방향으로만 회전하고 애니메이션엔 안 흔들림) 기준으로 통일한다.
    private static readonly Vector3 WeaponThirdPersonOffset = new Vector3(0.25f, 1.0f, 0.25f);
    private static readonly Vector3 MeleeThirdPersonOffset = new Vector3(0.22f, 0.95f, 0.22f);
    private static readonly Vector3 FirstPersonSocketOffset = new Vector3(0.28f, -0.22f, 0.55f);
    private static readonly Vector3 GunPointLocalPosition = Vector3.zero;
    // TEMP Sci-Fi 총의 축 보정은 모델 자식 대신 hand_R 아래 GunPoint에서만 관리한다.
    private static readonly Quaternion GunPointLocalRotation = Quaternion.Euler(-90f, -30f, 0f);
    private static readonly Vector3 NetworkMeleeLocalPosition = new Vector3(0f, 0f, -0.04f);
    private static readonly Quaternion NetworkMeleeLocalRotation = Quaternion.Euler(-112f, -30f, 0f);

    /// <summary>두 손으로 드는 것(그림·고양이·고래)의 자리입니다. 무기와 달리 한쪽 손이
    /// 아니라 몸 정중앙 가슴 높이에 옵니다. 예전에는 가슴에서 1.35m 앞에 떠 있어서
    /// "손 위에 없다"로 나타났습니다.</summary>
    private static readonly Vector3 CarryThirdPersonOffset = new Vector3(0f, 0.95f, 0.45f);

    /// <summary>1인칭에서는 카메라에 매달리므로 화면을 가리지 않을 만큼만 앞에 둡니다.</summary>
    private static readonly Vector3 CarryFirstPersonOffset = new Vector3(0f, -0.25f, 0.75f);

    /// <summary>
    /// 남의 캐릭터가 든 물건을 붙일 위치입니다.
    ///
    /// 1인칭/3인칭은 <b>내 카메라</b>의 상태라 남의 캐릭터에는 의미가 없습니다.
    /// 남은 언제나 밖에서 보이므로 3인칭 위치를 씁니다.
    /// </summary>
    public static Vector3 RemoteCarryOffset => CarryThirdPersonOffset;

    /// <summary>양손 무기(권총/바주카)용 소켓을 찾거나 만듭니다. 처음 만들 때는 부모를
    /// 정하지 않고, 매 프레임 <see cref="SyncWeaponSocketToCameraMode"/>가 현재 시점에 맞는
    /// 부모로 옮깁니다.</summary>
    public static Transform GetOrCreateWeaponSocket(Transform player)
    {
        Transform existing = FindSocket(player, WeaponSocketName);
        if (existing != null)
        {
            return existing;
        }

        GameObject socketObject = new GameObject(WeaponSocketName);
        return socketObject.transform;
    }

    /// <summary>근접무기(테이저/클럽)용 소켓을 찾거나 만듭니다.</summary>
    public static Transform GetOrCreateMeleeSocket(Transform player)
    {
        Transform existing = FindSocket(player, MeleeWeaponSocketName);
        if (existing != null)
        {
            return existing;
        }

        GameObject socketObject = new GameObject(MeleeWeaponSocketName);
        return socketObject.transform;
    }

    /// <summary>
    /// 네트워크로 복제된 권총을 캐릭터의 오른손 GunPoint에 붙입니다.
    /// 로컬 카메라 모드에는 의존하지 않으므로 원격 캐릭터에도 그대로 사용할 수 있습니다.
    /// </summary>
    public static Transform GetOrCreateNetworkGunPoint(Transform character)
    {
        CharacterRig rig = character != null ? character.GetComponent<CharacterRig>() : null;
        return rig != null && rig.RightHand != null ? GetOrCreateGunPoint(rig) : null;
    }

    /// <summary>
    /// 네트워크로 복제된 근접무기를 원격 캐릭터의 오른손 본에 붙입니다.
    /// 원격 캐릭터를 로컬 1인칭 카메라에 붙이지 않도록 카메라 모드 동기화는 하지 않습니다.
    /// </summary>
    public static Transform GetOrCreateNetworkMeleeSocket(Transform character)
    {
        if (character == null) return null;

        Transform socket = GetOrCreateMeleeSocket(character);
        CharacterRig rig = character.GetComponent<CharacterRig>();
        Transform parent = rig != null && rig.RightHand != null ? rig.RightHand : character;
        if (socket.parent != parent) socket.SetParent(parent, false);
        socket.localPosition = NetworkMeleeLocalPosition;
        socket.localRotation = NetworkMeleeLocalRotation *
            (rig != null ? rig.ItemGripCorrection : Quaternion.identity);
        return socket;
    }

    public static void SyncWeaponSocketToCameraMode(
        Transform player,
        Transform socket,
        bool useHandGunPoint = false)
    {
        SyncSocketToCameraMode(
            player,
            socket,
            WeaponThirdPersonOffset,
            useHandGunPoint: useHandGunPoint);
    }

    public static void SyncMeleeSocketToCameraMode(Transform player, Transform socket)
    {
        SyncSocketToCameraMode(player, socket, MeleeThirdPersonOffset, useCharacterModePose: true);
    }

    /// <summary>모드가 바뀐 즉시 이미 존재하는 근접무기 소켓의 부모/포즈를 다시 적용합니다.</summary>
    public static void RefreshMeleeSocket(Transform player)
    {
        Transform socket = FindSocket(player, MeleeWeaponSocketName);
        if (socket != null)
        {
            SyncMeleeSocketToCameraMode(player, socket);
        }
    }

    /// <summary>두 손으로 드는 것(그림·동물)의 소켓을 현재 시점에 맞춥니다. 무기와 같은
    /// 경로를 쓰는 이유: 시점이 바뀔 때 부모를 갈아 끼우는 처리는 이미 여기서 검증됐고,
    /// 캐리 쪽에 따로 만들면 1인칭에서 화면 뒤로 사라지는 같은 버그를 다시 만듭니다.</summary>
    public static void SyncCarrySocketToCameraMode(Transform player, Transform socket)
    {
        SyncSocketToCameraMode(player, socket, CarryThirdPersonOffset, CarryFirstPersonOffset);
    }

    /// <summary>
    /// 카메라 회전은 캐릭터 본 회전과 무관하게 마우스 룩으로 독립 계산됩니다
    /// (PlayerCameraController). 그래서 무기 소켓을 어떤 본에 매달아도 카메라가 도는
    /// 순간 화면 밖으로 벗어납니다 — 실제로 1인칭에서 무기가 카메라 뒤쪽에 위치해
    /// 안 보이는 버그로 나타났습니다. 1인칭에서는 카메라 자체에 매달고(화면에 항상 고정
    /// 표시되는 FPS 뷰모델 방식), 3인칭에서는 캐릭터 VisualRoot에 매달아 몸에 붙어
    /// 보이게 시점이 바뀔 때마다 부모를 전환합니다.
    /// </summary>
    private static void SyncSocketToCameraMode(Transform player, Transform socket,
        Vector3 thirdPersonOffset, Vector3? firstPersonOffsetOverride = null,
        bool useCharacterModePose = false,
        bool useHandGunPoint = false)
    {
        if (socket == null)
        {
            return;
        }

        Camera camera = Camera.main;
        PlayerCameraController cameraController =
            camera != null ? camera.GetComponent<PlayerCameraController>() : null;
        bool isFirstPerson = cameraController != null
            && cameraController.CurrentMode == eCameraViewMode.FirstPerson;

        Transform desiredParent;
        Vector3 desiredOffset;
        Quaternion desiredRotation = Quaternion.identity;

        if (isFirstPerson && camera != null)
        {
            desiredParent = camera.transform;
            desiredOffset = firstPersonOffsetOverride ?? FirstPersonSocketOffset;

            // 회전은 <b>보정하지 않습니다.</b> 소켓 정면 = 카메라 정면이고, 무기의 축
            // 보정은 정의의 ModelLocalEuler 가 맡습니다.
            //
            // 예전에는 여기에 GunPointLocalRotation 을 넣었습니다. 그 값은 <b>손 뼈</b>의
            // 방향을 바로잡는 보정인데, 1인칭 소켓의 부모는 손 뼈가 아니라 카메라입니다.
            // 손 뼈가 없는 자리에 손 뼈 보정을 적용한 셈이라, 총이 시선과 어긋난 각도로
            // 들려 3인칭과 다르게 보였습니다.
        }
        else
        {
            CharacterModeSelector modeSelector =
                useCharacterModePose && player != null
                    ? player.GetComponent<CharacterModeSelector>()
                    : null;
            if (modeSelector != null && modeSelector.TryGetMeleeSocketPose(
                    out Transform modeParent,
                    out Vector3 modePosition,
                    out Quaternion modeRotation))
            {
                desiredParent = modeParent;
                desiredOffset = modePosition;
                desiredRotation = modeRotation;
            }
            else
            {
                CharacterRig rig = player != null ? player.GetComponent<CharacterRig>() : null;
                if (useHandGunPoint && rig != null && rig.RightHand != null)
                {
                    desiredParent = GetOrCreateGunPoint(rig);
                    desiredOffset = Vector3.zero;

                    // GunPoint의 손 뼈 방향을 그대로 사용한다. 모델 축 보정은 런타임
                    // 소켓이 아니라 프리팹 Visual의 로컬 Transform에서 처리한다.
                    desiredRotation = Quaternion.identity;
                }
                else if (useCharacterModePose && rig != null && rig.RightHand != null)
                {
                    // 전용 모드가 없는 근접 아이템(전기 충격기·섬광탄·연막탄 등)도 손에
                    // 붙입니다.
                    //
                    // 예전에는 VisualRoot 기준 고정 좌표(MeleeThirdPersonOffset)에
                    // 매달았습니다. 그러면 팔이 움직여도 물건은 몸 옆 허공에 그대로
                    // 머물러, 들고 있는 것이 아니라 <b>옆에 떠 있는 것</b>으로 보입니다.
                    //
                    // 자리와 각도는 <b>남의 화면에서 쓰는 값과 같습니다</b>
                    // (GetOrCreateNetworkMeleeSocket). 같은 물건이 내 화면과 남의 화면에서
                    // 다르게 들려 있을 이유가 없고, 저쪽 값은 이미 눈으로 맞춰 둔 것입니다.
                    desiredParent = rig.RightHand;
                    desiredOffset = NetworkMeleeLocalPosition;
                    desiredRotation = NetworkMeleeLocalRotation;
                }
                else
                {
                    desiredParent = rig != null && rig.VisualRoot != null ? rig.VisualRoot : player;
                    desiredOffset = thirdPersonOffset;
                }
            }
        }

        if (desiredParent == null)
        {
            return;
        }

        if (socket.parent != desiredParent)
        {
            socket.SetParent(desiredParent, false);
        }

        socket.localPosition = desiredOffset;
        if (!isFirstPerson && useCharacterModePose &&
            desiredParent != null && player != null)
        {
            CharacterRig gripRig = player.GetComponent<CharacterRig>();
            if (gripRig != null && desiredParent == gripRig.RightHand)
                desiredRotation *= gripRig.ItemGripCorrection;
        }
        socket.localRotation = desiredRotation;
    }

    private static Transform GetOrCreateGunPoint(CharacterRig rig)
    {
        Transform existing = FindByName(rig.RightHand, GunPointName);
        if (existing != null)
        {
            // 풀 재사용 또는 과거 코드가 남긴 pose를 그대로 믿지 않습니다. Replica와 무기
            // Update 순서가 달라도 GunPoint의 본 기준 행렬은 항상 동일해야 합니다.
            if (existing.parent != rig.RightHand)
                existing.SetParent(rig.RightHand, false);
            existing.localPosition = GunPointLocalPosition;
            existing.localRotation = GunPointLocalRotation * rig.ItemGripCorrection;
            return existing;
        }

        GameObject point = new GameObject(GunPointName);
        Transform pointTransform = point.transform;
        pointTransform.SetParent(rig.RightHand, false);
        pointTransform.localPosition = GunPointLocalPosition;
        pointTransform.localRotation = GunPointLocalRotation * rig.ItemGripCorrection;
        return pointTransform;
    }

    private static void PublishActiveItemChanged()
    {
        Action<ePrefabId> handlers = ActiveItemChanged;
        if (handlers == null) return;

        // 씬이 내려가는 중에는 구독자가 이미 파괴돼 있을 수 있습니다. 하나가 터져도
        // 나머지는 받아야 하므로 개별로 부릅니다.
        ePrefabId active = ActiveItemPrefabId;
        foreach (Action<ePrefabId> handler in handlers.GetInvocationList())
        {
            try { handler(active); }
            catch (Exception exception) { LogPrinter.LogException(exception); }
        }
    }

    /// <summary>소켓은 시점에 따라 부모가 바뀝니다 — 3인칭에서는 플레이어(VisualRoot) 아래,
    /// 1인칭에서는 Camera.main 아래입니다. 플레이어 자식만 뒤지면 1인칭에서 기존 소켓을
    /// 못 찾아 매번 새 소켓이 만들어지므로 카메라 쪽도 함께 확인합니다.</summary>
    private static Transform FindSocket(Transform player, string name)
    {
        Transform found = player != null ? FindByName(player, name) : null;
        if (found != null)
        {
            return found;
        }

        Camera camera = Camera.main;
        return camera != null ? FindByName(camera.transform, name) : null;
    }

    private static void DropFromSocket(Transform socket)
    {
        if (socket == null || socket.childCount == 0)
        {
            return;
        }

        IHeldItem held = socket.GetComponentInChildren<IHeldItem>();
        if (held != null)
        {
            held.Drop();
        }
    }
}
