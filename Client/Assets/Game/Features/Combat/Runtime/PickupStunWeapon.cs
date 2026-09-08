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
public sealed class PickupStunWeapon : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown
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
    [SerializeField] private Vector3 _clubHoldPosition = new Vector3(0f, 0f, -0.04f);
    [SerializeField] private Vector3 _clubHoldEuler = new Vector3(-8f, 0f, -5f);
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

    public ePrefabId ItemPrefabId => _weaponKind == StunWeaponKind.Club
        ? ePrefabId.PICKUP_CLUB
        : ePrefabId.PICKUP_TASER;

    public string WeaponDisplayName => _weaponKind == StunWeaponKind.Taser ? "전기 충격기" : "야구방망이";

    public float CooldownDuration =>
        _weaponKind == StunWeaponKind.Taser ? _taserCooldown : _clubCooldown;

    public float CooldownRemaining => Mathf.Max(0f, _nextAttackTime - Time.time);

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

    public bool CanInteract(Vector3 interactorPosition) => !_held;

    public void Interact() => TryPickUp();

    private void Update()
    {
        if (_player == null || !_held)
        {
            return;
        }

        HeldItemUtility.SyncMeleeSocketToCameraMode(_player, _socket);

        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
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

        if (!_swingInProgress)
        {
            transform.localRotation = Quaternion.Euler(
                _weaponKind == StunWeaponKind.Taser ? _taserHoldEuler : _clubHoldEuler);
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

    private void Attack()
    {
        float cooldown = _weaponKind == StunWeaponKind.Taser ? _taserCooldown : _clubCooldown;
        _nextAttackTime = Time.time + cooldown;

        bool characterAnimationStarted = _player != null
            && _player.GetComponent<CharacterModeSelector>() is { } modeSelector
            && modeSelector.TryUsePrimaryAction(ItemPrefabId);
        if (!characterAnimationStarted)
        {
            StartCoroutine(SwingAnimation());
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
