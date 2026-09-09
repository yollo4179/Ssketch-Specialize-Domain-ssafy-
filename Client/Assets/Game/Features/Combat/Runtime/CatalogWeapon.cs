using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// <see cref="WeaponCatalog"/>의 정의 하나를 실제로 굴리는 무기입니다. 20종을 위해 클래스를
/// 20개 만들지 않고, 이 하나가 <see cref="eWeaponBehavior"/> 세 가지를 데이터대로 수행합니다.
///
/// 기존 전용 무기(<see cref="PickupStunWeapon"/>, <see cref="HitscanGun"/>,
/// <see cref="BazookaWeapon"/>)는 그대로 둡니다 — 이미 동작하고 트레이서·로켓 Pool 같은
/// 전용 연출이 붙어 있어서, 지금 갈아엎으면 되던 것이 깨집니다. 카탈로그에서 그 넷은
/// <see cref="WeaponDefinition.LegacyPickupId"/>로 표시해 두고 스포너가 전용 프리팹을 씁니다.
///
/// 조작은 기존 무기와 같습니다: E 줍기 / G 내려놓기 / 좌클릭 사용.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class CatalogWeapon : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown, IRangedWeapon
{
    [Header("겨냥")]
    [Tooltip("근접 판정 구의 반지름(m)입니다. 사거리와 달리 얼마나 빗나가도 맞는가를 정합니다.")]
    [SerializeField] private float _meleeHitRadius = 0.85f;

    [Tooltip("주울 수 있는 거리(m)입니다.")]
    [SerializeField] private float _pickupDistance = 2.3f;

    private WeaponDefinition _weapon;
    private Transform _player;
    private Transform _socket;
    private bool _held;
    private bool _swinging;
    private float _nextUseTime;
    private Collider _pickupCollider;
    private Rigidbody _pickupBody;
    private Quaternion _restingLocalRotation;
    private PoolScope _poolScope;

    /// <summary>양손 무기는 몸 앞으로, 근접은 손 쪽으로 잡습니다.
    ///
    /// 잡는 자세뿐 아니라 <see cref="IRangedWeapon"/>로서 조준 대상인지도 이 값이 정합니다.
    /// 정의가 아직 주입되지 않았으면 false입니다 — 사거리도 동작도 모르는 상태로
    /// 견착에 들어가면 근접무기를 들고 조준하는 일이 생깁니다.</summary>
    public bool IsRanged => _weapon != null && _weapon.Behavior != eWeaponBehavior.Melee;

    public ePrefabId ItemPrefabId => _weapon != null
        && _weapon.LegacyPickupId != ePrefabId.NONE
            ? _weapon.LegacyPickupId
            : ePrefabId.PICKUP_CATALOG_WEAPON;

    public float InteractionRange => _pickupDistance;

    public string InteractPromptText =>
        "E : " + (_weapon != null ? _weapon.DisplayName : "무기") + " 줍기";

    public bool HoldsInteractorInPlace => false;

    public string WeaponDisplayName => _weapon != null ? _weapon.DisplayName : "무기";

    public float CooldownDuration => _weapon != null ? _weapon.CooldownSeconds : 0f;

    public float CooldownRemaining => Mathf.Max(0f, _nextUseTime - Time.time);

    /// <summary>스포너가 만든 직후 어떤 무기인지 알려줍니다. 이 호출 전에는 아무것도
    /// 하지 않습니다 — 정의 없이는 사거리도 쿨타임도 없습니다.</summary>
    public void Configure(WeaponDefinition weapon)
    {
        _weapon = weapon;
        gameObject.name = "Pickup_" + (weapon != null ? weapon.DisplayName : "Unknown");
    }

    /// <summary>탄도(트레이서)를 Pool에서 빌리는 데 씁니다. HitscanGun과 같은 이유로
    /// 트레이서만 Pool을 씁니다 — 무기 종류와 상관없이 같은 프리팹이라 재사용이 됩니다.
    /// 무기별로 다른 Epic Toon FX는 종류가 60개라 Pool에 넣지 않습니다.</summary>
    public void Configure(PoolScope poolScope)
    {
        _poolScope = poolScope;
    }

    private void Start()
    {
        GameObject playerObject = GameObject.Find("LocalPlayer_UnityChan");
        if (playerObject != null) _player = playerObject.transform;

        _pickupCollider = GetComponent<Collider>();
        _pickupBody = GetComponent<Rigidbody>();
        RestOnGround();
    }

    public bool CanInteract(Vector3 interactorPosition) => !_held && _weapon != null;

    public void Interact() => PickUp();

    private void Update()
    {
        if (!_held || _player == null) return;

        SyncSocket();

        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
        {
            Drop();
            return;
        }

        bool canUse = Mouse.current != null
            && Mouse.current.leftButton.wasPressedThisFrame
            && Time.time >= _nextUseTime
            && !PaintingEasel.AnyPaintingActive
            && !PlayerInteractor.IsCarryingPainting
            // 근접은 조준 없이 바로 휘두르고, 원거리는 조준 중에만 나갑니다.
            && (!IsRanged || PlayerActionGate.IsAiming);

        if (canUse) Use();
    }

    private void LateUpdate()
    {
        if (!_held || _socket == null) return;

        if (transform.parent != _socket) transform.SetParent(_socket, false);

        transform.localPosition = IsRanged
            ? new Vector3(0f, 0f, 0.1f)
            : new Vector3(0f, 0f, -0.05f);

        if (!_swinging) transform.localRotation = _restingLocalRotation;
        transform.localScale = Vector3.one;
    }

    // --------------------------------------------------------------- 획득/해제

    private void PickUp()
    {
        if (_player == null || _weapon == null) return;

        HeldItemUtility.DropCurrentlyHeld(_player);

        _socket = IsRanged
            ? HeldItemUtility.GetOrCreateWeaponSocket(_player)
            : HeldItemUtility.GetOrCreateMeleeSocket(_player);
        SyncSocket();

        _held = true;
        _swinging = false;
        HeldItemUtility.NotifyPickedUp(this, gameObject);

        SetPhysicsActive(false);

        transform.SetParent(_socket, false);
        transform.localPosition = Vector3.zero;
        // 원기둥 프리미티브는 기본 축이 세로(Y)라, 소켓 앞(Z)을 겨누게 90도 눕힙니다.
        transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        transform.localScale = Vector3.one;
        _restingLocalRotation = transform.localRotation;
    }

    public void Drop()
    {
        _held = false;
        _swinging = false;
        HeldItemUtility.NotifyDropped(this);
        StopAllCoroutines();
        transform.SetParent(null, true);

        if (_player != null)
        {
            transform.position = _player.position + _player.forward * 1.1f + Vector3.up * 2f;
            transform.rotation = Quaternion.Euler(0f, _player.eulerAngles.y, 0f);
        }

        transform.localScale = Vector3.one;
        RestOnGround();
        SetPhysicsActive(true);
        _socket = null;
    }

    private void SyncSocket()
    {
        if (IsRanged) HeldItemUtility.SyncWeaponSocketToCameraMode(_player, _socket);
        else HeldItemUtility.SyncMeleeSocketToCameraMode(_player, _socket);
    }

    /// <summary>
    /// 바닥에 파묻히거나 공중에 뜨지 않게 지면 위에 올려놓습니다.
    ///
    /// 자기 콜라이더는 건너뜁니다 — 위에서 아래로 쏘면 <b>자기 자신</b>의 윗면에 먼저
    /// 맞아서 부를 때마다 조금씩 떠오릅니다(실제로 y=0.3이어야 할 픽업이 0.95에 떴습니다).
    /// </summary>
    private void RestOnGround()
    {
        Vector3 origin = transform.position + Vector3.up * 2f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 6f, ~0,
            QueryTriggerInteraction.Ignore);

        float highestGround = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.point.y > highestGround) highestGround = hit.point.y;
        }

        if (float.IsNegativeInfinity(highestGround)) return;

        transform.position = new Vector3(
            transform.position.x, highestGround + PickupGroundOffset, transform.position.z);
    }

    /// <summary>지면 위로 띄우는 높이(m)입니다. 콜라이더 아래쪽 절반(0.2)보다 커야 바닥에
    /// 파묻히지 않습니다.</summary>
    private const float PickupGroundOffset = 0.3f;

    /// <summary>들고 있는 동안은 물리와 충돌을 끕니다 — 안 그러면 자기 몸에 걸려
    /// 플레이어가 튕겨 나갑니다.</summary>
    private void SetPhysicsActive(bool active)
    {
        if (_pickupBody == null) _pickupBody = GetComponent<Rigidbody>();
        if (_pickupCollider == null) _pickupCollider = GetComponent<Collider>();

        if (_pickupBody != null)
        {
            if (!_pickupBody.isKinematic)
            {
                _pickupBody.linearVelocity = Vector3.zero;
                _pickupBody.angularVelocity = Vector3.zero;
            }

            _pickupBody.isKinematic = true;
            _pickupBody.detectCollisions = active;
        }

        if (_pickupCollider != null) _pickupCollider.enabled = active;
    }

    // ------------------------------------------------------------------- 사용

    private void Use()
    {
        _nextUseTime = Time.time + _weapon.CooldownSeconds;

        bool characterAnimationStarted = _player != null
            && _player.GetComponent<CharacterModeSelector>() is { } modeSelector
            && modeSelector.TryUsePrimaryAction(ItemPrefabId);

        Vector3 origin = AimOrigin();
        Vector3 aim = AimDirection();

        // 이펙트는 조준 원점(카메라 앞)이 아니라 총구에서 터져야 합니다 — 3인칭에서 카메라는
        // 캐릭터 뒤에 있어서, 거기서 터뜨리면 화면 앞쪽 허공에서 불꽃이 납니다.
        Vector3 muzzle = MuzzleWorldPosition(aim);
        CatalogWeaponFx.Play(_weapon.MuzzleEffect, muzzle, Quaternion.LookRotation(aim));

        switch (_weapon.Behavior)
        {
            case eWeaponBehavior.Melee:
                if (!characterAnimationStarted)
                {
                    StartCoroutine(SwingAnimation());
                }
                Melee(aim);
                break;

            case eWeaponBehavior.Hitscan:
                Hitscan(origin, muzzle, aim);
                break;

            case eWeaponBehavior.Projectile:
                Launch(muzzle, aim);
                break;
        }
    }

    private void Melee(Vector3 aim)
    {
        Vector3 flat = new Vector3(aim.x, 0f, aim.z).normalized;
        Vector3 center = _player.position + Vector3.up * 0.45f + flat * (_weapon.Range * 0.58f);

        StunnableActor best = null;
        float bestDistance = float.MaxValue;

        foreach (Collider hit in Physics.OverlapSphere(center, _meleeHitRadius, ~0,
                     QueryTriggerInteraction.Ignore))
        {
            StunnableActor candidate = hit.GetComponentInParent<StunnableActor>();
            if (candidate == null || candidate.transform.IsChildOf(_player)) continue;

            Vector3 toTarget = candidate.transform.position - _player.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) continue;

            // 등 뒤에 있는 대상까지 맞으면 휘두르는 방향이 의미가 없어집니다.
            if (Vector3.Dot(flat, toTarget.normalized) < 0.15f) continue;

            if (toTarget.sqrMagnitude < bestDistance)
            {
                bestDistance = toTarget.sqrMagnitude;
                best = candidate;
            }
        }

        if (best == null) return;

        CatalogWeaponFx.Play(_weapon.ImpactEffect,
            best.transform.position + Vector3.up * 0.45f, Quaternion.LookRotation(-flat));
        CatalogWeaponDamage.ApplyDirect(_weapon, best, flat);
    }

    /// <summary>
    /// 즉시 명중하는 사격입니다. 판정은 <paramref name="origin"/>(카메라 앞)에서 하고,
    /// 탄도는 <paramref name="muzzle"/>(총구)에서 그립니다 — 판정을 총구에서 하면 3인칭에서
    /// 조준점과 탄착점이 어긋나고, 탄도를 카메라에서 그리면 화면을 가로지르는 선이 됩니다.
    ///
    /// 빗나가도 탄도는 그립니다. 예전에는 안 맞으면 그냥 돌아가서, 쏜 사람 입장에서 발사
    /// 자체가 안 된 것처럼 보였습니다.
    /// </summary>
    private void Hitscan(Vector3 origin, Vector3 muzzle, Vector3 aim)
    {
        bool struck = Physics.Raycast(origin, aim, out RaycastHit hit, _weapon.Range, ~0,
            QueryTriggerInteraction.Ignore);

        Vector3 endPoint = struck ? hit.point : origin + aim * _weapon.Range;
        SpawnTracer(muzzle, endPoint);

        if (!struck) return;

        CatalogWeaponFx.Play(_weapon.ImpactEffect, hit.point, Quaternion.LookRotation(hit.normal));

        StunnableActor target = hit.collider.GetComponentInParent<StunnableActor>();
        if (target != null && !target.transform.IsChildOf(_player))
        {
            CatalogWeaponDamage.ApplyDirect(_weapon, target, aim);
        }
    }

    /// <summary>총구에서 탄착점까지 가늘고 짧게 남는 선입니다. Pool이 없으면 생략합니다 —
    /// 연출이라 없어도 판정에는 지장이 없습니다.</summary>
    private void SpawnTracer(Vector3 from, Vector3 to)
    {
        if (_poolScope == null) return;

        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.05f) return;

        PoolableObject pooled = _poolScope.Rent(ePrefabId.FX_TRACER);
        FxPart part = pooled.GetComponent<FxPart>();
        if (part == null) return;

        part.ConfigurePool(_poolScope);
        part.ResetForReuse();

        // 실린더는 로컬 Y가 길이 축이라, 절반 길이로 스케일하고 발사 방향으로 눕힙니다.
        part.transform.position = from + delta * 0.5f;
        part.transform.rotation = Quaternion.FromToRotation(Vector3.up, delta / length);

        const float width = 0.05f;
        part.duration = 0.06f;
        part.startScale = new Vector3(width, length * 0.5f, width);
        part.endScale = new Vector3(width * 0.2f, length * 0.5f, width * 0.2f);
        part.scaleEase = 1f;
        part.startColor = new Color(1f, 0.95f, 0.62f, 1f);
        part.endColor = new Color(1f, 0.8f, 0.35f, 0f);
        part.colorEase = 1f;
        part.velocity = Vector3.zero;
        part.gravity = 0f;
        part.spin = Vector3.zero;
        part.Begin();
    }

    private void Launch(Vector3 muzzle, Vector3 aim)
    {
        GameObject projectileObject = new GameObject("Projectile_" + _weapon.DisplayName);
        projectileObject.AddComponent<CatalogWeaponProjectile>()
            .Launch(_weapon, _player, muzzle, aim);
    }

    /// <summary>판정을 시작하는 지점입니다. 화면 중앙을 겨눈 대로 맞아야 하므로 카메라
    /// 앞에서 잡습니다 — 무기 모델은 시점에 따라 화면 구석에 붙어서, 거기서 쏘면
    /// 조준선과 탄착점이 어긋나 보입니다.</summary>
    private Vector3 AimOrigin()
    {
        Camera camera = Camera.main;
        if (camera != null) return camera.transform.position + camera.transform.forward * 0.8f;
        return _player.position + Vector3.up * 1.2f + _player.forward * 0.6f;
    }

    /// <summary>이펙트와 탄도가 시작되는 지점입니다. 들고 있는 무기의 앞쪽 끝이라,
    /// 3인칭에서도 캐릭터 손에서 나가는 것으로 보입니다.</summary>
    private Vector3 MuzzleWorldPosition(Vector3 aim)
    {
        return transform.position + aim.normalized * 0.35f;
    }

    private Vector3 AimDirection()
    {
        Camera camera = Camera.main;
        if (camera != null) return camera.transform.forward;
        return _player.forward;
    }

    private IEnumerator SwingAnimation()
    {
        _swinging = true;

        Quaternion rest = _restingLocalRotation;
        Quaternion back = rest * Quaternion.Euler(-35f, -25f, 0f);
        Quaternion strike = rest * Quaternion.Euler(55f, 30f, 0f);
        const float halfDuration = 0.1f;

        yield return Sweep(back, strike, halfDuration);
        yield return Sweep(strike, rest, halfDuration);

        if (_held) transform.localRotation = rest;
        _swinging = false;
    }

    private IEnumerator Sweep(Quaternion from, Quaternion to, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && _held)
        {
            elapsed += Time.deltaTime;
            transform.localRotation = Quaternion.Slerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
    }
}
