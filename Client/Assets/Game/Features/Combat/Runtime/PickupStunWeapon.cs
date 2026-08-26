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
public sealed class PickupStunWeapon : MonoBehaviour, IHeldItem, IInteractable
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

    public float InteractionRange => _pickupDistance;
    public string InteractPromptText => "E : " + (_weaponKind == StunWeaponKind.Taser ? "테이저" : "클럽") + " 줍기";
    public bool HoldsInteractorInPlace => false;

    /// <summary>CombatSliceBootstrap이 절차적으로 배치한 직후 종류를 지정합니다.</summary>
    public void Configure(StunWeaponKind weaponKind)
    {
        _weaponKind = weaponKind;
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
            !PaintingEasel.AnyPaintingActive &&
            !PlayerInteractor.IsCarryingPainting)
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
        OfflinePlayerController.SuppressBasicAttack = true;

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
        OfflinePlayerController.SuppressBasicAttack = false;
        StopAllCoroutines();
        transform.SetParent(null, true);

        Vector3 dropOrigin = _player.position + _player.forward * 1.1f + Vector3.up * 2f;
        float floorOffset = _weaponKind == StunWeaponKind.Taser ? 0.22f : 0.28f;

        if (Physics.Raycast(dropOrigin, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
        {
            transform.position = hit.point + Vector3.up * floorOffset;
        }
        else
        {
            transform.position = _player.position + _player.forward * 1.1f + Vector3.up * floorOffset;
        }

        transform.rotation = Quaternion.Euler(0f, _player.eulerAngles.y, 0f);
        transform.localScale = Vector3.one;

        if (_pickupCollider == null) _pickupCollider = GetComponent<Collider>();
        if (_pickupBody == null) _pickupBody = GetComponent<Rigidbody>();

        if (_pickupCollider != null) _pickupCollider.enabled = true;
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

        _socket = null;
    }

    private void Attack()
    {
        float cooldown = _weaponKind == StunWeaponKind.Taser ? _taserCooldown : _clubCooldown;
        _nextAttackTime = Time.time + cooldown;
        StartCoroutine(SwingAnimation());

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

    private void CreateHitFlash(Vector3 position, bool electric)
    {
        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flash.name = electric ? "ElectricHitFX" : "ClubHitFX";
        flash.transform.position = position;
        flash.transform.localScale = Vector3.one * (electric ? 0.35f : 0.22f);

        Collider flashCollider = flash.GetComponent<Collider>();
        if (flashCollider != null) Destroy(flashCollider);

        Renderer renderer = flash.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = electric ? new Color(0.1f, 0.9f, 1f) : new Color(1f, 0.55f, 0.1f);
        }

        Light lightSource = flash.AddComponent<Light>();
        lightSource.color = renderer != null ? renderer.material.color : Color.white;
        lightSource.range = 3f;
        lightSource.intensity = 4f;

        Destroy(flash, electric ? 0.28f : 0.16f);
    }
}
