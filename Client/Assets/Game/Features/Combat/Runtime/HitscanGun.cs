using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 조준 레이를 따라 즉시 명중하는 총(권총/스턴건류, 3등 아이템 계열)입니다. E로 줍고, 든
/// 상태에서는 G로 내려놓고 좌클릭(연사)으로 발사합니다. 조준은 WeaponAiming을 통해 —
/// 1인칭은 화면 중앙, 3인칭도 화면 중앙 크로스헤어를 씁니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class HitscanGun : MonoBehaviour, IHeldItem, IInteractable
{
    [Header("Pickup")]
    [SerializeField] private float _pickupDistance = 2.3f;

    [Header("Ballistics")]
    [SerializeField] private float _range = 120f;
    [SerializeField] private float _fireCooldown = 0.14f;
    [SerializeField] private float _spreadDegrees = 0.8f;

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
    private Material _tracerMaterial;
    private Material _muzzleFlashMaterial;
    private Material _impactMaterial;
    private PoolScope _poolScope;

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
        _muzzleFlashMaterial = new Material(shader);
        _impactMaterial = new Material(shader);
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

        if (Mouse.current != null && Mouse.current.leftButton.isPressed && Time.time >= _nextFireTime &&
            !PaintingEasel.AnyPaintingActive && !PlayerInteractor.IsCarryingPainting)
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
        OfflinePlayerController.SuppressBasicAttack = true;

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
        _held = false;
        OfflinePlayerController.SuppressBasicAttack = false;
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

    private void Fire()
    {
        _nextFireTime = Time.time + _fireCooldown;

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

    private void SpawnMuzzleFlash(Vector3 origin, Vector3 direction)
    {
        FxPart part = RentFxPart(ePrefabId.FX_SPARK, PrimitiveType.Sphere, "MuzzleFlash", _muzzleFlashMaterial);
        part.transform.position = origin + direction * 0.18f;

        part.duration = 0.06f;
        part.startScale = Vector3.one * 0.42f;
        part.endScale = Vector3.one * 0.08f;
        part.scaleEase = 1f;
        part.startColor = new Color(1f, 0.93f, 0.6f, 1f);
        part.endColor = new Color(1f, 0.7f, 0.25f, 0f);
        part.velocity = Vector3.zero;
        part.gravity = 0f;
        part.spin = Vector3.zero;
        part.Begin();
    }

    private void SpawnImpact(Vector3 point, Vector3 normal)
    {
        for (int i = 0; i < 4; i++)
        {
            FxPart part = RentFxPart(ePrefabId.FX_SPARK, PrimitiveType.Sphere, "ImpactSpark", _impactMaterial);
            part.transform.position = point + normal * 0.05f;

            part.duration = Random.Range(0.18f, 0.34f);
            part.startScale = Vector3.one * Random.Range(0.10f, 0.18f);
            part.endScale = Vector3.one * 0.02f;
            part.scaleEase = 1f;
            part.startColor = new Color(1f, Random.Range(0.7f, 0.95f), 0.35f, 1f);
            part.endColor = new Color(1f, 0.5f, 0.1f, 0f);
            part.velocity = (normal + Random.insideUnitSphere * 0.8f).normalized * Random.Range(3f, 7f);
            part.gravity = 12f;
            part.spin = Vector3.zero;
            part.Begin();
        }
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
