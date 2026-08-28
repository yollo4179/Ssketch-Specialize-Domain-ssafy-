using UnityEngine;

/// <summary>
/// 새 무기를 주울 때 이미 들고 있던 걸 자동으로 교체(드롭)합니다. 소켓 이름으로 하위
/// 트랜스폼을 탐색하므로(경로 하드코딩 없음), 어떤 캐릭터 리그를 쓰든 동작합니다.
/// </summary>
public static class HeldItemUtility
{
    public const string WeaponSocketName = "WeaponSocket";
    public const string MeleeWeaponSocketName = "MeleeWeaponSocket";

    // ---- 현재 들고 있는 아이템 레지스트리 ----
    //
    // 계층 탐색(FindByName)만으로 "지금 뭘 들고 있는지"를 알아내면 1인칭에서 실패합니다 —
    // 1인칭 소켓은 Camera.main 아래에 붙어서 플레이어 자식 탐색에 걸리지 않기 때문입니다.
    // 그래서 획득/해제 시점에 아이템이 스스로 등록하는 방식으로 바꿉니다.
    //
    // 싱글 프로토타입이라 static입니다. 멀티플레이가 붙으면 플레이어별 인스턴스로
    // 바꿔야 합니다(OfflinePlayerController.SuppressBasicAttack과 같은 성격).
    private static IHeldItem _currentItem;
    private static GameObject _currentObject;
    private static bool _isHolstered;

    /// <summary>지금 획득해 둔 아이템이 있으면 true입니다(맨손으로 넣어둔 상태 포함).</summary>
    public static bool HasItem => _currentItem != null && _currentObject != null;

    /// <summary>아이템을 갖고는 있지만 맨손 상태로 넣어 두었으면 true입니다.</summary>
    public static bool IsHolstered => _isHolstered;

    /// <summary>실제로 손에 들려 있으면 true입니다.</summary>
    public static bool IsEquipped => HasItem && !_isHolstered;

    /// <summary>아이템이 PickUp을 끝낸 직후 스스로 등록합니다.</summary>
    public static void NotifyPickedUp(IHeldItem item, GameObject itemObject)
    {
        _currentItem = item;
        _currentObject = itemObject;
        _isHolstered = false;
        OfflinePlayerController.SuppressBasicAttack = true;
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
        OfflinePlayerController.SuppressBasicAttack = false;
    }

    /// <summary>들고 있는 아이템을 그 자리에 내려놓습니다. 맨손으로 넣어 둔 상태였다면
    /// 먼저 다시 꺼낸 뒤 내려놓습니다.</summary>
    public static bool DropCurrent()
    {
        if (_currentItem == null)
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
        OfflinePlayerController.SuppressBasicAttack = false;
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
        OfflinePlayerController.SuppressBasicAttack = true;
        return true;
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

    public static void SyncWeaponSocketToCameraMode(Transform player, Transform socket)
    {
        SyncSocketToCameraMode(player, socket, WeaponThirdPersonOffset);
    }

    public static void SyncMeleeSocketToCameraMode(Transform player, Transform socket)
    {
        SyncSocketToCameraMode(player, socket, MeleeThirdPersonOffset);
    }

    /// <summary>
    /// 카메라 회전은 캐릭터 본 회전과 무관하게 마우스 룩으로 독립 계산됩니다
    /// (PlayerCameraController). 그래서 무기 소켓을 어떤 본에 매달아도 카메라가 도는
    /// 순간 화면 밖으로 벗어납니다 — 실제로 1인칭에서 무기가 카메라 뒤쪽에 위치해
    /// 안 보이는 버그로 나타났습니다. 1인칭에서는 카메라 자체에 매달고(화면에 항상 고정
    /// 표시되는 FPS 뷰모델 방식), 3인칭에서는 캐릭터 VisualRoot에 매달아 몸에 붙어
    /// 보이게 시점이 바뀔 때마다 부모를 전환합니다.
    /// </summary>
    private static void SyncSocketToCameraMode(Transform player, Transform socket, Vector3 thirdPersonOffset)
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

        if (isFirstPerson && camera != null)
        {
            desiredParent = camera.transform;
            desiredOffset = FirstPersonSocketOffset;
        }
        else
        {
            CharacterRig rig = player != null ? player.GetComponent<CharacterRig>() : null;
            desiredParent = rig != null && rig.VisualRoot != null ? rig.VisualRoot : player;
            desiredOffset = thirdPersonOffset;
        }

        if (desiredParent == null || socket.parent == desiredParent)
        {
            return;
        }

        socket.SetParent(desiredParent, false);
        socket.localPosition = desiredOffset;
        socket.localRotation = Quaternion.identity;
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
