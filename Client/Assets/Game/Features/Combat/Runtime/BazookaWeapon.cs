using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// RPG(4등 아이템)입니다. 로켓 발사대 오브젝트 자체를 런타임에 만들고
/// <see cref="RocketProjectile"/>을 발사합니다 (프리팹 참조 없이 절차적으로).
/// </summary>
[DisallowMultipleComponent]
public sealed class BazookaWeapon : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown, IRangedWeapon
{
    [SerializeField] private Transform _muzzle;
    [SerializeField] private float _pickupDistance = 2.2f;
    [SerializeField] private float _rocketSpeed = 22f;
    [SerializeField] private float _fireCooldown = 0.7f;

    private Transform _player;
    private bool _held;
    private float _nextFireTime;
    private PoolScope _poolScope;

    public ePrefabId ItemPrefabId => ePrefabId.PICKUP_BAZOOKA;

    public string WeaponDisplayName => "로켓런처";

    /// <summary>항상 원거리입니다 — 조준(1인칭 또는 우클릭 견착) 중에만 발사됩니다.</summary>
    public bool IsRanged => true;

    public float CooldownDuration => _fireCooldown;

    public float CooldownRemaining => Mathf.Max(0f, _nextFireTime - Time.time);

    public float InteractionRange => _pickupDistance;
    public string InteractPromptText => "E : 바주카 줍기";
    public bool HoldsInteractorInPlace => false;

    /// <summary>CombatSliceBootstrap이 InGame PoolScope를 전달합니다. Pool.md 기준
    /// "투사체"는 반복 생성/제거되는 대상이라 Rocket을 ePrefabId.ROCKET으로 풀링합니다.
    /// 설정되지 않으면(테스트 등) 절차적 생성으로 대체합니다.</summary>
    public void Configure(PoolScope poolScope)
    {
        _poolScope = poolScope;
    }

    private void Start()
    {
        GameObject playerObject = GameObject.Find("LocalPlayer_UnityChan");
        if (playerObject != null)
        {
            _player = playerObject.transform;
        }

        if (_muzzle == null)
        {
            GameObject muzzleObject = new GameObject("Muzzle");
            _muzzle = muzzleObject.transform;
            _muzzle.SetParent(transform, false);
            _muzzle.localPosition = new Vector3(0f, 0f, 0.6f);
        }
    }

    public bool CanInteract(Vector3 interactorPosition) => !_held;

    public void Interact() => PickUp();

    private void Update()
    {
        if (_player == null || !_held)
        {
            return;
        }

        HeldItemUtility.SyncWeaponSocketToCameraMode(_player, transform.parent);

        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
        {
            Drop();
            return;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            Time.time >= _nextFireTime &&
            PlayerActionGate.CanFireRangedWeapon)
        {
            Fire();
        }
    }

    private void PickUp()
    {
        Transform socket = HeldItemUtility.GetOrCreateWeaponSocket(_player);
        HeldItemUtility.SyncWeaponSocketToCameraMode(_player, socket);

        HeldItemUtility.DropCurrentlyHeld(_player);

        _held = true;
        HeldItemUtility.NotifyPickedUp(this, gameObject);

        Rigidbody pickupBody = GetComponent<Rigidbody>();
        if (pickupBody != null)
        {
            if (!pickupBody.isKinematic)
            {
                pickupBody.linearVelocity = Vector3.zero;
                pickupBody.angularVelocity = Vector3.zero;
            }

            pickupBody.isKinematic = true;
            pickupBody.detectCollisions = false;
        }

        Collider pickupCollider = GetComponent<Collider>();
        if (pickupCollider != null)
        {
            pickupCollider.enabled = false;
        }

        transform.SetParent(socket, false);
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        transform.localScale = Vector3.one;
    }

    public void Drop()
    {
        _held = false;
        HeldItemUtility.NotifyDropped(this);
        transform.SetParent(null, true);
        transform.position = _player.position + _player.forward * 1.2f + Vector3.up * 0.4f;

        Collider pickupCollider = GetComponent<Collider>();
        if (pickupCollider != null)
        {
            pickupCollider.enabled = true;
        }

        Rigidbody pickupBody = GetComponent<Rigidbody>();
        if (pickupBody != null)
        {
            pickupBody.isKinematic = false;
            pickupBody.detectCollisions = true;
            Rigidbody playerBody = _player.GetComponent<Rigidbody>();
            pickupBody.linearVelocity = playerBody != null ? playerBody.linearVelocity : Vector3.zero;
        }
    }

    private void Fire()
    {
        _nextFireTime = Time.time + _fireCooldown;

        Vector3 launchDirection = _muzzle.forward;
        Camera activeCamera = Camera.main;

        if (activeCamera != null &&
            WeaponAiming.TryResolveAimPoint(
                activeCamera, _player.gameObject, out Vector3 aimPoint, out Vector3 rayDirection))
        {
            launchDirection = WeaponAiming.ResolveLaunchDirection(_muzzle.position, aimPoint, rayDirection);
        }

        Transform rocketTransform;
        RocketProjectile projectile;

        if (_poolScope != null)
        {
            PoolableObject pooled = _poolScope.Rent(ePrefabId.ROCKET);
            rocketTransform = pooled.transform;
            projectile = pooled.GetComponent<RocketProjectile>();
        }
        else
        {
            GameObject rocket = BuildRocket();
            rocketTransform = rocket.transform;
            projectile = rocket.GetComponent<RocketProjectile>();
        }

        rocketTransform.SetPositionAndRotation(
            _muzzle.position, Quaternion.LookRotation(launchDirection, Vector3.up));
        projectile.Launch(launchDirection, _rocketSpeed, _player.gameObject, _poolScope);

        Rigidbody playerBody = _player.GetComponent<Rigidbody>();
        if (playerBody != null)
        {
            playerBody.AddForce(-launchDirection * 0.8f, ForceMode.VelocityChange);
        }
    }

    /// <summary>
    /// 루트는 물리/발사 방향만 담당하는 빈 오브젝트입니다(RocketProjectile이
    /// transform.forward/MoveRotation으로 루트를 직접 돌림). 실제 캡슐 메쉬는 자식
    /// "Visual"로 분리하고 (90,0,0)으로 돌려서, 캡슐 기본 축(로컬 Y, 세로)이 루트의
    /// 진행 방향(로컬 Z)에 오도록 맞춥니다 — 안 그러면 로켓이 옆으로 누운 채 날아간다.
    /// 노즈콘을 앞쪽 끝에 붙여 방향이 눈에 보이게 합니다.
    /// </summary>
    private GameObject BuildRocket()
    {
        GameObject rocket = new GameObject("Rocket");

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material bodyMaterial = new Material(shader);
        bodyMaterial.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.26f));
        Material noseMaterial = new Material(shader);
        noseMaterial.SetColor("_BaseColor", new Color(0.75f, 0.16f, 0.12f));

        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Visual";
        Object.Destroy(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = bodyMaterial;
        body.transform.SetParent(rocket.transform, false);
        body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        body.transform.localScale = new Vector3(0.16f, 0.32f, 0.16f);

        GameObject nose = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        nose.name = "NoseCone";
        Object.Destroy(nose.GetComponent<Collider>());
        nose.GetComponent<Renderer>().sharedMaterial = noseMaterial;
        nose.transform.SetParent(rocket.transform, false);
        nose.transform.localPosition = new Vector3(0f, 0f, 0.34f);
        nose.transform.localScale = new Vector3(0.17f, 0.17f, 0.22f);

        SphereCollider trigger = rocket.AddComponent<SphereCollider>();
        trigger.radius = 0.2f;

        Rigidbody rb = rocket.AddComponent<Rigidbody>();
        rb.mass = 1f;

        rocket.AddComponent<RocketProjectile>();
        return rocket;
    }
}
