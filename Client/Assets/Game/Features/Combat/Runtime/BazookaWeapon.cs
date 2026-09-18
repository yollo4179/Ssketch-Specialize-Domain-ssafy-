using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// RPG(4등 아이템)입니다. 로켓 발사대 오브젝트 자체를 런타임에 만들고
/// <see cref="RocketProjectile"/>을 발사합니다 (프리팹 참조 없이 절차적으로).
/// </summary>
[DisallowMultipleComponent]
public sealed class BazookaWeapon : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown,
    IRangedWeapon, IHostAttackWeapon, ICatalogTunedWeapon
{
    [SerializeField] private Transform _muzzle;
    [SerializeField] private float _pickupDistance = 2.2f;
    [SerializeField] private float _rocketSpeed = 22f;
    [SerializeField] private float _fireCooldown = 0.7f;

    [Header("호스트 권위 판정")]
    [Tooltip("호스트가 명중을 판정하는 사거리(m)입니다. WeaponCatalog 의 로켓런처와 "
        + "같은 값을 기본으로 둡니다.")]
    [SerializeField, Min(0f)] private float _hostAttackRange = 80f;

    [Tooltip("맞은 대상이 기절하는 시간(초)입니다.")]
    [SerializeField, Range(0f, 3f)] private float _hostStunDuration = 1.5f;

    [Tooltip("한 방에 더해지는 기절 게이지 누적량입니다(가득 = 100).")]
    [SerializeField, Min(0f)] private float _hostStunImpact = 100f;

    [Tooltip("맞은 대상을 밀어내는 세기입니다.")]
    [SerializeField, Min(0f)] private float _hostKnockbackSpeed = 4f;

    [Tooltip("착탄 지점 주변으로 함께 피해를 주는 반경(m)입니다. PF_Rocket 의 "
        + "_explosionRadius 와 같아야 쏜 본인의 로컬 폭발과 남에게 적용되는 판정이 "
        + "같은 범위·같은 세기가 됩니다.")]
    [SerializeField, Min(0f)] private float _hostBlastRadius = 4.5f;

    private Transform _player;
    private bool _held;
    private float _nextFireTime;
    private PoolScope _poolScope;

    /// <summary>네트워크에 올라간 이 무기의 Object 입니다. 없으면 로컬 전용입니다.</summary>
    private HostAuthorityObjectReplica _networkReplica;

    public ePrefabId ItemPrefabId => ePrefabId.PICKUP_BAZOOKA;

    public string WeaponDisplayName => "로켓런처";

    /// <summary>항상 원거리입니다 — 조준(1인칭 또는 우클릭 견착) 중에만 발사됩니다.</summary>
    public bool IsRanged => true;

    public float CooldownDuration => _catalogCooldown > 0f ? _catalogCooldown : _fireCooldown;

    /// <summary>카탈로그에서 가져온 쿨타임입니다. 0이면 프리팹 값을 씁니다.</summary>
    private float _catalogCooldown;

    /// <summary>카탈로그 정의를 얹습니다. 스포너가 스폰 직후 한 번 부릅니다.</summary>
    public void ApplyCatalogDefinition(WeaponDefinition definition)
    {
        if (definition == null) return;
        _catalogCooldown = definition.CooldownSeconds;
    }

    public float CooldownRemaining => Mathf.Max(0f, _nextFireTime - Time.time);

    // ------------------------------------------------------- 호스트 권위 판정용
    //
    // 호스트는 남의 무기 인스턴스를 들고 있지 않고 수치만 씁니다. HitscanGun 과 같은
    // 방식으로 Host* 로 노출합니다.

    public float HostAttackRange => _hostAttackRange;

    public float HostStunDuration => _hostStunDuration;

    public float HostStunImpact => _hostStunImpact;

    public float HostKnockbackSpeed => _hostKnockbackSpeed;

    // IHostAttackWeapon
    public bool HostIsMelee => false;
    public float HostHitRadius => 0f;
    public float HostStunSeconds => _hostStunDuration;
    /// <summary>폭발 모양은 로켓 기본값을 쓰고 반경만 이 무기 설정을 따릅니다 —
    /// 세기·수직 배율을 여기서 따로 정하면 로컬 폭발과 갈라집니다.</summary>
    public BlastProfile HostBlast => BlastProfile.Rocket.WithRadius(_hostBlastRadius);
    public float HostProjectileSpeed => _rocketSpeed;

    /// <summary>게이지 규약입니다(기획서 §4.1). 카탈로그 무기·맨손과 같습니다.</summary>
    public bool HostUsesStunGauge => true;

    public float HostCooldownSeconds => CooldownDuration;
    public Vector3 HostMuzzlePosition => _muzzle != null ? _muzzle.position : transform.position;
    public ePrefabId HostNetworkDefinitionId => ePrefabId.PICKUP_BAZOOKA;

    /// <summary>쏘는 순간 자기 화면에 로켓을 이미 띄웁니다.</summary>
    public bool HostDrawsOwnShotLocally => true;

    /// <summary>
    /// 남이 쏜 로켓을 내 화면에 그립니다.
    /// </summary>
    /// <remarks>
    /// 판정은 호스트가 이미 끝냈으므로 <b>연출만</b> 필요합니다. 같은 로켓 프리팹을 쓰되
    /// 소유자를 넘기지 않아, 날아가며 다시 판정하지 않고 보이기만 합니다.
    /// </remarks>
    public void HostPresentConfirmedAttack(Vector3 origin, Vector3 endPoint, Vector3 hitNormal,
        bool hasHit)
    {
        Vector3 from = _muzzle != null ? _muzzle.position : transform.position;
        Vector3 direction = endPoint - from;
        if (direction.sqrMagnitude < 0.0001f) return;
        direction.Normalize();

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
            from, Quaternion.LookRotation(direction, Vector3.up));
        // 남이 쏜 것을 그리기만 합니다. 판정은 이미 호스트가 끝냈습니다.
        projectile.Launch(direction, _rocketSpeed, null, _poolScope, hostJudgesActors: true);
    }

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

    public void Interact()
    {
        // 접속 중이면 호스트가 소유권을 정합니다. 로컬에서 먼저 들면 장비 fence 가
        // 어긋나 발사가 거부됩니다.
        ResolveNetworkReplica();
        if (_networkReplica != null && _networkReplica.IsConfigured)
        {
            RequestPickup();
            return;
        }

        PickUp();
    }

    /// <summary>호스트가 판정을 맡는 접속 상태인지입니다. 픽업·드롭이 쓰는 판단과
    /// 같은 조건이라, 발사 판정만 따로 어긋나지 않습니다.</summary>
    private bool IsHostJudged
    {
        get
        {
            ResolveNetworkReplica();
            return _networkReplica != null && _networkReplica.IsConfigured;
        }
    }

    private void ResolveNetworkReplica()
    {
        HostAuthorityObjectReplica replica = GetComponent<HostAuthorityObjectReplica>();
        if (replica == _networkReplica) return;

        if (_networkReplica != null) _networkReplica.StateApplied -= OnAuthorityStateApplied;
        _networkReplica = replica;
        if (_networkReplica != null) _networkReplica.StateApplied += OnAuthorityStateApplied;
    }

    /// <summary>호스트가 소유권을 확정한 뒤에야 실제로 손에 듭니다. 이 구독이 없으면
    /// 남의 화면에는 든 것처럼 보이지만 조준도 발사도 되지 않습니다.</summary>
    private void OnAuthorityStateApplied(HostObjectStateRecord state)
    {
        if (_networkReplica.IsHeldByLocalPlayer)
        {
            if (!_held) PickUp();
            return;
        }

        if (_held) ApplyDrop();
    }

    private async void RequestPickup()
    {
        try
        {
            ObjectInteractionResponse response =
                await _networkReplica.RequestPickupAsync(System.TimeSpan.FromSeconds(2));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][로켓런처 줍기 응답] result={response.Result.Result} " +
                $"commit={response.Result.CommittedSequence}");
        }
        catch (System.Exception exception)
        {
            LogPrinter.LogError($"[HostObject][로켓런처 줍기 실패] {exception}");
        }
    }

    private async void RequestDrop()
    {
        try { await _networkReplica.RequestDropAsync(System.TimeSpan.FromSeconds(2)); }
        catch (System.Exception exception) { LogPrinter.LogException(exception); }
    }

    private void Update()
    {
        // E 상호작용이 없는 자동 지급에서도 늦게 붙는 Replica를 구독합니다.
        ResolveNetworkReplica();
        if (_player == null || !_held)
        {
            return;
        }

        HeldItemUtility.SyncWeaponSocketToCameraMode(_player, transform.parent);

        if (PlayerInputReader.Local?.WasPressedThisFrame("DropWeapon") == true)
        {
            Drop();
            return;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            Time.time >= _nextFireTime &&
            PlayerActionGate.CanAttackWithHeldItem)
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
        ResolveNetworkReplica();
        if (_networkReplica != null && _networkReplica.IsConfigured)
        {
            RequestDrop();
            return;
        }

        ApplyDrop();
    }

    public void DiscardForNightEnd()
    {
        if (_held && _player != null) ApplyDrop();
        else HeldItemUtility.NotifyDropped(this);
        _held = false;
        StopAllCoroutines();
        transform.SetParent(null, true);
        gameObject.SetActive(false);
    }

    private void ApplyDrop()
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
        _nextFireTime = Time.time + CooldownDuration;
        PlayerActionGate.NotifyHeldItemFired();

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
        // 접속 중이면 사람에게 주는 넉백은 호스트가 정합니다. 로켓은 날아가고 터지는
        // 모습만 담당합니다.
        projectile.Launch(launchDirection, _rocketSpeed, _player.gameObject, _poolScope,
            IsHostJudged);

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
