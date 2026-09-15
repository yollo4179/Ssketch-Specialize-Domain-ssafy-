using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 조준 레이를 따라 즉시 명중하는 총(권총/스턴건류, 3등 아이템 계열)입니다. E로 줍고, 든
/// 상태에서는 G로 내려놓고 좌클릭(연사)으로 발사합니다. 조준은 WeaponAiming을 통해 —
/// 1인칭은 화면 중앙, 3인칭도 화면 중앙 크로스헤어를 씁니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class HitscanGun : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown,
    IWeaponAmmo, IRangedWeapon, IHostAttackWeapon
{
    [Header("Pickup")]
    [SerializeField] private float _pickupDistance = 2.3f;
    [SerializeField] private bool _useHandGunPoint;

    [Header("Ballistics")]
    [SerializeField] private float _range = 120f;
    [Tooltip("한 발과 다음 발 사이의 최소 간격(초). 세미오토라 연타 상한 역할을 합니다.")]
    [SerializeField] private float _fireCooldown = 0.2f;
    [SerializeField] private float _spreadDegrees = 0.8f;

    [Header("Magazine")]
    [Tooltip("재장전 없이 쏠 수 있는 발수.")]
    [SerializeField, Min(1)] private int _magazineSize = 8;
    [Tooltip("탄창을 비운 뒤 다시 쏠 수 있게 되기까지 걸리는 시간(초).")]
    [SerializeField, Min(0f)] private float _reloadSeconds = 1.5f;

    [Header("Impact")]
    [SerializeField] private float _knockbackSpeed = 1.8f;
    [SerializeField] private float _hitStunDuration = 0.45f;
    [SerializeField] private float _selfRecoil = 0.35f;

    [Header("Feel")]
    [SerializeField] private float _cameraShake = 0.09f;
    [SerializeField] private float _tracerSeconds = 0.055f;
    [SerializeField] private float _tracerWidth = 0.07f;

    [Header("Muzzle")]
    [SerializeField] private Transform _muzzle;

    private Transform _player;
    private bool _held;
    private float _nextFireTime;

    /// <summary>탄창에 남은 발수입니다. 음수면 아직 초기화되지 않은 상태로 보고 줍는
    /// 시점에 가득 채웁니다.</summary>
    private int _roundsRemaining = -1;

    /// <summary>재장전이 끝나는 시각입니다. 이 시각 전에는 발사할 수 없습니다.</summary>
    private float _reloadEndTime;

    private Material _tracerMaterial;
    private PoolScope _poolScope;
    private HostAuthorityObjectReplica _networkReplica;

    public ePrefabId ItemPrefabId => ePrefabId.PICKUP_PISTOL;

    public string WeaponDisplayName => "권총";

    /// <summary>항상 원거리입니다 — 조준(1인칭 또는 우클릭 견착) 중에만 발사됩니다.</summary>
    public bool IsRanged => true;

    public float CooldownDuration => _fireCooldown;

    public float CooldownRemaining => Mathf.Max(0f, _nextFireTime - Time.time);
    public float HostAttackRange => _range;
    public float HostKnockbackSpeed => _knockbackSpeed;
    public float HostHitStunDuration => _hitStunDuration;
    public Vector3 HostMuzzlePosition => _muzzle != null ? _muzzle.position : transform.position;

    // IHostAttackWeapon — 기존 이름을 그대로 두고 인터페이스 쪽만 맞춥니다. 이름을 바꾸면
    // 이 무기를 직접 참조하는 다른 코드가 함께 깨집니다.
    public bool HostIsMelee => false;
    public float HostHitRadius => 0f;
    public float HostStunSeconds => _hitStunDuration;
    public BlastProfile HostBlast => BlastProfile.None;
    public float HostProjectileSpeed => 0f;
    public float HostStunImpact => 100f;

    /// <summary>예전부터 즉시 기절을 써 왔고 그 감각이 검증되어 있어 바꾸지 않습니다.</summary>
    public bool HostUsesStunGauge => false;

    public float HostCooldownSeconds => CooldownDuration;
    public ePrefabId HostNetworkDefinitionId => ePrefabId.PICKUP_PISTOL;

    public void HostPresentConfirmedAttack(Vector3 origin, Vector3 endPoint, Vector3 hitNormal,
        bool hasHit)
    {
        PresentConfirmedAttack(origin, endPoint, hitNormal,
            hasHit ? HostAttackOutcome.Entity : HostAttackOutcome.Miss);
    }

    // ---- IWeaponAmmo ----

    public int MagazineSize => _magazineSize;

    /// <summary>줍기 전에는 -1(미초기화)이므로 0으로 깎아 내보냅니다.</summary>
    public int RoundsRemaining => Mathf.Max(0, _roundsRemaining);

    public bool IsReloading => Time.time < _reloadEndTime;

    public float ReloadDuration => _reloadSeconds;

    public float ReloadRemaining => Mathf.Max(0f, _reloadEndTime - Time.time);

    /// <summary>수동 재장전(R)입니다. 탄창이 가득 찼거나 이미 재장전 중이면 무시합니다 -
    /// 그냥 다시 걸어 주면 R 연타로 재장전을 무한히 늘릴 수 있습니다.</summary>
    public bool TryBeginReload()
    {
        if (IsReloading || _roundsRemaining >= _magazineSize)
        {
            return false;
        }

        BeginReload();
        return true;
    }

    public float InteractionRange => _pickupDistance;
    public string InteractPromptText => "E : 총 줍기";
    public bool HoldsInteractorInPlace => false;

    /// <summary>CombatSliceBootstrap이 InGame PoolScope를 전달합니다. Pool.md: "이펙트"도
    /// 반복 생성-제거 대상 — 연사 시 트레이서/머즐플래시/임팩트 스파크가 초당 여러 번
    /// 생성되므로 Pool 대상 1순위입니다. 설정되지 않으면 절차적 생성으로 대체합니다.</summary>
    public void Configure(PoolScope poolScope)
    {
        _poolScope = poolScope;
    }

    private void Start()
    {
        ResolveNetworkReplica();
        GameObject playerObject = GameObject.Find("LocalPlayer_UnityChan");
        if (playerObject != null)
        {
            _player = playerObject.transform;
        }

        if (_muzzle == null)
        {
            _muzzle = transform.Find("Muzzle");
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        _tracerMaterial = new Material(shader);
    }

    private void OnDestroy()
    {
        if (_networkReplica != null) _networkReplica.StateApplied -= OnAuthorityStateApplied;
    }

    public bool CanInteract(Vector3 interactorPosition)
    {
        ResolveNetworkReplica();
        return !_held &&
            (!RequiresAuthorityReplica() || (_networkReplica != null && _networkReplica.IsConfigured));
    }

    public void Interact()
    {
        ResolveNetworkReplica();
        Debug.Log($"[HostObject][권총 Interact] replica={_networkReplica != null} " +
            $"configured={_networkReplica != null && _networkReplica.IsConfigured} simulating={RequiresAuthorityReplica()}");
        if (_networkReplica != null && _networkReplica.IsConfigured)
        {
            RequestPickup();
            return;
        }
        if (RequiresAuthorityReplica())
        {
            Debug.LogWarning("[HostObject] 권총 스폰 확정(2401)을 기다리는 중입니다.");
            return;
        }
        PickUp();
    }

    private static bool RequiresAuthorityReplica() =>
        GameInstance.Instance != null && GameInstance.Instance.Services != null &&
        GameInstance.Instance.Services.HostSession.IsSimulating;

    private void Update()
    {
        if (_player == null || !_held)
        {
            return;
        }

        HeldItemUtility.SyncWeaponSocketToCameraMode(
            _player, transform.parent, _useHandGunPoint);

        if (PlayerInputReader.Local?.WasPressedThisFrame("DropWeapon") == true)
        {
            Drop();
            return;
        }

        // 홀드 연사에서 클릭당 1발(세미오토)로 바꿉니다.
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame &&
            CanFireNow() &&
            PlayerActionGate.CanFireRangedWeapon)
        {
            Fire();
        }
    }

    private void PickUp()
    {
        Transform socket = HeldItemUtility.GetOrCreateWeaponSocket(_player);
        HeldItemUtility.SyncWeaponSocketToCameraMode(_player, socket, _useHandGunPoint);

        HeldItemUtility.DropCurrentlyHeld(_player);

        _held = true;
        HeldItemUtility.NotifyPickedUp(this, gameObject);

        // 처음 줍는 총은 탄창이 비어 있는 상태(-1)이므로 채워 줍니다.
        if (_roundsRemaining < 0)
        {
            RefillMagazine();
        }

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            body.isKinematic = true;
            body.detectCollisions = false;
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

        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null)
        {
            body.isKinematic = false;
            body.detectCollisions = true;
            Rigidbody playerBody = _player.GetComponent<Rigidbody>();
            body.linearVelocity = playerBody != null ? playerBody.linearVelocity : Vector3.zero;
        }
    }

    private async void RequestPickup()
    {
        try
        {
            ObjectInteractionResponse response =
                await _networkReplica.RequestPickupAsync(System.TimeSpan.FromSeconds(2));
            Debug.Log($"[HostObject][권총 줍기 응답] result={response.Result.Result} " +
                $"commit={response.Result.CommittedSequence}");
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"[HostObject][권총 줍기 실패] {exception}");
        }
    }

    private async void RequestDrop()
    {
        try { await _networkReplica.RequestDropAsync(System.TimeSpan.FromSeconds(2)); }
        catch (System.Exception exception) { Debug.LogException(exception); }
    }

    private void OnAuthorityStateApplied(HostObjectStateRecord state)
    {
        if (_networkReplica.IsHeldByLocalPlayer)
        {
            if (!_held) PickUp();
            return;
        }
        if (_held) ApplyDrop();
    }

    private void ResolveNetworkReplica()
    {
        HostAuthorityObjectReplica replica = GetComponent<HostAuthorityObjectReplica>();
        if (replica == _networkReplica) return;

        if (_networkReplica != null) _networkReplica.StateApplied -= OnAuthorityStateApplied;
        _networkReplica = replica;
        if (_networkReplica != null) _networkReplica.StateApplied += OnAuthorityStateApplied;
    }

    /// <summary>지금 발사 가능한지입니다 - 재장전 중이 아니고, 연사 간격이 지났고,
    /// 탄이 남아 있어야 합니다.</summary>
    private bool CanFireNow()
    {
        return Time.time >= _reloadEndTime
            && Time.time >= _nextFireTime
            && _roundsRemaining > 0;
    }

    private void BeginReload()
    {
        _reloadEndTime = Time.time + _reloadSeconds;
        _roundsRemaining = _magazineSize;
    }

    /// <summary>탄창을 즉시 가득 채우고 재장전 대기를 없앱니다. 총을 새로 주울 때 씁니다.</summary>
    private void RefillMagazine()
    {
        _roundsRemaining = _magazineSize;
        _reloadEndTime = 0f;
    }

    private void Fire()
    {
        _nextFireTime = Time.time + _fireCooldown;

        // 캐릭터의 공격 상태 진입은 Animator가 아니라 IAttackable 계약으로 요청합니다.
        _player?.GetComponent<IAttackable>()?.TryAttack(ItemPrefabId);

        _roundsRemaining--;
        if (_roundsRemaining <= 0)
        {
            // 탄창을 비우면 자동으로 재장전에 들어갑니다. 수동 재장전 키는 두지 않습니다 -
            // R키는 이미 그림 던지기(ePlayerInputAction.Throw)에 물려 있습니다.
            BeginReload();
        }

        // 권위 세션에서는 이 프레임의 클릭이 2000 Fire edge로도 기록됩니다. 여기서
        // Raycast/피격을 실행하면 각 클라이언트가 서로 다른 결과를 만들므로, 탄약·모션만
        // 예측하고 실제 raycast와 impact 연출은 호스트의 2708 확정을 기다립니다.
        if (RequiresAuthorityReplica())
        {
            return;
        }

        Vector3 origin = _muzzle != null ? _muzzle.position : transform.position;
        Vector3 direction = ResolveDirection(origin);

        Vector3 endPoint = origin + direction * _range;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, _range, ~0, QueryTriggerInteraction.Ignore);

        RaycastHit? best = null;
        float nearest = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            if (_player != null && hit.transform.root == _player) continue;
            if (hit.transform.IsChildOf(transform)) continue;
            if (hit.distance >= nearest) continue;
            nearest = hit.distance;
            best = hit;
        }

        if (best.HasValue)
        {
            endPoint = best.Value.point;
            ApplyHit(best.Value, direction);
        }

        SpawnTracer(origin, endPoint);
        SpawnMuzzleFlash(origin, direction);
        CameraShake.ShakeAt(origin, _cameraShake);
        ExplosionAudio.Play(origin, 0.35f, 2.9f);

        Rigidbody playerBody = _player != null ? _player.GetComponent<Rigidbody>() : null;
        if (playerBody != null && _selfRecoil > 0f)
        {
            playerBody.AddForce(-direction * _selfRecoil, ForceMode.VelocityChange);
        }
    }

    /// <summary>2708로 확정된 총격 연출만 재생합니다. 물리나 기절은 건드리지 않습니다.</summary>
    public void PresentConfirmedAttack(Vector3 origin, Vector3 endPoint, Vector3 hitNormal,
        HostAttackOutcome outcome)
    {
        Vector3 direction = (endPoint - origin).sqrMagnitude > 0.0001f
            ? (endPoint - origin).normalized
            : transform.forward;
        SpawnTracer(origin, endPoint);
        SpawnMuzzleFlash(origin, direction);
        if (outcome == HostAttackOutcome.World || outcome == HostAttackOutcome.Entity)
            SpawnImpact(endPoint, hitNormal.sqrMagnitude > 0.0001f ? hitNormal : -direction);
        CameraShake.ShakeAt(origin, _cameraShake);
        ExplosionAudio.Play(origin, 0.35f, 2.9f);
    }

    private Vector3 ResolveDirection(Vector3 origin)
    {
        Vector3 direction = _muzzle != null ? _muzzle.forward : transform.forward;

        Camera camera = Camera.main;
        if (camera != null &&
            WeaponAiming.TryResolveAimPoint(camera, _player != null ? _player.gameObject : null,
                out Vector3 aimPoint, out Vector3 rayDirection))
        {
            direction = WeaponAiming.ResolveLaunchDirection(origin, aimPoint, rayDirection);
        }

        if (_spreadDegrees > 0f)
        {
            direction = Quaternion.Euler(
                Random.Range(-_spreadDegrees, _spreadDegrees),
                Random.Range(-_spreadDegrees, _spreadDegrees),
                0f) * direction;
        }

        return direction.normalized;
    }

    private void ApplyHit(RaycastHit hit, Vector3 direction)
    {
        Rigidbody body = hit.rigidbody;

        // 집에 걸린 그림도 총격에 반응해야 합니다(kinematic 해제).
        Painting.KnockLoose(body);

        if (body != null && !body.isKinematic)
        {
            StunnableActor actor = body.GetComponent<StunnableActor>();
            if (actor != null) actor.ApplyStun(_hitStunDuration);

            Vector3 push = (direction + Vector3.up * 0.25f).normalized * _knockbackSpeed;
            body.AddForce(push, ForceMode.VelocityChange);

            if (!body.freezeRotation)
            {
                body.AddTorque(Random.onUnitSphere * (_knockbackSpeed * 0.35f), ForceMode.VelocityChange);
            }
        }

        SpawnImpact(hit.point, hit.normal);
    }

    private void SpawnTracer(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.05f) return;

        FxPart part = RentFxPart(ePrefabId.FX_TRACER, PrimitiveType.Cylinder, "Tracer", _tracerMaterial);
        Transform t = part.transform;

        t.position = from + delta * 0.5f;
        t.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);

        part.duration = _tracerSeconds;
        part.startScale = new Vector3(_tracerWidth, length * 0.5f, _tracerWidth);
        part.endScale = new Vector3(_tracerWidth * 0.2f, length * 0.5f, _tracerWidth * 0.2f);
        part.scaleEase = 1f;
        part.startColor = new Color(1f, 0.95f, 0.62f, 1f);
        part.endColor = new Color(1f, 0.8f, 0.35f, 0f);
        part.colorEase = 1f;
        part.velocity = Vector3.zero;
        part.gravity = 0f;
        part.spin = Vector3.zero;
        part.Begin();
    }

    /// <summary>Hovl Studio 총구 화염 이펙트 — 총이 바라보는 방향으로 회전시켜 붙인다.</summary>
    private void SpawnMuzzleFlash(Vector3 origin, Vector3 direction)
    {
        Quaternion rotation = direction.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(direction, Vector3.up)
            : Quaternion.identity;
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_HOVL_MUZZLE, origin + direction * 0.18f, rotation, 0.5f);
    }

    /// <summary>Hovl Studio 히트 이펙트 — 맞은 면의 노멀 방향으로 회전시켜 붙인다.</summary>
    private void SpawnImpact(Vector3 point, Vector3 normal)
    {
        Quaternion rotation = normal.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(normal, Vector3.up)
            : Quaternion.identity;
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_HOVL_HIT, point + normal * 0.05f, rotation, 1.0f);
    }

    /// <summary>PoolScope가 있으면 대여, 없으면 절차적으로 만듭니다. 두 경로 모두 새
    /// 이펙트 값을 채워 넣기 전에 ResetForReuse()로 이전 재생 상태를 지웁니다.</summary>
    private FxPart RentFxPart(ePrefabId id, PrimitiveType fallbackShape, string name, Material fallbackMaterial)
    {
        FxPart part;

        if (_poolScope != null)
        {
            PoolableObject pooled = _poolScope.Rent(id);
            part = pooled.GetComponent<FxPart>();
            part.ConfigurePool(_poolScope);
        }
        else
        {
            GameObject go = GameObject.CreatePrimitive(fallbackShape);
            go.name = name;
            Destroy(go.GetComponent<Collider>());

            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = fallbackMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            part = go.AddComponent<FxPart>();
        }

        part.ResetForReuse();
        return part;
    }
}
