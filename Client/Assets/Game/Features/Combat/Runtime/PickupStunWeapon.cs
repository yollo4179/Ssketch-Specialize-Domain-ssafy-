using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public enum StunWeaponKind
{
    Taser,
    Club
}

/// <summary>
/// 전기 충격기(2등 아이템, 근거리 기절)와 클럽류 근접 무기입니다. E로 줍고(IInteractable),
/// 든 상태에서는 G로 내려놓고 좌클릭으로 휘두릅니다. G/좌클릭은 PlayerInteractor의 액션
/// 배선을 타지 않고 원본처럼 직접 장치를 읽습니다 — CanvasPainter와 같은 패턴.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public sealed class PickupStunWeapon : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown,
    IHostAttackWeapon, ICatalogTunedWeapon
{
    [SerializeField] private StunWeaponKind _weaponKind;
    [SerializeField] private float _pickupDistance = 2.3f;
    [SerializeField] private float _attackRange = 2.2f;
    [SerializeField] private float _hitRadius = 0.85f;
    [SerializeField] private float _taserStunDuration = 3f;
    [SerializeField] private float _clubHitStunDuration = 0.1f;
    [SerializeField] private float _taserCooldown = 0.8f;
    [SerializeField] private float _clubCooldown = 0.5f;

    /// <summary>카탈로그에서 가져온 쿨타임입니다. 0이면 아직 못 가져온 것이고, 그때만
    /// 위의 프리팹 값을 씁니다.</summary>
    private float _catalogCooldown;

    [Header("Held Pose")]
    [SerializeField] private Vector3 _taserHoldPosition = new Vector3(0f, 0f, -0.05f);
    // 원기둥 기본 축(로컬 Y, 세로)이 소켓의 앞(Z)을 향하도록 90도 보정 — 안 그러면 세워진
    // 채로 고정되어 목표를 겨누지 못하는 것처럼 보인다.
    [SerializeField] private Vector3 _taserHoldEuler = new Vector3(90f, 0f, 0f);
    // 클럽의 장착 포즈는 CharacterModeCatalog의 MeleeWeaponSocket에서 관리한다.
    // 네트워크 Replica가 장착 오브젝트를 소켓 기준 identity로 맞추므로 여기서는 중복 보정하지 않는다.
    [SerializeField] private Vector3 _clubHoldPosition = Vector3.zero;
    [SerializeField] private Vector3 _clubHoldEuler = Vector3.zero;
    [SerializeField] private float _clubPushStrength = 2.2f;

    private Transform _player;
    private Transform _socket;
    private bool _held;
    private float _nextAttackTime;
    private Collider _pickupCollider;
    private Rigidbody _pickupBody;
    private bool _swingInProgress;
    private Quaternion _restingLocalRotation;
    private PoolScope _poolScope;
    private HostAuthorityObjectReplica _networkReplica;

    public ePrefabId ItemPrefabId => _weaponKind == StunWeaponKind.Club
        ? ePrefabId.PICKUP_CLUB
        : ePrefabId.PICKUP_TASER;

    public string WeaponDisplayName => _weaponKind == StunWeaponKind.Taser ? "전기 충격기" : "야구방망이";

    /// <summary>
    /// 다음 공격까지의 간격(초)입니다.
    /// </summary>
    /// <remarks>
    /// 카탈로그에 이 무기의 정의가 있으면 <b>그 값을 씁니다.</b> 같은 무기의 수치가
    /// 프리팹과 카탈로그 두 곳에 있으면 한쪽만 고쳐 놓고 왜 안 바뀌는지 찾게 됩니다 —
    /// 실제로 야구방망이가 프리팹 0.5초 · 카탈로그 1초로 갈라져 있었습니다.
    /// </remarks>
    public float CooldownDuration => _catalogCooldown > 0f
        ? _catalogCooldown
        : (_weaponKind == StunWeaponKind.Taser ? _taserCooldown : _clubCooldown);

    public float CooldownRemaining => Mathf.Max(0f, _nextAttackTime - Time.time);
    public float HostAttackRange => _attackRange;
    public float HostHitRadius => _hitRadius;
    /// <summary>
    /// 게이지가 가득 찼을 때 걸리는 기절 시간(초)입니다. 카탈로그의 StunSeconds 를 씁니다.
    /// </summary>
    /// <remarks>
    /// 프리팹 필드는 게이지가 없던 시절의 <b>타격당 경직</b>이라 매우 짧습니다(방망이 0.1초).
    /// 게이지가 붙은 뒤로는 "몇 대를 모아 얻는 결과"가 되었으므로 그 값을 그대로 쓰면
    /// 7대를 맞혀도 기절이 눈에 보이지 않습니다.
    /// </remarks>
    public float HostStunDuration => CatalogStunSeconds;

    /// <summary>카탈로그 값이 없으면 프리팹 값으로 물러납니다.</summary>
    private float CatalogStunSeconds => _catalogDefinition != null
        && _catalogDefinition.StunSeconds > 0f
        ? _catalogDefinition.StunSeconds
        : (_weaponKind == StunWeaponKind.Taser ? _taserStunDuration : _clubHitStunDuration);
    public float HostPushStrength => _clubPushStrength;

    // IHostAttackWeapon
    public bool HostIsMelee => true;
    public float HostStunSeconds => HostStunDuration;
    public BlastProfile HostBlast => BlastProfile.None;
    public float HostProjectileSpeed => 0f;
    /// <summary>
    /// 한 대 맞을 때마다 차오르는 누적량입니다. 카탈로그의 StunImpact 를 씁니다.
    /// </summary>
    /// <remarks>
    /// 카탈로그에 이미 <b>15</b> 로 들어 있습니다 — 기획자가 "7대를 맞춰야 기절"로
    /// 의도해 둔 값입니다(100 / 15). 예전에는 이 값을 보지 않고 100 을 박아 두어
    /// 맞을 때마다 즉시 기절했습니다.
    /// </remarks>
    public float HostStunImpact => CatalogStunImpact;

    /// <summary>게이지가 가득 찰 때 기절합니다(기획서 §4.1).</summary>
    public bool HostUsesStunGauge => true;

    /// <summary>카탈로그 값이 없으면 즉시 기절로 물러납니다.</summary>
    private float CatalogStunImpact => _catalogDefinition != null
        && _catalogDefinition.StunImpact > 0f ? _catalogDefinition.StunImpact : 100f;

    public float HostKnockbackSpeed => _clubPushStrength;
    public float HostCooldownSeconds => CooldownDuration;
    public Vector3 HostMuzzlePosition => transform.position;

    /// <summary>테이저는 아직 네트워크에 올리지 않습니다. 클럽만 올립니다.</summary>
    public ePrefabId HostNetworkDefinitionId =>
        _weaponKind == StunWeaponKind.Club ? ePrefabId.PICKUP_CLUB : ePrefabId.NONE;

    /// <summary>휘두르는 모션만 로컬이고, 타격 연출은 호스트 확정을 기다립니다.</summary>
    public bool HostDrawsOwnShotLocally => false;

    public void HostPresentConfirmedAttack(Vector3 origin, Vector3 endPoint, Vector3 hitNormal,
        bool hasHit)
    {
        PresentConfirmedAttack(endPoint, hasHit);
    }

    public float InteractionRange => _pickupDistance;
    public string InteractPromptText => "E : " + (_weaponKind == StunWeaponKind.Taser ? "테이저" : "클럽") + " 줍기";
    public bool HoldsInteractorInPlace => false;

    /// <summary>CombatSliceBootstrap이 절차적으로 배치한 직후 종류를 지정합니다.</summary>
    public void Configure(StunWeaponKind weaponKind)
    {
        _weaponKind = weaponKind;
    }

    /// <summary>
    /// 카탈로그의 정의를 얹습니다. 스포너가 스폰 직후 한 번 부릅니다.
    /// </summary>
    /// <remarks>
    /// 지금 가져오는 것은 쿨타임뿐입니다. 사거리·기절 시간 등 나머지는 프리팹 값과
    /// 카탈로그 값이 여전히 다르며, 그것까지 한 번에 옮기면 손대지 않은 무기의 손맛이
    /// 조용히 바뀝니다. 옮길 때는 값마다 확인하면서 옮기는 편이 안전합니다.
    /// </remarks>
    /// <summary>모델 배치를 매 프레임 다시 입히기 위해 들고 있는 정의입니다.</summary>
    private WeaponDefinition _catalogDefinition;

    public void ApplyCatalogDefinition(WeaponDefinition definition)
    {
        if (definition == null) return;

        _catalogDefinition = definition;
        _catalogCooldown = definition.CooldownSeconds;
    }

    // 사거리·기절 시간 등 나머지 수치는 아직 프리팹 값을 씁니다. 한 번에 옮기면 손대지
    // 않은 무기의 손맛이 조용히 바뀌므로, 값마다 확인하면서 옮기는 편이 안전합니다.

    /// <summary>CombatSliceBootstrap이 InGame PoolScope를 전달 — 타격 이펙트(Hovl Hit)를
    /// 풀에서 대여하는 데 씁니다. HitscanGun/BazookaWeapon과 같은 이유(Pool.md: 이펙트는
    /// 반복 생성-제거 대상).</summary>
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

        _pickupCollider = GetComponent<Collider>();
        _pickupBody = GetComponent<Rigidbody>();

        if (_pickupBody != null)
        {
            if (!_pickupBody.isKinematic)
            {
                _pickupBody.linearVelocity = Vector3.zero;
                _pickupBody.angularVelocity = Vector3.zero;
            }

            _pickupBody.isKinematic = true;
            _pickupBody.detectCollisions = true;
        }
    }

    private void OnDestroy()
    {
        if (_networkReplica != null) _networkReplica.StateApplied -= OnAuthorityStateApplied;
    }

    public bool CanInteract(Vector3 interactorPosition)
    {
        ResolveNetworkReplica();
        return !_held &&
            (_weaponKind != StunWeaponKind.Club || !RequiresAuthorityReplica() ||
                (_networkReplica != null && _networkReplica.IsConfigured));
    }

    public void Interact()
    {
        ResolveNetworkReplica();
        LogPrinter.Log(LogTag.HostObject, $"[HostObject][근접무기 Interact] kind={_weaponKind} replica={_networkReplica != null} " +
            $"configured={_networkReplica != null && _networkReplica.IsConfigured} simulating={RequiresAuthorityReplica()}");
        if (_weaponKind == StunWeaponKind.Club && _networkReplica != null && _networkReplica.IsConfigured)
        {
            RequestPickup();
            return;
        }
        if (_weaponKind == StunWeaponKind.Club && RequiresAuthorityReplica())
        {
            LogPrinter.LogWarning("[HostObject] 방망이 스폰 확정(2401)을 기다리는 중입니다.");
            return;
        }
        TryPickUp();
    }

    private static bool RequiresAuthorityReplica() =>
        GameInstance.Instance != null && GameInstance.Instance.Services != null &&
        GameInstance.Instance.Services.HostSession.IsSimulating;

    private void Update()
    {
        // E 상호작용이 없는 자동 지급에서도 늦게 붙는 Replica를 구독합니다.
        ResolveNetworkReplica();
        if (_player == null || !_held)
        {
            return;
        }

        HeldItemUtility.SyncMeleeSocketToCameraMode(_player, _socket);

        if (PlayerInputReader.Local?.WasPressedThisFrame("DropWeapon") == true)
        {
            Drop();
            return;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            Time.time >= _nextAttackTime &&
            PlayerActionGate.CanAttackWithHeldItem)
        {
            Attack();
        }
    }

    private void LateUpdate()
    {
        if (!_held || _socket == null)
        {
            return;
        }

        if (_pickupBody == null) _pickupBody = GetComponent<Rigidbody>();
        if (_pickupCollider == null) _pickupCollider = GetComponent<Collider>();

        if (_pickupBody != null)
        {
            if (!_pickupBody.isKinematic)
            {
                _pickupBody.linearVelocity = Vector3.zero;
                _pickupBody.angularVelocity = Vector3.zero;
                _pickupBody.isKinematic = true;
            }

            _pickupBody.detectCollisions = false;
        }

        if (_pickupCollider != null)
        {
            _pickupCollider.enabled = false;
        }

        if (transform.parent != _socket)
        {
            transform.SetParent(_socket, false);
        }

        transform.localPosition = _weaponKind == StunWeaponKind.Taser ? _taserHoldPosition : _clubHoldPosition;

        // 클럽은 플레이 모드에서 손에 든 각도를 직접 조정해 기준값을 찾을 수 있도록
        // 매 프레임 직렬화된 회전으로 되돌리지 않는다. 테이저만 기존 고정을 유지한다.
        if (!_swingInProgress && _weaponKind == StunWeaponKind.Taser)
        {
            transform.localRotation = Quaternion.Euler(_taserHoldEuler);
        }

        transform.localScale = Vector3.one;
    }

    private void TryPickUp()
    {
        if (_player == null)
        {
            return;
        }

        Transform meleeSocket = HeldItemUtility.GetOrCreateMeleeSocket(_player);
        HeldItemUtility.SyncMeleeSocketToCameraMode(_player, meleeSocket);

        HeldItemUtility.DropCurrentlyHeld(_player);

        if (_pickupCollider == null) _pickupCollider = GetComponent<Collider>();
        if (_pickupBody == null) _pickupBody = GetComponent<Rigidbody>();

        _socket = meleeSocket;
        _held = true;
        _swingInProgress = false;
        HeldItemUtility.NotifyPickedUp(this, gameObject);

        if (_pickupBody != null)
        {
            if (!_pickupBody.isKinematic)
            {
                _pickupBody.linearVelocity = Vector3.zero;
                _pickupBody.angularVelocity = Vector3.zero;
            }

            _pickupBody.isKinematic = true;
            _pickupBody.detectCollisions = false;
        }

        if (_pickupCollider != null)
        {
            _pickupCollider.enabled = false;
        }

        Vector3 heldPosition = _weaponKind == StunWeaponKind.Taser ? _taserHoldPosition : _clubHoldPosition;
        Vector3 heldEuler = _weaponKind == StunWeaponKind.Taser ? _taserHoldEuler : _clubHoldEuler;

        transform.SetParent(_socket, false);
        transform.localPosition = heldPosition;
        transform.localRotation = Quaternion.Euler(heldEuler);
        transform.localScale = Vector3.one;
        _restingLocalRotation = transform.localRotation;
    }

    public void Drop()
    {
        ResolveNetworkReplica();
        if (_weaponKind == StunWeaponKind.Club && _networkReplica != null && _networkReplica.IsConfigured)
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
        _swingInProgress = false;
        HeldItemUtility.NotifyDropped(this);
        StopAllCoroutines();
        transform.SetParent(null, true);

        // 예전에는 레이캐스트로 바닥을 찾아 그 위에 얹어 놓고 isKinematic을 켜 두었습니다.
        // 그래서 바주카/권총과 달리 클럽과 테이저만 떨어지지도 굴러가지도 않았습니다.
        // 두 무기와 같은 방식으로 통일합니다 - 플레이어 앞에 놓고 물리에 맡깁니다.
        transform.position = _player.position + _player.forward * 1.1f + Vector3.up * 0.4f;
        transform.rotation = Quaternion.Euler(0f, _player.eulerAngles.y, 0f);
        transform.localScale = Vector3.one;

        if (_pickupCollider == null) _pickupCollider = GetComponent<Collider>();
        if (_pickupBody == null) _pickupBody = GetComponent<Rigidbody>();

        if (_pickupCollider != null) _pickupCollider.enabled = true;
        if (_pickupBody != null)
        {
            _pickupBody.isKinematic = false;
            _pickupBody.detectCollisions = true;

            // 달리면서 놓으면 손에서 놓은 것처럼 플레이어 속도를 이어받습니다.
            Rigidbody playerBody = _player.GetComponent<Rigidbody>();
            _pickupBody.linearVelocity = playerBody != null ? playerBody.linearVelocity : Vector3.zero;
            _pickupBody.angularVelocity = Vector3.zero;
        }

        _socket = null;
    }

    private async void RequestPickup()
    {
        try
        {
            ObjectInteractionResponse response =
                await _networkReplica.RequestPickupAsync(System.TimeSpan.FromSeconds(2));
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][방망이 줍기 응답] result={response.Result.Result} " +
                $"commit={response.Result.CommittedSequence}");
        }
        catch (System.Exception exception)
        {
            LogPrinter.LogError($"[HostObject][방망이 줍기 실패] {exception}");
        }
    }

    private async void RequestDrop()
    {
        try { await _networkReplica.RequestDropAsync(System.TimeSpan.FromSeconds(2)); }
        catch (System.Exception exception) { LogPrinter.LogException(exception); }
    }

    private void OnAuthorityStateApplied(HostObjectStateRecord state)
    {
        if (_weaponKind != StunWeaponKind.Club) return;
        if (_networkReplica.IsHeldByLocalPlayer)
        {
            if (!_held) TryPickUp();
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

    private void Attack()
    {
        float cooldown = _weaponKind == StunWeaponKind.Taser ? _taserCooldown : _clubCooldown;
        _nextAttackTime = Time.time + cooldown;
        PlayerActionGate.NotifyHeldItemFired();

        bool characterAnimationStarted = _player != null
            && _player.GetComponent<IAttackable>() is { } attackable
            && attackable.TryAttack(ItemPrefabId);
        if (!characterAnimationStarted)
        {
            StartCoroutine(SwingAnimation());
        }

        // 네트워크 세션의 피격 판정은 이 로컬 OverlapSphere가 아니라 물리 호스트가
        // 같은 Fire 입력을 소비해 수행합니다. 2708이 오면 아래 확정 연출만 재생합니다.
        if (RequiresAuthorityReplica())
        {
            return;
        }

        Vector3 forward = GetAttackDirection();
        Vector3 attackCenter = _player.position + Vector3.up * 0.45f + forward * (_attackRange * 0.58f);

        Collider[] hits = Physics.OverlapSphere(attackCenter, _hitRadius, ~0, QueryTriggerInteraction.Ignore);

        StunnableActor bestTarget = null;
        float bestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            StunnableActor candidate = hit.GetComponentInParent<StunnableActor>();
            if (candidate == null || candidate.transform == _player)
            {
                continue;
            }

            Vector3 toTarget = candidate.transform.position - _player.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < 0.01f) continue;
            if (Vector3.Dot(forward, toTarget.normalized) < 0.15f) continue;

            float distance = toTarget.sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTarget = candidate;
            }
        }

        if (bestTarget == null)
        {
            return;
        }

        if (_weaponKind == StunWeaponKind.Taser)
        {
            // 전기충격기의 카탈로그 StunImpact 는 100 이라 이 경로에서도 즉시 기절합니다.
            // 값으로 갈리므로 무기마다 코드를 나눌 필요가 없습니다.
            bestTarget.ApplyStunImpact(CatalogStunImpact, CatalogStunSeconds,
                StunnableActor.StunKind.Electric);
            CreateHitFlash(bestTarget.transform.position + Vector3.up * 0.45f, true);
        }
        else
        {
            bestTarget.ApplyStunImpact(CatalogStunImpact, CatalogStunSeconds);
            Rigidbody targetBody = bestTarget.GetComponent<Rigidbody>();
            if (targetBody != null)
            {
                targetBody.AddForce(forward * _clubPushStrength + Vector3.up * 0.25f, ForceMode.VelocityChange);
            }

            CreateHitFlash(bestTarget.transform.position + Vector3.up * 0.45f, false);
        }
    }

    public void PresentConfirmedAttack(Vector3 endPoint, bool hit)
    {
        if (hit) CreateHitFlash(endPoint, _weaponKind == StunWeaponKind.Taser);
    }

    private Vector3 GetAttackDirection()
    {
        Vector3 forward = _player.forward;
        Camera activeCamera = Camera.main;

        if (activeCamera != null)
        {
            forward = activeCamera.transform.forward;
            forward.y = 0f;
        }

        return forward.sqrMagnitude > 0.001f ? forward.normalized : _player.forward;
    }

    private IEnumerator SwingAnimation()
    {
        _swingInProgress = true;
        if (_weaponKind == StunWeaponKind.Club)
        {
            // 플레이 중 조정한 클럽 회전을 공격 애니메이션의 기준 자세로 사용한다.
            _restingLocalRotation = transform.localRotation;
        }

        Quaternion start = _restingLocalRotation;
        Quaternion backswing = start * Quaternion.Euler(-35f, -25f, 0f);
        Quaternion strike = start * Quaternion.Euler(55f, 30f, 0f);
        float halfDuration = _weaponKind == StunWeaponKind.Club ? 0.11f : 0.08f;

        float elapsed = 0f;
        while (elapsed < halfDuration && _held)
        {
            elapsed += Time.deltaTime;
            transform.localRotation = Quaternion.Slerp(backswing, strike, Mathf.Clamp01(elapsed / halfDuration));
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < halfDuration && _held)
        {
            elapsed += Time.deltaTime;
            transform.localRotation = Quaternion.Slerp(strike, start, Mathf.Clamp01(elapsed / halfDuration));
            yield return null;
        }

        if (_held)
        {
            transform.localRotation = start;
        }

        _swingInProgress = false;
    }

    /// <summary>Hovl Studio 히트 이펙트를 Pool에서 대여해 재생합니다(Pool 없으면
    /// 조용히 생략 — 순수 연출용이라 없어도 게임플레이엔 지장 없음).</summary>
    private void CreateHitFlash(Vector3 position, bool electric)
    {
        PooledParticleEffect.Spawn(
            _poolScope, ePrefabId.FX_HOVL_HIT, position, Quaternion.identity, electric ? 1.4f : 1.0f);
    }
}
