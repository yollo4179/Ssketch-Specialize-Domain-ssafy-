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
    IHostAttackWeapon
{
    [SerializeField] private StunWeaponKind _weaponKind;
    [SerializeField] private float _pickupDistance = 2.3f;
    [SerializeField] private float _attackRange = 2.2f;
    [SerializeField] private float _hitRadius = 0.85f;
    [SerializeField] private float _taserStunDuration = 3f;
    [SerializeField] private float _clubHitStunDuration = 0.1f;
    [SerializeField] private float _taserCooldown = 0.8f;
    [SerializeField] private float _clubCooldown = 0.5f;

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

    public float CooldownDuration =>
        _weaponKind == StunWeaponKind.Taser ? _taserCooldown : _clubCooldown;

    public float CooldownRemaining => Mathf.Max(0f, _nextAttackTime - Time.time);
    public float HostAttackRange => _attackRange;
    public float HostHitRadius => _hitRadius;
    public float HostStunDuration => _weaponKind == StunWeaponKind.Taser
        ? _taserStunDuration : _clubHitStunDuration;
    public float HostPushStrength => _clubPushStrength;

    // IHostAttackWeapon
    public bool HostIsMelee => true;
    public float HostStunSeconds => HostStunDuration;
    public BlastProfile HostBlast => BlastProfile.None;
    public float HostProjectileSpeed => 0f;
    public float HostStunImpact => 100f;

    /// <summary>즉시 기절입니다. 위 HitscanGun 과 같은 이유로 유지합니다.</summary>
    public bool HostUsesStunGauge => false;

    public float HostKnockbackSpeed => _clubPushStrength;
    public float HostCooldownSeconds => CooldownDuration;
    public Vector3 HostMuzzlePosition => transform.position;

    /// <summary>테이저는 아직 네트워크에 올리지 않습니다. 클럽만 올립니다.</summary>
    public ePrefabId HostNetworkDefinitionId =>
        _weaponKind == StunWeaponKind.Club ? ePrefabId.PICKUP_CLUB : ePrefabId.NONE;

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
        Debug.Log($"[HostObject][근접무기 Interact] kind={_weaponKind} replica={_networkReplica != null} " +
            $"configured={_networkReplica != null && _networkReplica.IsConfigured} simulating={RequiresAuthorityReplica()}");
        if (_weaponKind == StunWeaponKind.Club && _networkReplica != null && _networkReplica.IsConfigured)
        {
            RequestPickup();
            return;
        }
        if (_weaponKind == StunWeaponKind.Club && RequiresAuthorityReplica())
        {
            Debug.LogWarning("[HostObject] 방망이 스폰 확정(2401)을 기다리는 중입니다.");
            return;
        }
        TryPickUp();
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

        HeldItemUtility.SyncMeleeSocketToCameraMode(_player, _socket);

        if (PlayerInputReader.Local?.WasPressedThisFrame("DropWeapon") == true)
        {
            Drop();
            return;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            Time.time >= _nextAttackTime &&
            PlayerActionGate.CanUseHeldItem)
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
            Debug.Log($"[HostObject][방망이 줍기 응답] result={response.Result.Result} " +
                $"commit={response.Result.CommittedSequence}");
        }
        catch (System.Exception exception)
        {
            Debug.LogError($"[HostObject][방망이 줍기 실패] {exception}");
        }
    }

    private async void RequestDrop()
    {
        try { await _networkReplica.RequestDropAsync(System.TimeSpan.FromSeconds(2)); }
        catch (System.Exception exception) { Debug.LogException(exception); }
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
            bestTarget.ApplyStun(_taserStunDuration, StunnableActor.StunKind.Electric);
            CreateHitFlash(bestTarget.transform.position + Vector3.up * 0.45f, true);
        }
        else
        {
            bestTarget.ApplyStun(_clubHitStunDuration);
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
