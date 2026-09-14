using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 호스트가 확정한 전투 결과를 화면과 조작에 반영합니다.
/// </summary>
/// <remarks>
/// 클라이언트는 <b>맞았는지 스스로 판정하지 않습니다.</b> 발사 입력은 2000의 Fire edge와
/// shotId로만 나가고, 무엇을 맞혔는지는 호스트가 2707로 제출하고 서버가 2708로 확정합니다.
/// 이 컴포넌트가 그 결과를 기존 연출·기절 시스템에 연결합니다.
///
/// <b>내가 쏜 총의 연출은 두 번 재생되면 안 됩니다.</b> 로컬에서 미리 보여 준 것과 호스트가
/// 확정한 것이 같은 발사인지는 <see cref="ConfirmedShot.ShotIdentifier"/>로 판단합니다.
/// 미리 보여 준 shotId는 <see cref="RegisterPredictedShot"/>로 등록해 둡니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class HostAuthorityCombatPresenter : MonoBehaviour
{
    /// <summary>
    /// 예측 발사 기록을 몇 개까지 들고 있을지입니다.
    /// </summary>
    /// <remarks>
    /// 확정은 왕복 시간 안에 돌아옵니다. 상한이 없으면 확정이 오지 않는 발사(유실,
    /// 호스트 거절)의 기록이 계속 쌓입니다.
    /// </remarks>
    private const int MaximumPredictedShots = 16;

    private readonly Queue<uint> _predictedShots = new();
    private readonly HashSet<uint> _predictedShotLookup = new();

    private IWorldEventService _events;
    private IHostAuthoritySession _session;
    private HostAuthorityLocalCharacter _localCharacter;
    private StunnableActor _localStunnable;
    private Func<uint, Transform> _resolveEntity;
    private HostAuthorityWeaponObjectController _weapons;

    private bool _configured;

    /// <summary>확정 발사를 연출한 횟수입니다. 진단용입니다.</summary>
    public int ShotsPresented { get; private set; }

    /// <summary>예측 연출과 겹쳐 건너뛴 확정 발사 수입니다.</summary>
    public int ShotsSkippedAsPredicted { get; private set; }

    /// <summary>적용한 넉백 수입니다.</summary>
    public int MotionEffectsApplied { get; private set; }

    /// <summary>
    /// 조립합니다.
    /// </summary>
    /// <param name="resolveEntity">
    /// EntityId로 그 캐릭터의 Transform을 찾습니다. 원격은 스포너가, 로컬은 자기 자신이
    /// 답합니다. 찾지 못하면 null을 돌려주면 됩니다 — 아직 소환되지 않았거나 이미
    /// 사라진 Entity일 수 있습니다.
    /// </param>
    public void Configure(
        IWorldEventService events,
        IHostAuthoritySession session,
        HostAuthorityLocalCharacter localCharacter,
        StunnableActor localStunnable,
        Func<uint, Transform> resolveEntity,
        HostAuthorityWeaponObjectController weapons)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _localCharacter = localCharacter;
        _localStunnable = localStunnable;
        _resolveEntity = resolveEntity ?? (_ => null);
        _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));

        _events.ShotConfirmed += OnShotConfirmed;
        _events.MotionEffectConfirmed += OnMotionEffectConfirmed;
        _events.StatusEffectChanged += OnStatusEffectChanged;

        _configured = true;
    }

    private void OnDestroy()
    {
        if (_events == null) return;
        _events.ShotConfirmed -= OnShotConfirmed;
        _events.MotionEffectConfirmed -= OnMotionEffectConfirmed;
        _events.StatusEffectChanged -= OnStatusEffectChanged;
    }

    /// <summary>
    /// 로컬에서 미리 연출한 발사를 등록합니다. 같은 shotId의 확정은 다시 연출하지 않습니다.
    /// </summary>
    public void RegisterPredictedShot(uint shotIdentifier)
    {
        if (shotIdentifier == 0u) return;
        if (!_predictedShotLookup.Add(shotIdentifier)) return;

        _predictedShots.Enqueue(shotIdentifier);
        while (_predictedShots.Count > MaximumPredictedShots)
            _predictedShotLookup.Remove(_predictedShots.Dequeue());
    }

    // ------------------------------------------------------------------ 발사

    private void OnShotConfirmed(ConfirmedShot shot)
    {
        if (!_configured) return;
        if (shot.Outcome == HostAttackOutcome.Rejected) return;

        PresentAttackState(shot);
        PresentWeaponResult(shot);
        if (shot.HasHit && shot.HitEntityIdentifier == _session.SelfEntityIdentifier &&
            _weapons.TryGet(shot.WeaponEntityIdentifier, out var localWeapon))
        {
            if (localWeapon.Component is HitscanGun gun)
                _localStunnable?.ApplyStun(gun.HostHitStunDuration);
            else if (localWeapon.Component is PickupStunWeapon melee)
                _localStunnable?.ApplyStun(melee.HostStunDuration);
        }

        // 내가 미리 보여 준 발사라면 연출을 반복하지 않습니다. 다만 <b>맞은 결과</b>는
        // 호스트만 아는 것이므로 그쪽은 계속 처리합니다.
        if (shot.IsLocalActor && _predictedShotLookup.Remove(shot.ShotIdentifier))
        {
            ShotsSkippedAsPredicted++;
            PresentImpact(shot);
            return;
        }

        PresentMuzzleAndTrace(shot);
        PresentImpact(shot);
        ShotsPresented++;
    }

    private void PresentWeaponResult(in ConfirmedShot shot)
    {
        if (!_weapons.TryGet(shot.WeaponEntityIdentifier, out var weapon)) return;
        if (weapon.Component is HitscanGun gun)
        {
            gun.PresentConfirmedAttack(shot.Origin, shot.EndPoint, shot.HitNormal, shot.Outcome);
        }
        else if (weapon.Component is PickupStunWeapon melee)
        {
            melee.PresentConfirmedAttack(shot.EndPoint, shot.HasHit);
        }
    }

    /// <summary>
    /// 다른 참가자의 확정 공격을 해당 캐릭터의 공격 상태로 전달합니다. 내 공격은 입력
    /// 프레임에서 이미 예측 재생했으므로 2708에서 다시 시작하지 않습니다.
    /// </summary>
    private void PresentAttackState(in ConfirmedShot shot)
    {
        if (shot.IsLocalActor) return;

        Transform actor = _resolveEntity(shot.ActorEntityIdentifier);
        if (actor == null) return;

        IAttackable attackable = actor.GetComponent<IAttackable>();
        if (attackable == null ||
            !attackable.TryAttack((ePrefabId)shot.WeaponDefinitionIdentifier))
        {
            Debug.LogWarning($"[HostAttack][애니메이션 생략] actor={shot.ActorEntityIdentifier} " +
                $"weapon={shot.WeaponDefinitionIdentifier}");
        }
    }

    /// <summary>
    /// 남이 쏜 총의 발사 연출입니다.
    /// </summary>
    /// <remarks>
    /// 지금은 확정된 시작점과 접촉점을 이어 그리는 자리만 잡아 둡니다. 실제 이펙트는
    /// 무기 정의(<c>weaponDefinitionId</c>)와 <c>WeaponCatalog</c>의 대응이 정해져야
    /// 붙일 수 있고, 그 대응은 아이템 담당 범위입니다. 임의로 이어 붙이면 무기가 늘
    /// 때마다 어긋납니다.
    /// </remarks>
    private void PresentMuzzleAndTrace(in ConfirmedShot shot)
    {
        if (shot.AttackMode == HostAttackMode.Melee) return;

        Debug.DrawLine(shot.Origin, shot.EndPoint, Color.yellow, 0.1f);
    }

    private void PresentImpact(in ConfirmedShot shot)
    {
        if (!shot.HasHit) return;

        Transform target = _resolveEntity(shot.HitEntityIdentifier);
        if (target == null) return;

        Debug.DrawLine(shot.EndPoint, target.position, Color.red, 0.1f);
    }

    // ------------------------------------------------------------------ 넉백·기절

    /// <summary>
    /// 확정된 넉백을 적용합니다.
    /// </summary>
    /// <remarks>
    /// <b>내 캐릭터와 남의 캐릭터를 다르게 다룹니다.</b> 내 것은 예측 모터에 외력을
    /// 더해 즉시 밀려나게 하고, 남의 것은 아무것도 하지 않습니다 — 원격 캐릭터의 위치는
    /// 다음 스냅샷이 결정하며, 여기서 밀면 스냅샷과 이중으로 적용됩니다.
    ///
    /// 이미 스냅샷에 반영된 effect는 여기까지 오지 않습니다
    /// (<see cref="WorldEventService"/>가 <c>lastEffectId</c>로 거릅니다).
    /// </remarks>
    private void OnMotionEffectConfirmed(ConfirmedMotionEffect effect)
    {
        if (!_configured || !effect.IsLocalTarget) return;

        _localCharacter?.ApplyConfirmedMotionEffect(effect);

        // 기존 기절 시스템에도 알립니다. 조작 차단과 넘어짐 연출이 그쪽에 있습니다.
        if (_localStunnable != null && effect.CausesStun)
            _localStunnable.ApplyMotorBlast(effect.DeltaVelocity, ToSeconds(effect.StunUntilTick));

        MotionEffectsApplied++;
    }

    private void OnStatusEffectChanged(ConfirmedStatusEffect status)
    {
        if (!_configured || !status.IsLocalTarget) return;

        // 지금 이동·공격이 소비하는 상태 효과는 기절뿐입니다. 나머지 definitionId는
        // 다른 담당의 범위이며, 모른다고 세션을 끊지 않고 넘어갑니다.
        if (_localStunnable == null) return;

        if (status.IsActive && status.EndTick != 0)
            _localStunnable.ApplyStun(ToSeconds(status.EndTick));
    }

    /// <summary>
    /// 종료 tick을 지금 기준의 남은 초로 바꿉니다.
    /// </summary>
    /// <remarks>
    /// 기존 기절 시스템이 초 단위로 동작하기 때문입니다. 추정 tick을 쓰므로 정확하지는
    /// 않지만, 호스트가 스냅샷의 <c>stunUntilTick</c>으로 계속 진실을 알려 주므로
    /// 어긋나도 다음 스냅샷에서 맞춰집니다.
    /// </remarks>
    private float ToSeconds(uint untilTick)
    {
        uint now = _session.EstimatedHostTick;
        if (!SequenceComparison.IsNewer(untilTick, now)) return 0f;

        return (untilTick - now) / Mathf.Max((ushort)1, _session.SimulationHz);
    }
}


/// <summary>
/// 물리 호스트에서만 Fire 입력을 판정하고 v4.1 2707 확정 결과를 서버로 보냅니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class HostAuthorityAttackController : MonoBehaviour
{
    /// <summary>총구가 캐릭터에서 이보다 멀면(m², 3m) 무기 복제본이 아직 소켓에
    /// 붙지 않은 것으로 보고 기준점을 몸으로 되돌립니다.</summary>
    private const float MaximumMuzzleOffsetSquared = 9f;

    /// <summary>캐릭터 발밑에서 시선이 나가는 높이(m)입니다. 조준선이 가리키는
    /// 지점을 잡는 기준으로 씁니다.</summary>
    private const float EyeHeight = 1.25f;

    /// <summary>
    /// 상하 조준을 허용합니다. 켜면 공격 pitch를 카메라에서 가져오고, 끄면
    /// 425 초기안대로 평면 yaw만 씁니다.
    ///
    /// 425는 "상하 aim이 필요하면 별도 기획 설정으로 명시한다"고 적었으므로 이름 있는
    /// 상수로 남깁니다. 켜는 근거: 현재 맵은 지형·집 위로 올라갈 수 있어 위아래 조준이
    /// 없으면 위쪽 대상을 전혀 맞힐 수 없습니다. 캐릭터는 위아래로 돌지 않으므로
    /// 모션과 탄도가 어긋나는 것은 알고 감수한 결정입니다.
    /// </summary>
    private const bool AllowVerticalAim = true;

    /// <summary>조준선 수렴 보정이 몸 방향에서 벗어날 수 있는 한계각(도)입니다.
    ///
    /// 이보다 벌어지면 수렴을 포기하고 <b>몸 방향 그대로</b> 쌀니다. 카메라만 돌렸을 때
    /// 탄이 카메라를 따라가지 않게 막는 장치입니다(425 완료 조건 "카메라만 180도 회전").</summary>
    private const float MaximumAimAssistDegrees = 20f;

    /// <summary>시선 원점이 캐릭터에서 이보다 멀면(m², 10m) 믿지 않습니다.
    /// 3인칭 카메라도 몇 m 안이므로, 그보다 멀면 손상된 값입니다.</summary>
    private const float MaximumViewOriginOffsetSquared = 100f;

    private readonly HashSet<ulong> _resolvedShots = new();
    private readonly Dictionary<uint, uint> _cooldownUntilTickByWeapon = new();

    // 맨손은 무기 엔티티가 없어 위 사전의 키(무기 id)를 쓸 수 없습니다. 0으로 넣으면
    // 모든 참가자가 쿨다운 하나를 공유해, 한 명이 치면 나머지가 못 칩니다.
    private readonly Dictionary<uint, uint> _bareHandCooldownUntilTickByActor = new();

    private WorldEventService _events;
    private IHostAuthoritySession _session;
    private HostAuthorityWorldBridge _world;
    private HostAuthorityWeaponObjectController _weapons;

    // 맨손 타격 이펙트를 Pool에서 빌리는 데 씁니다. null이면 이펙트만 생략되고
    // 판정은 그대로 동작합니다.
    private PoolScope _poolScope;
    private bool _configured;

    public void Configure(WorldEventService events, IHostAuthoritySession session,
        HostAuthorityWorldBridge world, HostAuthorityWeaponObjectController weapons,
        PoolScope poolScope = null)
    {
        _poolScope = poolScope;
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _world = world ? world : throw new ArgumentNullException(nameof(world));
        _weapons = weapons ?? throw new ArgumentNullException(nameof(weapons));
        _world.AuthorityInputResolved += OnAuthorityInputResolved;
        _session.WorldChanged += OnWorldChanged;
        _configured = true;
    }

    private void OnDestroy()
    {
        if (_world != null) _world.AuthorityInputResolved -= OnAuthorityInputResolved;
        if (_session != null) _session.WorldChanged -= OnWorldChanged;
    }

    private void OnWorldChanged(HostWorldContext _)
    {
        _resolvedShots.Clear();
        _cooldownUntilTickByWeapon.Clear();
        _bareHandCooldownUntilTickByActor.Clear();
    }

    private async void OnAuthorityInputResolved(
        HostAuthoritativeCharacter actor,
        HostResolvedInput resolved)
    {
        if (!_configured || !_world.IsLocalAuthorityHost || actor == null ||
            actor.IsIncapacitated) return;
        HostInputCommand input = resolved.Command;
        if (!input.FirePressed || input.ShotIdentifier == 0) return;

        ulong shotKey = ((ulong)actor.EntityIdentifier << 32) | input.ShotIdentifier;
        if (!_resolvedShots.Add(shotKey)) return;

        // 장착한 것이 없으면 맨손 공격입니다. 아래 장비 fence는 무기가 있다는 전제라
        // 맨손이 들어오면 늘 불일치 경고를 내고 끝납니다 — 갈라서 먼저 처리합니다.
        if (input.EquippedObjectEntityIdentifier == 0)
        {
            await ResolveBareHandAttack(actor, input);
            return;
        }

        if (!_weapons.TryGetEquipped(actor.EntityIdentifier,
            input.EquippedObjectEntityIdentifier, input.EquipmentRevision, out var weapon))
        {
            Debug.LogWarning($"[HostAttack] 장비 fence 불일치: actor={actor.EntityIdentifier} " +
                $"weapon={input.EquippedObjectEntityIdentifier} revision={input.EquipmentRevision}");
            if (input.EquippedObjectEntityIdentifier != 0 &&
                _weapons.TryGet(input.EquippedObjectEntityIdentifier, out var claimedWeapon))
            {
                Vector3 position = actor.transform.position;
                await SendResult(actor, input, claimedWeapon, _session.EstimatedHostTick,
                    HostAttackOutcome.Rejected, HostObjectResultCode.RevisionMismatch,
                    position, position, Vector3.zero, 0, actor.EntityIdentifier);
            }
            return;
        }

        uint hostTick = _session.EstimatedHostTick;

        // 발사자 클라이언트도 같은 조건을 보고 Fire edge를 십지만, 확정하는 쪽은
        // 호스트이므로 여기서 다시 봅니다. 원거리 무기는 조준 중에만 나가고,
        // 재장전 중이거나 탄이 없으면 어느 무기도 나가지 않습니다.
        //
        // 주의: 재장전·탄약은 무기 컬포넌트의 로컬 상태라 호스트 자신의 무기에서만
        // 정확합니다. 게스트의 재장전까지 호스트가 판단하려면 그 상태가 입력에 실려야 하며,
        // 그건 wire 변경이므로 여기에서는 하지 않습니다.
        if (IsAttackBlocked(weapon.Component, input))
        {
            await SendResult(actor, input, weapon, hostTick, HostAttackOutcome.Rejected,
                HostObjectResultCode.Rejected, actor.transform.position, actor.transform.position,
                Vector3.zero, 0, actor.EntityIdentifier);
            return;
        }

        uint cooldownTicks = ResolveCooldownTicks(weapon.Component);
        if (_cooldownUntilTickByWeapon.TryGetValue(weapon.Replica.EntityIdentifier, out uint until) &&
            SequenceComparison.IsNewer(until, hostTick))
        {
            await SendResult(actor, input, weapon, hostTick, HostAttackOutcome.Rejected,
                HostObjectResultCode.Rejected, actor.transform.position, actor.transform.position,
                Vector3.zero, 0, actor.EntityIdentifier);
            return;
        }
        _cooldownUntilTickByWeapon[weapon.Replica.EntityIdentifier] = hostTick + cooldownTicks;

        Vector3 direction = ResolveAttackDirection(actor, input);
        HostAttackOutcome outcome;
        Vector3 origin;
        Vector3 endPoint;
        Vector3 hitNormal;
        uint targetEntity;

        if (weapon.Component is HitscanGun gun)
        {
            ResolveHitscan(actor, weapon.Replica.transform, gun.HostMuzzlePosition,
                ResolveViewOrigin(actor, input), ResolveViewDirection(input),
                gun.HostAttackRange, direction,
                out outcome, out origin, out endPoint, out hitNormal, out targetEntity);
            if (targetEntity != 0 && _world.TryGetActor(targetEntity, out var target))
                ApplyHostImpact(target, direction, gun.HostKnockbackSpeed, gun.HostHitStunDuration);
        }
        else if (weapon.Component is PickupStunWeapon melee)
        {
            ResolveMelee(actor, weapon.Replica.transform, melee.HostAttackRange,
                melee.HostHitRadius, direction, out outcome, out origin, out endPoint,
                out hitNormal, out targetEntity);
            if (targetEntity != 0 && _world.TryGetActor(targetEntity, out var target))
                ApplyHostImpact(target, direction, melee.HostPushStrength, melee.HostStunDuration);
        }
        else
        {
            return;
        }

        await SendResult(actor, input, weapon, hostTick, outcome,
            HostObjectResultCode.Success, origin, endPoint, hitNormal, targetEntity, 0);
    }

    /// <summary>
    /// 맨손 기본 공격(CHS-019)을 호스트가 확정합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 판정은 곤봉과 <b>같은 <see cref="ResolveMelee"/></b>를 씁니다 — 무기 Transform 자리에
    /// null을 넘기면 됩니다(자기 자신 제외만 남습니다). 수치만
    /// <see cref="BareHandAttack"/>에서 가져옵니다.
    /// </para>
    /// <para>
    /// 무기 엔티티·정의 id는 0으로 보냅니다. 2708을 받는 쪽은 정의 0을 맨손으로 읽어
    /// (<c>CharacterModeSelector.TryAttack</c>) 맨손 모션을 재생합니다.
    /// </para>
    /// <para>
    /// <b>현재 서버가 이 커밋을 거부합니다.</b> <c>HostAuthorityRoomService::AcceptAttackCommit</c>
    /// 이 무기 엔티티를 <c>IsKnownEntityLocked</c>로 검사하는데 0은 항상 false입니다.
    /// 서버가 "무기 없음"을 허용하면 전파까지 이어집니다. 그 전에도 호스트 화면의
    /// 판정·기절은 정상 동작합니다.
    /// </para>
    /// </remarks>
    private async System.Threading.Tasks.Task ResolveBareHandAttack(
        HostAuthoritativeCharacter actor,
        HostInputCommand input)
    {
        uint hostTick = _session.EstimatedHostTick;

        if (_bareHandCooldownUntilTickByActor.TryGetValue(
                actor.EntityIdentifier, out uint until) &&
            SequenceComparison.IsNewer(until, hostTick))
        {
            // 무기와 마찬가지로 거절도 돌려줍니다. 조용히 버리면 연타할 때 공격자에게는
            // 입력이 씹힌 것처럼 보입니다. audience를 공격자로 두어 본인에게만 갑니다.
            Vector3 position = actor.transform.position;
            await SendAttackResult(actor, input, 0, 0, HostAttackMode.Melee, hostTick,
                HostAttackOutcome.Rejected, HostObjectResultCode.Rejected,
                position, position, Vector3.zero, 0, actor.EntityIdentifier);
            return;
        }

        _bareHandCooldownUntilTickByActor[actor.EntityIdentifier] =
            hostTick + SecondsToTicks(BareHandAttack.CooldownSeconds);

        Vector3 direction = ResolveAttackDirection(actor, input);
        ResolveMelee(actor, null, BareHandAttack.Range, BareHandAttack.HitRadius,
            direction, out HostAttackOutcome outcome, out Vector3 origin,
            out Vector3 endPoint, out Vector3 hitNormal, out uint targetEntity);

        if (targetEntity != 0 && _world.TryGetActor(targetEntity, out var target))
        {
            BareHandAttack.ApplyImpact(
                target.GetComponent<StunnableActor>(), direction, _poolScope);
            target.AdvanceStateRevision();
        }

        await SendAttackResult(actor, input, 0, 0, HostAttackMode.Melee, hostTick,
            outcome, HostObjectResultCode.Success, origin, endPoint, hitNormal,
            targetEntity, 0);
    }

    private async System.Threading.Tasks.Task SendResult(
        HostAuthoritativeCharacter actor,
        HostInputCommand input,
        HostAuthorityWeaponObjectController.Registration weapon,
        uint hostTick,
        HostAttackOutcome outcome,
        HostObjectResultCode resultCode,
        Vector3 origin,
        Vector3 endPoint,
        Vector3 hitNormal,
        uint targetEntity,
        uint audienceEntity)
    {
        HostAttackMode mode = weapon.Component is PickupStunWeapon
            ? HostAttackMode.Melee : HostAttackMode.Hitscan;
        await SendAttackResult(actor, input, weapon.Replica.EntityIdentifier,
            weapon.DefinitionIdentifier, mode, hostTick, outcome, resultCode,
            origin, endPoint, hitNormal, targetEntity, audienceEntity);
    }

    /// <summary>
    /// 2707을 보냅니다. 무기가 있는 공격과 맨손 공격이 <b>같은 자리</b>를 씁니다 —
    /// 나눠 두면 한쪽만 필드가 추가되어 조용히 어긋납니다.
    /// </summary>
    private async System.Threading.Tasks.Task SendAttackResult(
        HostAuthoritativeCharacter actor,
        HostInputCommand input,
        uint weaponEntityIdentifier,
        uint weaponDefinitionIdentifier,
        HostAttackMode mode,
        uint hostTick,
        HostAttackOutcome outcome,
        HostObjectResultCode resultCode,
        Vector3 origin,
        Vector3 endPoint,
        Vector3 hitNormal,
        uint targetEntity,
        uint audienceEntity)
    {
        HostAttackResultRecord result = new HostAttackResultRecord(
            actor.EntityIdentifier, input.ShotIdentifier, input.InputTick,
            weaponEntityIdentifier, weaponDefinitionIdentifier,
            mode, outcome, resultCode, targetEntity,
            origin.x, origin.y, origin.z, endPoint.x, endPoint.y, endPoint.z,
            hitNormal.x, hitNormal.y, hitNormal.z, 0, 0, input.ShotIdentifier);
        uint commit = _weapons.NextCommitSequence();
        try
        {
            await _events.SendHostAttackResultAsync(new C2HAttackResultRequest(
                _session.World, commit, hostTick, actor.EntityIdentifier, result, audienceEntity));
            Debug.Log($"[HostAttack][2707 전송] actor={actor.EntityIdentifier} " +
                $"shot={input.ShotIdentifier} target={targetEntity} outcome={outcome} commit={commit}");
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    /// <summary>
    /// 호스트가 이 공격을 막아야 하는지입니다.
    ///
    /// 조준 여부만 봅니다. 그 값은 입력 패킷으로 오므로 발사자가 누구든 호스트가
    /// 확인할 수 있습니다.
    ///
    /// <b>재장전·탄약은 여기서 보지 않습니다.</b> 그건 무기 컬포넌트의 로컬 상태라
    /// 게스트의 것은 호스트에 없고, 호스트 자신의 무기라도 확정은 다음 tick에 일어나서
    /// "마지막 탄을 쓰면서 시작된 재장전"을 그 발사와 구분할 수 없기 때문입니다.
    /// 재장전 차단은 <see cref="PlayerActionGate.CanAttackWithHeldItem"/>이 발사자 쪽에서 맡습니다.
    /// </summary>
    private static bool IsAttackBlocked(Component component, in HostInputCommand input)
    {
        // 원거리 무기는 조준 중에만 나갑니다. 근접은 조준과 무관하게 휘두릅니다.
        return component is IRangedWeapon ranged && ranged.IsRanged && !input.IsAiming;
    }

    private static uint ResolveCooldownTicks(Component component)
    {
        float seconds = component is HitscanGun gun ? gun.CooldownDuration
            : component is PickupStunWeapon melee ? melee.CooldownDuration : 0.2f;
        return SecondsToTicks(seconds);
    }

    /// <summary>초를 호스트 tick 수로 바꿉니다. 무기 쿨다운과 맨손 쿨다운이 같은 식을
    /// 써야 합니다 — 따로 두면 한쪽만 tick 주기가 바뀔 때 조용히 어긋납니다.</summary>
    private static uint SecondsToTicks(float seconds)
    {
        return (uint)Mathf.Max(1, Mathf.CeilToInt(seconds * 60f));
    }

    /// <summary>
    /// 공격 방향입니다. <b>yaw는 권위 모터의 몸 방향</b>, pitch는 카메라에서 가져옵니다.
    ///
    /// 예전에는 yaw도 카메라에서 가져왔는데, 그러면 프리룬처럼 몸을 두고 화면만 돌렸을 때도
    /// 탄이 화면을 따라갑니다. 425는 그것을 금지합니다 — "카메라를 돌리기만 해서는 몸이
    /// 회전한 것으로 간주하지 않는다."
    ///
    /// 조준 중에는 모터가 몸을 조준 yaw로 돌리고 진입 tick에 즉시 정렬하므로, 두 값은
    /// 평상시 거의 같습니다. 달라지는 것은 몸이 아직 돌고 있거나 프리룩으로 고정된
    /// 순간이고, 그때는 몸 쪽이 정답입니다.
    /// </summary>
    private static Vector3 ResolveAttackDirection(
        HostAuthoritativeCharacter actor, in HostInputCommand input)
    {
        float yaw = actor.VisualYaw * Mathf.Deg2Rad;
        float pitch = AllowVerticalAim ? input.AimPitchDegrees * Mathf.Deg2Rad : 0f;
        float horizontal = Mathf.Cos(pitch);
        return new Vector3(Mathf.Sin(yaw) * horizontal, -Mathf.Sin(pitch),
            Mathf.Cos(yaw) * horizontal).normalized;
    }

    /// <summary>조준선이 가리키는 지점을 찾기 위한 카메라 시선 방향입니다.
    /// 공격 방향과 달리 권위 값이 아니며, 총구 오프셋 보정의 목표점을 잡는 데만 씁니다.</summary>
    private static Vector3 ResolveViewDirection(in HostInputCommand input)
    {
        float yaw = input.AimYawDegrees * Mathf.Deg2Rad;
        float pitch = input.AimPitchDegrees * Mathf.Deg2Rad;
        float horizontal = Mathf.Cos(pitch);
        return new Vector3(Mathf.Sin(yaw) * horizontal, -Mathf.Sin(pitch),
            Mathf.Cos(yaw) * horizontal).normalized;
    }

    /// <summary>
    /// 호스트가 사격 한 발을 확정합니다. <paramref name="muzzle"/>가 탄도의 시작점입니다.
    ///
    /// 예전에는 캐릭터 위치에서 1.25m 위를 썼는데, 그러면 총구가 아니라 <b>머리</b>에서
    /// 탄이 나갑니다. 오프라인 <see cref="HitscanGun"/>은 원래 총구에서 쏘므로, 둘을 맞춰
    /// 혼자 할 때와 접속했을 때의 탄도가 같게 합니다.
    /// </summary>
    private static void ResolveHitscan(HostAuthoritativeCharacter actor, Transform weapon,
        Vector3 muzzle, Vector3 viewOrigin, Vector3 viewDirection,
        float range, Vector3 direction,
        out HostAttackOutcome outcome,
        out Vector3 origin,
        out Vector3 endPoint, out Vector3 hitNormal, out uint targetEntity)
    {
        // 무기 복제본이 아직 제자리를 잡지 못했으면 총구가 엉뚱한 곳에 있을 수 있습니다.
        // 그때는 예전 기준점으로 되돌려, 월드 원점에서 탄이 날아오는 일을 막습니다.
        origin = (muzzle - actor.transform.position).sqrMagnitude <= MaximumMuzzleOffsetSquared
            ? muzzle
            : viewOrigin + direction * 0.25f;

        // 총구는 카메라보다 아래에 있습니다. 거기서 시선과 <b>평행하게</b> 쌀다면 두 선이
        // 영영 만나지 않아, 거리와 무관하게 탄착이 조준선보다 늘 아래로 잡힙니다.
        // 그래서 먼저 눈높이 시선으로 조준선이 가리키는 지점을 구하고, 총구에서 그
        // 지점으로 <b>수렴하는</b> 방향을 탄도로 씁니다 — 오프라인 <see cref="WeaponAiming"/>과
        // 같은 보정입니다.
        Vector3 aimPoint =
            TryFirstHit(actor, weapon, viewOrigin, viewDirection, range, out RaycastHit viewHit)
                ? viewHit.point
                : viewOrigin + viewDirection * range;

        // 몸 방향을 기준으로 두고, 그곳에서 MaximumAimAssistDegrees 안에 있을 때만 조준선
        // 지점으로 수렴합니다. 총구가 카메라에서 옆으로 비껴 있어 생기는 오차를
        // 없애면서도, 카메라만 크게 돌렸을 때는 수렴을 포기하고 몸 방향을 따릅니다.
        Vector3 launch = WeaponAiming.ResolveLaunchDirection(
            origin, aimPoint, direction, MaximumAimAssistDegrees);

        endPoint = origin + launch * range;
        hitNormal = Vector3.zero;
        targetEntity = 0;
        outcome = HostAttackOutcome.Miss;
        if (!TryFirstHit(actor, weapon, origin, launch, range, out RaycastHit hit))
        {
            return;
        }

        endPoint = hit.point;
        hitNormal = hit.normal;
        HostAuthoritativeCharacter target =
            hit.collider.GetComponentInParent<HostAuthoritativeCharacter>();
        if (target != null && target.EntityIdentifier != actor.EntityIdentifier)
        {
            outcome = HostAttackOutcome.Entity;
            targetEntity = target.EntityIdentifier;
        }
        else
        {
            outcome = HostAttackOutcome.World;
        }
    }

    /// <summary>
    /// 그 tick에 조준선이 나가던 원점입니다. 발사자가 자기 카메라 위치를 실어 보냅니다.
    ///
    /// 값이 비어 있거나(구 클라이언트) 턴무니하게 멀면 눈높이로 되돌립니다 — 1인칭은
    /// 그 근사로도 오차가 거의 없고, 적어도 월드 원점에서 쌀는 일은 막습니다.
    /// </summary>
    private static Vector3 ResolveViewOrigin(
        HostAuthoritativeCharacter actor, in HostInputCommand input)
    {
        Vector3 offset = input.ViewOriginOffset;
        if (offset.sqrMagnitude <= 0.0001f ||
            offset.sqrMagnitude > MaximumViewOriginOffsetSquared)
        {
            return actor.transform.position + Vector3.up * EyeHeight;
        }

        return actor.transform.position + offset;
    }

    /// <summary>자기 자신과 든 무기를 건너뛰고 가장 가까운 충돌을 찾습니다.</summary>
    private static bool TryFirstHit(HostAuthoritativeCharacter actor, Transform weapon,
        Vector3 from, Vector3 direction, float range, out RaycastHit best)
    {
        best = default;
        RaycastHit[] hits = Physics.RaycastAll(from, direction, range, ~0,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform.IsChildOf(actor.transform) ||
                (weapon != null && hit.transform.IsChildOf(weapon))) continue;
            best = hit;
            return true;
        }

        return false;
    }

    private static void ResolveMelee(HostAuthoritativeCharacter actor, Transform weapon,
        float range, float radius, Vector3 aimDirection, out HostAttackOutcome outcome,
        out Vector3 origin, out Vector3 endPoint, out Vector3 hitNormal, out uint targetEntity)
    {
        Vector3 direction = Vector3.ProjectOnPlane(aimDirection, Vector3.up).normalized;
        if (direction.sqrMagnitude < 0.001f) direction = actor.transform.forward;
        origin = actor.transform.position + Vector3.up * 0.65f;
        Vector3 center = origin + direction * (range * 0.58f);
        endPoint = origin + direction * range;
        hitNormal = -direction;
        targetEntity = 0;
        outcome = HostAttackOutcome.Miss;
        float best = float.MaxValue;
        foreach (Collider hit in Physics.OverlapSphere(center, radius, ~0,
            QueryTriggerInteraction.Ignore))
        {
            if (hit.transform.IsChildOf(actor.transform) ||
                (weapon != null && hit.transform.IsChildOf(weapon))) continue;
            HostAuthoritativeCharacter target = hit.GetComponentInParent<HostAuthoritativeCharacter>();
            if (target == null || target.EntityIdentifier == actor.EntityIdentifier) continue;
            Vector3 delta = target.transform.position - actor.transform.position;
            delta.y = 0;
            if (delta.sqrMagnitude < 0.001f || Vector3.Dot(direction, delta.normalized) < 0.15f)
                continue;
            if (delta.sqrMagnitude >= best) continue;
            best = delta.sqrMagnitude;
            targetEntity = target.EntityIdentifier;
            endPoint = target.transform.position + Vector3.up * 0.65f;
            outcome = HostAttackOutcome.Entity;
        }
    }

    private static void ApplyHostImpact(HostAuthoritativeCharacter target, Vector3 direction,
        float pushStrength, float stunSeconds)
    {
        CharacterMotor motor = target.GetComponent<CharacterMotor>();
        if (motor != null && pushStrength > 0f)
            motor.ApplyImpulse(direction * pushStrength + Vector3.up * 0.25f);
        target.GetComponent<StunnableActor>()?.ApplyStun(stunSeconds);
        target.AdvanceStateRevision();
    }
}
