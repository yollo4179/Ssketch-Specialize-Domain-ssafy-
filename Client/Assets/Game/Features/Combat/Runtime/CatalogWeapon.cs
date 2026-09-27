using System.Collections;
using System.Collections.Generic;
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
public sealed class CatalogWeapon : MonoBehaviour, IHeldItem, IInteractable, IWeaponCooldown,
    IRangedWeapon, IWeaponAmmo, IHostAttackWeapon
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

    /// <summary>이번 탄창에 남은 발수입니다. 정의를 받을 때 가득 채웁니다.</summary>
    private int _roundsRemaining;

    /// <summary>재장전이 끝나는 시각입니다. 재장전 중이 아니면 과거 값입니다.</summary>
    private float _reloadEndTime;

    /// <summary>정의의 Model 로 만들어 둔 외형입니다. 없으면 프리팹 기본 형상을 씁니다.</summary>
    private GameObject _modelInstance;

    /// <summary>네트워크에 올라간 이 무기의 Object 입니다. 없으면 로컬 전용입니다.</summary>
    private HostAuthorityObjectReplica _networkReplica;

    // --------------------------------------------------------------- 함정
    //
    // 함정은 공격이 아니라 <b>설치·회수</b>로 동작합니다. 좌클릭으로 서 있는 자리에 놓고,
    // 우클릭으로 먼저 놓은 것부터 걷고, 휠로 종류를 바꿉니다. 그래서 아래 Use()·Melee()
    // 경로를 타지 않고 갈라집니다.

    /// <summary>휠로 고른 지금 종류입니다.</summary>
    private eTrapKind _trapKind = eTrapKind.None;

    /// <summary>종류별 정의입니다. 휠 전환이 이 표에서 골라 씁니다.</summary>
    private readonly Dictionary<eTrapKind, WeaponDefinition> _trapDefinitions = new();

    /// <summary>함정 아이템인지입니다.</summary>
    public bool IsTrap => _trapKind != eTrapKind.None;

    /// <summary>
    /// 정의에 Model 이 없어 프리팹의 임시 원기둥(<c>Visual</c>)이 그대로 보이는 상태입니다.
    /// </summary>
    /// <remarks>
    /// 장착 자세의 90도 보정은 이 형상 하나를 위한 것이라, 여기서만 걸어야 합니다.
    /// 함정은 원판을 코드로 만들어 올리므로(<c>BuildDisc</c>) 이 값이 false 입니다.
    /// </remarks>
    private bool UsesPlaceholderShape => _modelInstance == null;

    /// <summary>
    /// 함정 세 종류의 정의를 받습니다. 스포너가 스폰 직후 한 번 부릅니다.
    /// </summary>
    /// <remarks>
    /// 하나의 아이템이 세 종류를 돌려 쓰므로 정의도 셋을 들고 있어야 합니다. 종류마다
    /// 아이템을 따로 만들면 인벤토리에 셋이 잡혀, "우클릭으로 전환"이라는 조작 자체가
    /// 성립하지 않습니다.
    /// </remarks>
    public void ConfigureTraps(WeaponCatalog catalog)
    {
        _trapDefinitions.Clear();
        if (catalog == null) return;

        for (int i = 0; i < catalog.Count; i++)
        {
            WeaponDefinition definition = catalog.Get(i);
            if (definition == null || definition.TrapKind == eTrapKind.None) continue;

            _trapDefinitions[definition.TrapKind] = definition;
        }

        if (_weapon != null && _weapon.TrapKind != eTrapKind.None)
        {
            SelectTrapKind(_weapon.TrapKind);
        }
    }

    /// <summary>종류를 바꿉니다. 들고 있는 정의도 그 종류의 것으로 갈아 끼웁니다.</summary>
    private void SelectTrapKind(eTrapKind kind)
    {
        if (!_trapDefinitions.TryGetValue(kind, out WeaponDefinition definition)) return;

        _trapKind = kind;
        _weapon = definition;
        gameObject.name = "Pickup_" + TrapKindInfo.DisplayName(kind);
        BuildModel();
    }

    /// <summary>
    /// 함정 조작입니다. 설치·회수·전환을 한 곳에서 받습니다.
    /// </summary>
    private void UpdateTrap()
    {
        if (Mouse.current == null) return;

        // 휠 — 종류 전환. 방향은 보지 않고 한 칸씩 돌립니다. 셋뿐이라 방향을 구분해도
        // 얻는 것이 없고, 어느 쪽으로 굴려도 원하는 종류에 두 번 안에 닿습니다.
        float wheel = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f)
        {
            SelectTrapKind(TrapKindInfo.Next(_trapKind));
            return;
        }

        if (!PlayerActionGate.CanAttackWithHeldItem) return;

        // 좌클릭 — 서 있는 자리에 설치
        if (Mouse.current.leftButton.wasPressedThisFrame) InstallTrap();

        // 우클릭 — 먼저 놓은 것부터 회수
        else if (Mouse.current.rightButton.wasPressedThisFrame) RecoverTrap();
    }

    private void InstallTrap()
    {
        if (_player == null) return;
        if (TrapDevice.CountOwned(_trapKind, LocalEntityIdentifier)
            >= TrapKindInfo.Capacity(_trapKind))
        {
            return;
        }

        TrapDevice.Install(_trapKind, _player.position, LocalEntityIdentifier,
            ownedByLocalPlayer: true, ResolveTrapEffectSeconds(), _poolScope);
        PlayerActionGate.NotifyHeldItemFired();
    }

    private void RecoverTrap()
    {
        TrapDevice trap = TrapDevice.FindOldestOwned(_trapKind, LocalEntityIdentifier);
        if (trap != null) Destroy(trap.gameObject);
    }

    /// <summary>
    /// 지금 종류의 효과 지속 시간입니다. 종류마다 카탈로그의 다른 칸을 씁니다.
    /// </summary>
    /// <remarks>
    /// 칸을 새로 만들지 않고 뜻을 겹쳐 씁니다 — 시야 방해는 "시야를 가리는 시간"이라
    /// BlindSeconds 가 그대로 맞고, 속박은 "움직이지 못하는 시간"이라 StunSeconds 가
    /// 맞습니다. TrapKind 가 있어 어느 뜻인지 헷갈릴 일이 없습니다.
    /// </remarks>
    private float ResolveTrapEffectSeconds()
    {
        if (_weapon == null) return 0f;

        return _trapKind switch
        {
            eTrapKind.Vision => _weapon.BlindSeconds,
            eTrapKind.Bind => _weapon.StunSeconds,
            _ => 0f,
        };
    }

    /// <summary>설치한 사람을 가리키는 번호입니다. 접속하지 않았으면 0입니다.</summary>
    private static uint LocalEntityIdentifier =>
        GameInstance.Instance != null && GameInstance.Instance.Services != null
            ? GameInstance.Instance.Services.HostSession.SelfEntityIdentifier : 0u;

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

    /// <summary>
    /// 멀티플레이에서 이 무기를 가리키는 번호입니다. <see cref="ePrefabId.NONE"/>이면
    /// 네트워크에 올리지 않습니다.
    /// </summary>
    /// <remarks>
    /// 프리팹 id(<see cref="ItemPrefabId"/>)와 다릅니다. 공용 픽업을 쓰는 무기는 프리팹
    /// id 가 전부 PICKUP_CATALOG_WEAPON 이라 서로 구분되지 않기 때문입니다.
    /// </remarks>
    public ePrefabId NetworkDefinitionId =>
        _weapon != null ? _weapon.NetworkDefinitionId : ePrefabId.NONE;

    /// <summary>소켓에 붙는 PICKUP 루트의 자세입니다. 모델 자식은 변경하지 않습니다.</summary>
    public bool TryGetHeldRootPose(out Vector3 position, out Quaternion rotation)
    {
        bool hasPose = _weapon != null && _weapon.OverrideHeldRootPose;
        position = hasPose ? _weapon.HeldRootLocalPosition : Vector3.zero;
        rotation = hasPose ? Quaternion.Euler(_weapon.HeldRootLocalEuler) : Quaternion.identity;
        return hasPose;
    }

    private Vector3 GetHeldRootPosition()
    {
        return TryGetHeldRootPose(out Vector3 position, out _)
            ? position
            : new Vector3(0f, 0f, IsRanged ? 0.1f : -0.05f);
    }

    public float InteractionRange => _pickupDistance;

    public string InteractPromptText =>
        "E : " + (_weapon != null ? _weapon.DisplayName : "무기") + " 줍기";

    public bool HoldsInteractorInPlace => false;

    /// <summary>HUD 에 나오는 이름입니다. 함정은 지금 고른 종류 이름을 보여줍니다 —
    /// 세 종류를 돌려 쓰므로 어느 것을 들고 있는지가 이름에 드러나야 합니다.</summary>
    public string WeaponDisplayName => IsTrap
        ? TrapKindInfo.DisplayName(_trapKind)
        : (_weapon != null ? _weapon.DisplayName : "무기");

    public float CooldownDuration => _weapon != null ? _weapon.CooldownSeconds : 0f;

    public float CooldownRemaining => Mathf.Max(0f, _nextUseTime - Time.time);

    // ------------------------------------------------------- 호스트 권위 판정용
    //
    // 호스트는 남의 무기 인스턴스를 들고 있지 않고 <b>정의만</b> 압니다. 그래서
    // HitscanGun/PickupStunWeapon 이 Host* 프로퍼티로 수치를 내주는 것과 같은 방식으로
    // 여기서도 정의 값을 그대로 노출합니다 — 판정 코드가 무기 종류를 몰라도 되게 합니다.

    /// <summary>근접인지입니다. 호스트가 판정 방식을 고르는 데 씁니다.</summary>
    public bool HostIsMelee => _weapon != null && _weapon.Behavior == eWeaponBehavior.Melee;

    public float HostAttackRange => _weapon != null ? _weapon.Range : 0f;

    /// <summary>근접 판정 구의 반지름입니다. 프리팹 값이라 무기별로 같습니다.</summary>
    public float HostHitRadius => _meleeHitRadius;

    public float HostKnockbackSpeed => _weapon != null ? _weapon.KnockbackSpeed : 0f;

    public float HostStunDuration => _weapon != null ? _weapon.StunSeconds : 0f;

    /// <summary>기절 게이지 누적량입니다. 100이면 한 방에 기절합니다.</summary>
    public float HostStunImpact => _weapon != null ? _weapon.StunImpact : 0f;

    // IHostAttackWeapon
    public float HostStunSeconds => HostStunDuration;
    /// <summary>
    /// 범위 피해의 모양입니다. 세기는 <b>이 무기의 값</b>에서 옵니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 로켓의 세기(35)를 그대로 썼습니다. 그래서 물풍선이 그림자 폭탄과 똑같이
    /// 밀고, <b>밀어낼 생각이 없던 섬광탄까지</b> 사람을 날렸습니다.
    ///
    /// BlastForce 를 따로 적지 않았으면 직격 넉백(KnockbackSpeed)과 같은 세기로 맞춥니다.
    /// 그래야 폭심에서 맞은 것이 직격과 비슷하게 느껴지고, 조절할 값도 하나로 끝납니다.
    /// 둘 다 0이면 밀지 않습니다 — 반경은 기절·섬광에만 쓰입니다.
    /// </remarks>
    public BlastProfile HostBlast => _weapon == null || _weapon.BlastRadius <= 0f
        ? BlastProfile.None
        : BlastProfile.Rocket
            .WithRadius(_weapon.BlastRadius)
            .WithForce(ResolveBlastForce(), _weapon.BlastUpwardBoost);

    /// <summary>폭발이 밀어내는 세기입니다. 임펄스라 질량을 곱해 속도와 맞춥니다.</summary>
    private float ResolveBlastForce()
    {
        if (_weapon.BlastForce > 0f) return _weapon.BlastForce;
        return _weapon.KnockbackSpeed * BlastImpulse.PlayerMass;
    }

    /// <summary>근접·히트스캔은 0입니다. 투사체 무기만 비행 시간을 가집니다.</summary>
    public float HostProjectileSpeed => _weapon != null
        && _weapon.Behavior == eWeaponBehavior.Projectile ? _weapon.ProjectileSpeed : 0f;

    /// <summary>게이지 규약입니다(기획서 §4.1).</summary>
    public bool HostUsesStunGauge => true;

    public float HostCooldownSeconds => CooldownDuration;
    /// <summary>
    /// 호스트가 판정 레이를 시작하는 지점입니다.
    /// </summary>
    /// <remarks>
    /// 투사체는 클라이언트가 실제로 쏘는 자리와 같아야 합니다. 호스트만 몸에서 시작하면
    /// 화면의 로켓과 호스트가 계산한 착탄 지점이 어긋나고, 발밑 폭발이 쏜 사람을 날립니다.
    /// 근접·히트스캔은 판정을 카메라에서 하므로 예전처럼 무기 위치를 그대로 씁니다.
    /// </remarks>
    public Vector3 HostMuzzlePosition => _weapon != null
        && _weapon.Behavior == eWeaponBehavior.Projectile
            ? transform.position + transform.forward * MuzzleForwardOffset
            : transform.position;
    public ePrefabId HostNetworkDefinitionId => NetworkDefinitionId;

    /// <summary>
    /// 쏘는 순간 자기 화면에 총구·탄도·투사체를 이미 그리는지입니다.
    /// </summary>
    /// <remarks>
    /// <b>근접만 false 입니다.</b> 원거리는 쏘는 즉시 탄도·투사체가 나가야 하므로 로컬에서
    /// 그리지만, 근접의 명중 연출은 <b>맞았는지</b>를 알아야 그릴 수 있고 그 판단은 호스트만
    /// 합니다.
    ///
    /// 로컬 판정에 기대면 <b>게스트에서만 연출이 빠집니다</b> — 게스트가 그리는 원격
    /// 캐릭터에는 <c>StunnableActor</c>가 붙지 않아(HostAuthorityCharacterSpawner) 근접
    /// 스캔이 대상을 찾지 못하기 때문입니다. 그러면 로컬도 못 그리고, 확정 알림은
    /// "로컬이 이미 그렸다"고 건너뛰어 아무 데서도 안 나옵니다. 실제로 전기 충격기에서
    /// 그 증상이 났습니다.
    ///
    /// 확정 알림의 endPoint 는 근접일 때 <b>맞은 대상의 위치</b>라
    /// (<c>HostAuthorityCombatPresenter.ResolveMelee</c>), 연출 자리도 정확합니다.
    /// </remarks>
    public bool HostDrawsOwnShotLocally =>
        _weapon == null || _weapon.Behavior != eWeaponBehavior.Melee;

    /// <summary>
    /// 남이 쏜 것을 내 화면에 그립니다. 판정은 호스트가 끝냈으므로 연출만 냅니다.
    /// </summary>
    public void HostPresentConfirmedAttack(Vector3 origin, Vector3 endPoint, Vector3 hitNormal,
        bool hasHit)
    {
        if (_weapon == null) return;

        // 호스트가 알려 준 발사 지점과 방향을 그대로 씁니다. 무기 복제본의 현재 위치에서
        // 다시 계산하면, 손 위치가 조금만 달라도 투사체가 다른 각도로 날아갑니다 —
        // 포물선을 그리는 수류탄에서는 그 차이가 착탄점 몇 미터로 벌어져, 사람마다 연막이
        // 다른 자리에 피어오릅니다.
        Vector3 from = origin.sqrMagnitude > 0.0001f ? origin : transform.position;
        Vector3 direction = endPoint - from;
        if (direction.sqrMagnitude > 0.0001f) direction.Normalize();
        else direction = transform.forward;

        PlayMuzzleEffect(from, direction);

        if (_weapon.Behavior == eWeaponBehavior.Hitscan)
        {
            SpawnTracer(from, endPoint);
        }

        // 투사체는 날아가는 모습 자체가 연출입니다. 여기서 띄우지 않으면 남의 화면에는
        // 수류탄이 보이지 않다가 갑자기 연막만 피어오릅니다.
        //
        // 이 탄은 판정을 하지 않습니다(hostJudgesActors). 다만 터질 때 내 화면의 섬광과
        // 연막은 스스로 냅니다 — 그 둘은 호스트가 알려 줄 수 없는, 각자의 화면 일입니다.
        if (_weapon.Behavior == eWeaponBehavior.Projectile)
        {
            SpawnProjectile(from, direction, HolderRoot, hostJudgesActors: true);
            return;
        }

        if (hasHit)
        {
            PlayImpactEffect(endPoint,
                hitNormal.sqrMagnitude > 0.0001f ? hitNormal : -direction);
        }
    }

    // ------------------------------------------------------------------ 탄창
    //
    // 대부분의 무기는 탄창 없이 쿨타임만 씁니다(완전판 §4.1). 그런 무기는 정의의
    // MagazineSize 가 1, ReloadSeconds 가 0 이라 아래 판정이 전부 통과되어 예전과 똑같이
    // 동작합니다. 스턴건처럼 "한 발 쏘고 오래 재장전"이 필요한 무기만 값을 채웁니다.

    /// <summary>
    /// HUD 의 분모입니다. 함정은 <b>설치 가능 개수</b>가 곧 분모입니다.
    /// </summary>
    /// <remarks>
    /// 함정은 쿨타임이 없으므로 게이지가 의미 없습니다. 개수만 "남은 / 전체"로 보이면
    /// 되고, 그 형식은 탄창 표시와 같으므로 IWeaponAmmo 를 그대로 재사용합니다.
    /// </remarks>
    public int MagazineSize => IsTrap
        ? TrapKindInfo.Capacity(_trapKind)
        : (_weapon != null ? Mathf.Max(1, _weapon.MagazineSize) : 1);

    public int RoundsRemaining => IsTrap
        ? Mathf.Max(0, TrapKindInfo.Capacity(_trapKind)
            - TrapDevice.CountOwned(_trapKind, LocalEntityIdentifier))
        : _roundsRemaining;

    /// <summary>함정에는 재장전이 없습니다 — 회수하면 곧바로 다시 놓을 수 있습니다.</summary>
    public bool IsReloading => !IsTrap && Time.time < _reloadEndTime;

    /// <summary>함정은 개수가 1이어도 개수로 보여줍니다. 쿨타임이 없기 때문입니다.</summary>
    public bool ShowsAmmoCount =>
        IsTrap || MagazineSize > 1 || ReloadDuration > 0f;

    public float ReloadDuration => _weapon != null ? _weapon.ReloadSeconds : 0f;

    public float ReloadRemaining => Mathf.Max(0f, _reloadEndTime - Time.time);

    /// <summary>수동 재장전입니다. 재장전이 없는 무기(ReloadSeconds = 0)는 아무 일도
    /// 하지 않습니다 — 그런 무기에 R 을 눌러 탄창이 차면 쿨타임을 건너뛰게 됩니다.</summary>
    public bool TryBeginReload()
    {
        if (_weapon == null || _weapon.ReloadSeconds <= 0f) return false;
        if (IsReloading || _roundsRemaining >= MagazineSize) return false;

        _reloadEndTime = Time.time + _weapon.ReloadSeconds;
        return true;
    }

    /// <summary>
    /// 재장전이 끝났으면 탄창을 채웁니다. 매 프레임 확인합니다 — 코루틴으로 두면 무기를
    /// 내려놓거나 씬이 바뀔 때 중간에 끊겨 탄창이 영영 비어 있습니다.
    /// </summary>
    /// <remarks>
    /// <b>재장전이 없는 무기는 비자마자 채웁니다.</b> 이 게임의 무기는 대부분 탄창 없이
    /// 쿨타임만 있고(완전판 §4.1), 그런 정의는 MagazineSize 1 · ReloadSeconds 0 으로
    /// 들어옵니다. 그런데 한 발을 쓰면 TryBeginReload 가 "재장전 없는 무기"라며 아무 일도
    /// 하지 않고, 여기서도 _reloadEndTime 이 0 이라 돌아가 버려서, <b>한 발 쏘고 영영
    /// 못 쓰는</b> 상태가 됐습니다 — 섬광탄·연막탄·로켓런처가 전부 그랬습니다.
    ///
    /// 다음 발을 막는 것은 그 무기들에서 탄창이 아니라 쿨타임(_nextUseTime)입니다.
    /// </remarks>
    private void RefillIfReloadFinished()
    {
        if (_weapon == null || _roundsRemaining > 0 || IsReloading) return;

        if (_weapon.ReloadSeconds <= 0f)
        {
            _roundsRemaining = MagazineSize;
            return;
        }

        if (_reloadEndTime <= 0f) return;

        _roundsRemaining = MagazineSize;
        _reloadEndTime = 0f;
    }

    /// <summary>스포너가 만든 직후 어떤 무기인지 알려줍니다. 이 호출 전에는 아무것도
    /// 하지 않습니다 — 정의 없이는 사거리도 쿨타임도 없습니다.</summary>
    public void Configure(WeaponDefinition weapon)
    {
        _weapon = weapon;
        gameObject.name = "Pickup_" + (weapon != null ? weapon.DisplayName : "Unknown");

        _roundsRemaining = MagazineSize;
        _reloadEndTime = 0f;
        BuildModel();
    }

    /// <summary>
    /// 정의의 <see cref="WeaponDefinition.Model"/>을 픽업 위에 만듭니다.
    /// </summary>
    /// <remarks>
    /// 무기마다 프리팹을 만들지 않기 위한 자리입니다 — PICKUP_CATALOG_WEAPON 이 20종을
    /// 공유하는 설계와 같은 이유로, 외형도 데이터로 받습니다. 모델이 없으면 프리팹에
    /// 들어 있는 기본 형상을 그대로 두므로 기존 무기는 아무것도 달라지지 않습니다.
    ///
    /// 모델을 지정한 경우에는 기본 형상을 <b>끕니다</b>. 지우지 않는 이유는 그 형상이
    /// 프리팹 소유이고, 모델을 뺐을 때 되살아나야 하기 때문입니다.
    /// </remarks>
    /// <summary>손에 든 모습을 만듭니다. 종류별 색이 손에서도 보입니다.</summary>
    private const float TrapHeldDiameter = 0.34f;

    /// <summary>실린더 기본 높이가 2라 이 값의 두 배가 실제 두께(m)입니다.</summary>
    private const float TrapHeldThickness = 0.012f;

    private void BuildModel()
    {
        if (IsTrap)
        {
            _modelInstance = WeaponModelBuilder.BuildDisc(
                transform, TrapKindInfo.Color(_trapKind),
                TrapHeldDiameter, TrapHeldThickness, _modelInstance);
            return;
        }

        _modelInstance = WeaponModelBuilder.Build(transform, _weapon, _modelInstance);
        _modelIsCodeBuilt = false;
        if (_modelInstance != null || _weapon == null) return;

        // 모델 에셋이 없습니다. 카탈로그가 형상을 지정했으면 코드로 만듭니다 — 그러지
        // 않으면 프리팹의 회색 원기둥이 그대로 남아 무엇을 들었는지 읽히지 않습니다.
        if (_weapon.PlaceholderShape == eWeaponPlaceholderShape.Slab)
        {
            _modelInstance = WeaponModelBuilder.BuildSlab(
                transform, _weapon.PlaceholderColor, _weapon.PlaceholderSize);
            _modelIsCodeBuilt = true;
        }
    }

    /// <summary>지금 올라간 모델을 코드로 만들었습니까. 자세 동기화가 크기를 덮지
    /// 않도록 갈라내는 데 씁니다.</summary>
    private bool _modelIsCodeBuilt;

    /// <summary>
    /// 카탈로그의 배치값을 모델에 다시 입힙니다.
    /// </summary>
    /// <remarks>
    /// 크기·위치·회전은 눈으로 보며 맞추는 값이라, 스폰 때 한 번만 적용하면 플레이 중에
    /// 카탈로그를 고쳐도 반영되지 않아 <b>매번 다시 실행</b>해야 합니다. 매 프레임 세 줄을
    /// 다시 넣어 두면 Inspector 에서 값을 움직이는 즉시 화면에 보입니다.
    /// </remarks>
    private void SyncModelPose()
    {
        if (_modelInstance == null || _weapon == null) return;

        // 함정의 원판은 코드로 조립하면서 크기·자세를 이미 정해 두었습니다. 여기서 정의의
        // ModelScale(1)을 다시 입히면 얇은 원판이 <b>기본 실린더 크기</b>로 부풀어
        // 커다란 원기둥이 됩니다 — Unity 실린더는 기본 높이가 2입니다.
        if (IsTrap) return;

        // 코드로 만든 형상도 같은 이유로 크기를 건드리면 안 됩니다. 다만 자리와 각도는
        // 카탈로그에서 맞출 수 있어야 하므로 그 둘만 다시 넣습니다.
        if (_modelIsCodeBuilt)
        {
            _modelInstance.transform.localPosition = _weapon.ModelLocalPosition;
            _modelInstance.transform.localRotation = Quaternion.Euler(_weapon.ModelLocalEuler);
            return;
        }

        WeaponModelBuilder.ApplyPose(_modelInstance.transform, _weapon);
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

    public void Interact()
    {
        // 접속 중이면 호스트가 소유권을 정합니다. 로컬에서 먼저 집어 들면 호스트의
        // 장비 fence 와 어긋나, 쏠 때마다 "장비 fence 불일치"로 발사가 거부됩니다.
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

    /// <summary>
    /// 호스트가 소유권을 확정한 뒤에야 실제로 손에 듭니다.
    /// </summary>
    /// <remarks>
    /// 이 구독이 없으면 Replica 가 모델을 소켓에 붙여 <b>남의 화면에는 든 것처럼 보이지만</b>,
    /// 무기 자신은 _held 가 false 라 조준도 발사도 HUD 도 동작하지 않습니다. 권총·방망이가
    /// 같은 방식으로 확정을 기다립니다.
    /// </remarks>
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
            LogPrinter.Log(LogTag.HostObject, $"[HostObject][{WeaponDisplayName} 줍기 응답] result={response.Result.Result} " +
                $"commit={response.Result.CommittedSequence}");
        }
        catch (System.Exception exception)
        {
            LogPrinter.LogError($"[HostObject][{WeaponDisplayName} 줍기 실패] {exception}");
        }
    }

    private async void RequestDrop()
    {
        try { await _networkReplica.RequestDropAsync(System.TimeSpan.FromSeconds(2)); }
        catch (System.Exception exception) { LogPrinter.LogException(exception); }
    }

    private void Update()
    {
        // Replica 는 스폰 확정(2401) 뒤에 붙으므로 Interact 전에도 이미 있을 수 있습니다.
        // 매 프레임 확인해 구독을 놓치지 않게 합니다 — 놓치면 호스트가 확정해도 로컬이
        // 손에 들지 못합니다.
        ResolveNetworkReplica();

        if (!_held || _player == null) return;

        SyncSocket();
        SyncModelPose();

        // <b>버리기 입력은 없앴습니다.</b> 버린 아이템은 버린 사람 화면에만 남고 남의
        // 화면에는 안 나왔습니다 — 호스트 권위 오브젝트를 월드로 되돌리는 경로가 없어
        // 로컬 표현만 바닥에 떨어졌기 때문입니다(2026-09-22 결정).
        //
        // <see cref="Drop"/> 자체는 남깁니다. 밤 종료 회수와 기절 강제 해제가 부릅니다.

        RefillIfReloadFinished();

        if (PlayerInputReader.Local?.WasPressedThisFrame("Reload") == true)
        {
            TryBeginReload();
        }

        // 함정은 공격이 아니라 설치·회수입니다. 아래 쿨타임·탄창 판정과 섞으면 조작이
        // 서로 방해합니다.
        if (IsTrap)
        {
            UpdateTrap();
            return;
        }

        bool canUse = Mouse.current != null
            && Mouse.current.leftButton.wasPressedThisFrame
            && Time.time >= _nextUseTime
            && !IsReloading
            && _roundsRemaining > 0
            // 그리기·평가 페이즈 차단, UI 위 클릭, 기절, 조준 여부를 한 곳에서 봅니다.
            // 근접은 조준 없이 바로 휘두르고, 원거리는 조준 중에만 나갑니다 — 그 구분도
            // 게이트 안에 있습니다.
            && PlayerActionGate.CanAttackWithHeldItem;

        if (canUse) Use();
    }

    private void LateUpdate()
    {
        if (!_held || _socket == null) return;

        if (transform.parent != _socket) transform.SetParent(_socket, false);

        transform.localPosition = GetHeldRootPosition();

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
        bool hasHeldPose = TryGetHeldRootPose(out Vector3 heldPosition, out Quaternion heldRotation);
        transform.localPosition = hasHeldPose ? heldPosition : Vector3.zero;

        // 90도 눕히기는 <b>임시 원기둥 전용</b> 보정입니다 — 원기둥 프리미티브의 긴 축이
        // 세로(Y)라 소켓 앞(Z)을 겨누게 돌려 주는 것입니다.
        //
        // 정의에 Model 이 있으면 그 임시 형상은 숨겨지므로(WeaponModelBuilder.Build) 이
        // 보정은 겨눌 대상이 없고, 대신 <b>모델만 90도 눕습니다.</b> 권총을 공용 픽업으로
        // 옮겼을 때 총이 누워서 들린 원인이 이것이었습니다. 원격 화면은 이 경로를 타지
        // 않아 멀쩡해 보였고, 그래서 든 사람에게만 이상하게 보였습니다.
        //
        // 모델이 있으면 자세의 기준은 정의의 ModelLocalEuler 하나입니다. 함정의 원판도
        // 코드로 만든 모델이라 여기 해당합니다(예전 IsTrap 예외를 대신합니다).
        //
        // 임시 형상이라도 <b>근접 무기는 눕히지 않습니다.</b> 눕히기는 총열을 앞으로
        // 겨누게 하려는 것인데, 방망이·곤봉은 손에 세워 쥐는 것이 맞는 자세입니다
        // (전용 프리팹 시절의 클럽도 회전 없이 들었습니다).
        transform.localRotation = hasHeldPose
            ? heldRotation
            : UsesPlaceholderShape && IsRanged
                ? Quaternion.Euler(90f, 0f, 0f)
                : Quaternion.identity;
        transform.localScale = Vector3.one;
        _restingLocalRotation = transform.localRotation;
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

    /// <summary>
    /// 들고 있는 자리를 시점에 맞춰 갱신합니다.
    /// </summary>
    /// <remarks>
    /// 원거리는 <b>손 총구 지점</b>(GunPoint)을 씁니다. 끄면 3인칭에서 소켓이 몸통에
    /// 붙어 총이 가슴 옆 허공에 뜨고, 1인칭은 카메라에 붙어 시선과 함께 기울어집니다 —
    /// 같은 무기가 시점마다 다르게 보입니다.
    ///
    /// 켜면 3인칭은 오른손 뼈에, 1인칭은 카메라에 <b>같은 보정 회전</b>으로 붙어 두 시점의
    /// 방향이 일치합니다. 남의 화면에 보이는 복제본도 원래 이 지점을 쓰고 있었으므로,
    /// 이제 세 경우가 모두 같은 기준을 씁니다.
    /// </remarks>
    private void SyncSocket()
    {
        if (IsRanged) HeldItemUtility.SyncWeaponSocketToCameraMode(_player, _socket, true);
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
    /// <summary>
    /// 바닥에 놓인 상태(<paramref name="active"/> = true)와 손에 든 상태를 전환합니다.
    /// </summary>
    /// <remarks>
    /// 예전에는 <c>isKinematic</c> 을 <b>양쪽 모두 true</b>로 두었습니다. 그래서 카탈로그
    /// 무기(스턴건·연막탄·섬광탄 등)는 내려놓아도 물리를 받지 않고 허공에 멈춰 있었습니다 —
    /// 전용 프리팹(바주카)만 내려놓을 때 false 로 되돌리고 있었습니다.
    ///
    /// 이 프리팹 하나를 <b>20종이 넘는 카탈로그 무기가 공유</b>하므로, 여기서 고치면
    /// 앞으로 추가되는 아이템도 자동으로 물리를 받습니다.
    /// </remarks>
    private void SetPhysicsActive(bool active)
    {
        if (_pickupBody == null) _pickupBody = GetComponent<Rigidbody>();
        if (_pickupCollider == null) _pickupCollider = GetComponent<Collider>();

        if (_pickupBody != null)
        {
            // 손에 들 때는 남은 속도를 지웁니다. 안 지우면 다시 내려놓는 순간 들기 전의
            // 속도로 튀어 나갑니다.
            if (!_pickupBody.isKinematic)
            {
                _pickupBody.linearVelocity = Vector3.zero;
                _pickupBody.angularVelocity = Vector3.zero;
            }

            _pickupBody.isKinematic = !active;
            _pickupBody.detectCollisions = active;
            _pickupBody.useGravity = active;
        }

        if (_pickupCollider != null) _pickupCollider.enabled = active;
    }

    // ------------------------------------------------------------------- 사용

    private void Use()
    {
        _nextUseTime = Time.time + _weapon.CooldownSeconds;
        PlayerActionGate.NotifyHeldItemFired();

        // 마지막 한 발을 쓰면 곧바로 재장전에 들어갑니다. 수동 재장전(R)도 있지만,
        // 탄창이 1 인 무기는 매번 눌러야 해서 조작이 됩니다.
        _roundsRemaining = Mathf.Max(0, _roundsRemaining - 1);
        if (_roundsRemaining == 0) TryBeginReload();

        CharacterModeSelector selector =
            _player != null ? _player.GetComponent<CharacterModeSelector>() : null;
        bool characterAnimationStarted =
            selector != null && selector.TryUsePrimaryAction(ItemPrefabId);

        // 근접무기인데 캐릭터 모션이 안 나갔다면 이유를 남깁니다.
        //
        // <b>조건이 셋이라 화면만 보고는 갈리지 않습니다</b> — 모드 선택기가 준비되지
        // 않았거나(_configured), 손에 든 것이 없거나(IsEquipped), 선택기가 아는 무기와
        // 지금 휘두르는 무기가 다른 경우입니다. 셋 다 "팔은 가만히 있고 방망이만
        // 까딱하는" 같은 화면으로 보입니다(아래 SwingAnimation 대체 연출).
        if (!characterAnimationStarted && _weapon.Behavior == eWeaponBehavior.Melee)
        {
            LogPrinter.LogWarning(
                "[Melee][모션 생략] " + _weapon.DisplayName +
                " selector=" + (selector != null) +
                " equipped=" + HeldItemUtility.IsEquipped +
                " 손에든것=" + HeldItemUtility.ActiveItemPrefabId +
                " 무기id=" + ItemPrefabId +
                " 선택기가아는것=" + (selector != null ? selector.CurrentItemPrefabId.ToString() : "-"));
        }

        Vector3 origin = AimOrigin();
        Vector3 aim = ApplySpread(AimDirection());

        // 이펙트는 조준 원점(카메라 앞)이 아니라 총구에서 터져야 합니다 — 3인칭에서 카메라는
        // 캐릭터 뒤에 있어서, 거기서 터뜨리면 화면 앞쪽 허공에서 불꽃이 납니다.
        Vector3 muzzle = MuzzleWorldPosition(aim);
        PlayMuzzleEffect(muzzle, aim);

        // 발사 반동·화면 흔들림·발사음입니다. 셋 다 기본값이 0이라 값을 넣지 않은 무기는
        // 예전과 똑같이 동작합니다 — 전용 프리팹에만 있던 감각을 카탈로그로 옮기면서도
        // 기존 무기의 손맛을 건드리지 않기 위한 기본값입니다.
        ApplyFireFeedback(origin, aim);

        switch (_weapon.Behavior)
        {
            case eWeaponBehavior.Melee:
                if (!characterAnimationStarted)
                {
                    StartCoroutine(SwingAnimation());
                }

                // 휘두르는 소리는 <b>맞기 전에</b>, 맞았는지와 무관하게 냅니다. 헛스윙에도
                // 나야 "휘둘렀다"가 들리고, 맞는 소리(Melee 안)와 짧은 간격으로 이어져
                // 휘둘러서 맞혔다는 한 동작으로 읽힙니다.
                //
                // 무기가 지정한 소리만 냅니다. behavior 로 걸면 전기 충격기·자물쇠·함정까지
                // 휘두르는 소리를 냅니다 — 그쪽도 Melee 로 분류돼 있습니다.
                if (_weapon.SwingSfx != eSfxId.NONE)
                    CombatAudio.PlayAt(_weapon.SwingSfx, muzzle);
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

        // 맞는 소리는 <b>아래 권위 분기보다 먼저</b> 냅니다.
        //
        // 접속 중이면 기절·넉백·이펙트는 호스트 확정(2707/2708)이 모든 화면에 한 번씩
        // 그리므로 여기서 내지 않지만, <b>소리는 그 경로에 없습니다</b>. 여기서 막으면
        // 때린 사람이 접속 중일 때만 "퍽" 이 사라져, 혼자 할 때와 다르게 들립니다.
        //
        // 이 자리는 <b>때린 사람의 화면</b>입니다. 맞은 사람과 구경꾼에게도 들리게 하려면
        // 확정 알림에 근접 타격 연출이 생겨야 하고, 그때 여기를 옮기면 됩니다.
        if (_weapon.HitSfx != eSfxId.NONE)
        {
            CombatAudio.PlayAt(
                _weapon.HitSfx, best.transform.position + Vector3.up * 0.45f);
        }

        // 권위 세션에서는 기절·넉백을 여기서 걸지 않습니다.
        //
        // 같은 공격을 호스트가 2707/2708 경로로 한 번 더 확정하기 때문입니다. 그대로 두면
        // <b>호스트가 때릴 때만</b> 두 번 쌓입니다 — 호스트에서는 이 로컬 판정의 대상이
        // 곧 권위 액터라서, 게이지가 15 짜리 방망이가 7대가 아니라 4대에 기절했습니다
        // (게스트가 때릴 때는 로컬 대상이 예측 사본이라 증상이 보이지 않습니다).
        //
        // 연출도 여기서 내지 않습니다 — 근접은 HostDrawsOwnShotLocally 가 false 라
        // 확정 알림이 때린 사람 화면까지 그려 줍니다. 여기서 또 그리면 두 번 보입니다.
        if (IsHostJudged) return;

        // 오프라인에서만 여기서 연출까지 냅니다. 접속 중이면 위 주석대로 확정 알림이
        // 모든 화면에 한 번씩 그립니다 — 여기서도 그리면 때린 사람만 두 번 봅니다.
        PlayImpactEffect(best.transform.position + Vector3.up * 0.45f, -flat);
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
        // 쏜 사람 자신과 무기를 빼고 가장 가까운 것을 고릅니다. 단순 Raycast로는 조준
        // 원점이 카메라 앞이라 3인칭에서 자기 몸이나 손에 든 무기가 먼저 걸립니다.
        RaycastHit[] hits = Physics.RaycastAll(origin, aim, _weapon.Range, ~0,
            QueryTriggerInteraction.Ignore);

        RaycastHit? best = null;
        float nearest = float.MaxValue;
        foreach (RaycastHit candidate in hits)
        {
            if (_player != null && candidate.transform.root == _player.root) continue;
            if (candidate.transform.IsChildOf(transform)) continue;
            if (candidate.distance >= nearest) continue;

            nearest = candidate.distance;
            best = candidate;
        }

        Vector3 endPoint = best.HasValue ? best.Value.point : origin + aim * _weapon.Range;
        SpawnTracer(muzzle, endPoint);

        if (!best.HasValue) return;

        RaycastHit hit = best.Value;
        PlayImpactEffect(hit.point, hit.normal);

        // 근접과 같은 이유로, 권위 세션에서는 월드 상태를 여기서 바꾸지 않습니다
        // (기절·넉백·그림 떨어뜨리기). 호스트의 2707/2708 확정이 한 번만 적용합니다.
        if (IsHostJudged) return;

        // 집에 걸린 그림도 총격에 반응해야 합니다(kinematic 해제).
        Painting.KnockLoose(hit.rigidbody);

        StunnableActor target = hit.collider.GetComponentInParent<StunnableActor>();
        if (target != null && (_player == null || !target.transform.IsChildOf(_player)))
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

        // 굵기·지속은 정의가 정합니다. 예전에는 여기 상수로 박혀 있어서, 전용 프리팹
        // 무기를 카탈로그로 옮기면 탄도 두께가 조용히 달라졌습니다.
        float width = _weapon != null ? _weapon.TracerWidth : 0.05f;
        part.duration = _weapon != null ? _weapon.TracerSeconds : 0.06f;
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
        // <b>접속 중이면 무조건 호스트가 판정합니다.</b> IsHostJudged 는 이 무기
        // 오브젝트의 복제본이 <c>Configure</c> 된 뒤에야 true 라, 주운 직후나 밤
        // 지급 직후처럼 스폰 확정이 늦으면 잠깐 false 입니다. 그 사이에 쏘면 로컬
        // 탄이 사람까지 밀어 <b>호스트 확정과 겹쳐 쏜 본인만 두 배로 날아갑니다</b>
        // — "가끔 내가 공중으로 뜬다"의 정체입니다. 세션 단위 판단을 함께 봅니다.
        SpawnProjectile(muzzle, ProjectileLaunchDirection(muzzle, aim), _player,
            IsHostJudged || MatchIdentity.IsNetworked);
    }

    /// <summary>
    /// 투사체 하나를 띄웁니다. 쏜 본인과 남의 화면이 <b>같은 코드</b>를 씁니다.
    /// </summary>
    /// <remarks>
    /// 남의 화면용을 따로 만들면 탄속·사거리·이펙트가 조금씩 달라져, 같은 수류탄인데
    /// 사람마다 다른 자리에서 터지는 것처럼 보입니다.
    /// </remarks>
    /// <param name="holder">
    /// 던진 캐릭터입니다. 자기가 던진 탄에 자기가 맞지 않도록 거르는 데만 씁니다.
    /// </param>
    private void SpawnProjectile(Vector3 origin, Vector3 direction, Transform holder,
        bool hostJudgesActors)
    {
        if (TrySpawnPooledProjectile(origin, direction, holder, hostJudgesActors)) return;

        GameObject projectileObject = new GameObject("Projectile_" + _weapon.DisplayName);
        projectileObject.AddComponent<CatalogWeaponProjectile>()
            .Launch(_weapon, holder, origin, direction, hostJudgesActors);

        // 쏜 본인과 남의 화면이 이 코드를 함께 씁니다 — 여기서 내면 모두에게 같은
        // 자리에서 들립니다.
        WeaponAudio.PlayFlightWhoosh(origin);
    }

    /// <summary>
    /// 정의가 전용 투사체를 지목했으면 그것을 풀에서 빌려 쏩니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 로켓이 여기 해당합니다. <see cref="RocketProjectile"/>은 자기 Pool·연기 트레일·
    /// 폭발 연출을 이미 들고 있어서, 공용 투사체로 갈아끼우면 그 연출을 다시 만들어야
    /// 합니다. 무기를 공용 픽업으로 옮기면서도 투사체는 쓰던 것을 그대로 쓰기 위한
    /// 갈림길입니다.
    /// </para>
    /// <para>
    /// 풀이 없거나(오프라인 샌드박스) 빌린 것이 전용 투사체가 아니면 <c>false</c>를
    /// 돌려 공용 투사체로 물러납니다 — 연출이 없는 것이 아무것도 안 나가는 것보다 낫습니다.
    /// </para>
    /// </remarks>
    private bool TrySpawnPooledProjectile(Vector3 origin, Vector3 direction, Transform holder,
        bool hostJudgesActors)
    {
        if (_weapon.PooledProjectileId == ePrefabId.NONE || _poolScope == null) return false;

        // 등록 여부를 먼저 봅니다. <see cref="PoolScope.Rent"/> 는 등록되지 않은 번호에
        // <b>예외를 던집니다</b>. 그 예외는 Use() 밖으로 빠져나가는데, 총구 불꽃·반동·
        // 발사음은 이미 그 위에서 냈습니다 — 그래서 <b>"쏘는 시늉은 하는데 아무것도
        // 안 나가는"</b> 모습이 됩니다. 로켓만 이 경로를 쓰고 연막탄·섬광탄은 공용
        // 투사체를 써서, 같은 밤 아이템인데 한쪽만 조용히 죽는 원인이 됩니다.
        if (!_poolScope.TryGetPoolInfo(_weapon.PooledProjectileId, out _))
        {
            LogPrinter.LogWarning(
                $"[무기] {_weapon.DisplayName} 의 전용 투사체 Pool({_weapon.PooledProjectileId})이 "
                + "이 클라이언트에 등록돼 있지 않습니다. 공용 투사체로 대신 쏩니다 — "
                + "InGameEntryPoint 가 CombatSliceBootstrap.PrepareSharedCombat 을 불렀는지 확인하십시오.");
            return false;
        }

        PoolableObject pooled = _poolScope.Rent(_weapon.PooledProjectileId);
        if (pooled == null) return false;

        RocketProjectile projectile = pooled.GetComponent<RocketProjectile>();
        if (projectile == null) return false;

        // Rent 는 위치 인자를 받지 않아 월드 원점에서 활성화됩니다. Launch 전에 총구로
        // 옮겨 두지 않으면 원점에서 한 프레임 보였다가 날아갑니다.
        pooled.transform.SetPositionAndRotation(origin, LookAlong(direction));
        projectile.Launch(direction, _weapon.ProjectileSpeed,
            holder != null ? holder.gameObject : null, _poolScope, hostJudgesActors);
        return true;
    }

    /// <summary>
    /// 지금 이 무기를 들고 있는 캐릭터입니다.
    /// </summary>
    /// <remarks>
    /// <c>_player</c>는 <b>내 캐릭터</b>를 가리킵니다 — 이름으로 찾아 담기 때문에, 남이
    /// 들고 있는 무기에서도 나를 가리킵니다. 남의 투사체에 그대로 쓰면 던진 사람의 몸을
    /// 안 거르게 되어 발밑에서 바로 터지고, 대신 내 몸을 통과합니다. 손에 들려 있으면
    /// 부모를 따라 올라가 실제로 든 캐릭터를 찾습니다.
    /// </remarks>
    private Transform HolderRoot => transform.parent != null ? transform.root : _player;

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
    /// <summary>총구가 몸에서 앞으로 나와 있는 거리(m)입니다.</summary>
    /// <remarks>
    /// 투사체는 더 멀리서 출발해야 합니다. 몸에 붙어 출발하면 쏘자마자 자기 주변 지형에
    /// 걸려 발밑에서 터지고, 폭발 반경(로켓 4.5m) 안에 쏜 사람이 들어갑니다. 전용
    /// 프리팹 시절 바주카도 총구를 <b>0.6m</b> 앞에 두고 있었습니다.
    /// </remarks>
    private float MuzzleForwardOffset =>
        _weapon != null && _weapon.Behavior == eWeaponBehavior.Projectile ? 0.6f : 0.35f;

    private Vector3 MuzzleWorldPosition(Vector3 aim)
    {
        return transform.position + aim.normalized * MuzzleForwardOffset;
    }

    /// <summary>
    /// 총구에서 십자선이 가리키는 지점으로 수렴하는 발사 방향입니다.
    /// </summary>
    /// <remarks>
    /// 카메라 전방을 그대로 쓰면 총구가 카메라보다 아래에 있으므로 <b>착탄이 십자선보다
    /// 아래에 생깁니다.</b> 히트스캔은 판정을 카메라에서 하므로 티가 안 나지만, 투사체는
    /// 총구에서 실제로 날아가 그 차이가 그대로 보입니다. 전용 프리팹 시절 바주카가
    /// 쓰던 것과 같은 계산입니다.
    ///
    /// 호스트도 같은 <see cref="WeaponAiming"/> 수렴을 쓰므로, 이 보정이 없으면 화면의
    /// 로켓과 호스트가 계산한 착탄 지점이 서로 다른 곳으로 갑니다.
    /// </remarks>
    private Vector3 ProjectileLaunchDirection(Vector3 muzzle, Vector3 aim)
    {
        Camera camera = Camera.main;
        if (camera == null || _player == null) return aim;

        if (!WeaponAiming.TryResolveAimPoint(camera, _player.gameObject,
                out Vector3 aimPoint, out Vector3 rayDirection))
        {
            return aim;
        }

        return WeaponAiming.ResolveLaunchDirection(muzzle, aimPoint, rayDirection);
    }

    private Vector3 AimDirection()
    {
        Camera camera = Camera.main;
        if (camera != null) return camera.transform.forward;
        return _player.forward;
    }

    /// <summary>
    /// 조준 방향을 정의의 <see cref="WeaponDefinition.SpreadDegrees"/>만큼 흩뜨립니다.
    /// </summary>
    /// <remarks>
    /// 0이면 들어온 방향을 그대로 돌려줍니다 — 기존 카탈로그 무기가 전부 0이라 이 함수가
    /// 끼어들어도 동작이 바뀌지 않습니다. 세 동작(근접·히트스캔·투사체) 앞에서 한 번만
    /// 적용하므로, 새 무기가 늘어도 흩뿌리는 코드가 갈라지지 않습니다.
    /// </remarks>
    private Vector3 ApplySpread(Vector3 aim)
    {
        float spread = _weapon != null ? _weapon.SpreadDegrees : 0f;
        if (spread <= 0f) return aim;

        return (Quaternion.Euler(
            UnityEngine.Random.Range(-spread, spread),
            UnityEngine.Random.Range(-spread, spread),
            0f) * aim).normalized;
    }

    /// <summary>
    /// 쏜 쪽에서 느끼는 반응입니다 — 화면 흔들림, 자체 반동, 발사음.
    /// </summary>
    /// <remarks>
    /// 맞은 쪽에 일어나는 일(<see cref="CatalogWeaponDamage"/>)과 갈라 둡니다. 빗나가도
    /// 이것들은 나야 하고, 반대로 명중 연출은 맞았을 때만 나야 하기 때문입니다.
    /// </remarks>
    private void ApplyFireFeedback(Vector3 origin, Vector3 aim)
    {
        if (_weapon == null) return;

        if (_weapon.CameraShakeStrength > 0f)
        {
            CameraShake.ShakeAt(origin, _weapon.CameraShakeStrength);
        }

        if (_weapon.FireAudioVolume > 0f)
        {
            ExplosionAudio.Play(origin, _weapon.FireAudioVolume, _weapon.FireAudioPitch);
        }

        if (_weapon.SelfRecoil <= 0f || _player == null) return;

        Rigidbody playerBody = _player.GetComponent<Rigidbody>();
        if (playerBody != null)
        {
            playerBody.AddForce(-aim.normalized * _weapon.SelfRecoil, ForceMode.VelocityChange);
        }
    }

    /// <summary>총구 화염입니다. 풀 번호가 있으면 그쪽이 이깁니다.</summary>
    private void PlayMuzzleEffect(Vector3 position, Vector3 direction)
    {
        if (_weapon == null) return;

        if (_weapon.PooledMuzzleEffectId != ePrefabId.NONE)
        {
            PooledParticleEffect.Spawn(_poolScope, _weapon.PooledMuzzleEffectId, position,
                LookAlong(direction), _weapon.PooledMuzzleEffectSeconds);
            return;
        }

        CatalogWeaponFx.Play(_weapon.MuzzleEffect, position, LookAlong(direction));
    }

    /// <summary>
    /// 명중·착탄 이펙트입니다. 풀 번호가 있으면 그쪽이 이깁니다.
    /// </summary>
    /// <remarks>
    /// 서드파티 팩 참조가 <b>끊겨도 조용히 사라지면 안 되는</b> 자리입니다 — 맞았다는
    /// 신호가 사라지면 무기가 고장 난 것처럼 보입니다. 실제로 권총을 카탈로그로 옮겼을 때
    /// 팩이 없는 저장소에서 착탄 이펙트가 통째로 사라졌습니다.
    /// </remarks>
    private void PlayImpactEffect(Vector3 point, Vector3 normal)
    {
        if (_weapon == null) return;

        if (_weapon.PooledImpactEffectId != ePrefabId.NONE)
        {
            // 면에 딱 붙이면 파티클이 벽에 파묻혀 보이지 않습니다.
            Vector3 offset = normal.sqrMagnitude > 0.0001f ? normal.normalized * 0.05f : Vector3.zero;
            PooledParticleEffect.Spawn(_poolScope, _weapon.PooledImpactEffectId, point + offset,
                LookAlong(normal), _weapon.PooledImpactEffectSeconds);
            return;
        }

        CatalogWeaponFx.Play(_weapon.ImpactEffect, point, LookAlong(normal));
    }

    /// <summary>방향이 0이면 <see cref="Quaternion.LookRotation(Vector3)"/>가 경고를 냅니다.</summary>
    private static Quaternion LookAlong(Vector3 direction)
    {
        return direction.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(direction, Vector3.up)
            : Quaternion.identity;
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
