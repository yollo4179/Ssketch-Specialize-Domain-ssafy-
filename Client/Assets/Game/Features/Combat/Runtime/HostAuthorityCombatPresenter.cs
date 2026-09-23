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
/// 내가 쏜 것은 무기가 이미 로컬에서 그렸으므로 다시 그리지 않습니다(IsLocalActor).
/// <see cref="RegisterPredictedShot"/>는 shotId 단위로 더 정밀하게 거르기 위한 자리인데,
/// 아직 발사 경로에서 shotId를 넘겨 주지 않아 등록되는 것이 없습니다.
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
    private PoolScope _poolScope;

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
        HostAuthorityWeaponObjectController weapons,
        PoolScope poolScope = null)
    {
        // 맨손 타격 이펙트를 빌리는 데 씁니다. 없으면 PooledParticleEffect 가 조용히
        // 넘어가므로, 풀을 주지 않는 샌드박스에서도 그대로 동작합니다.
        _poolScope = poolScope;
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
        if (shot.Outcome == HostAttackOutcome.Rejected)
        {
            // 호스트가 거절한 발사입니다. 쏜 사람 화면에는 이미 로컬 연출이 나간 뒤라,
            // 이 줄이 없으면 <b>연출은 났는데 아무 일도 없는</b> 상태로만 보입니다.
            LogPrinter.LogWarning($"[HostAttack] 거절된 발사 — actor={shot.ActorEntityIdentifier} "
                + $"shot={shot.ShotIdentifier} result={shot.Result} local={shot.IsLocalActor}");
            return;
        }

        PresentAttackState(shot);

        // 기절의 시작과 종료는 Host가 2003에 확정한 stunUntilTick만 사용합니다. 여기서
        // 로컬 무기 설정으로 다시 ApplyStun하면 Host 상태와 서로 다른 타이머가 생깁니다.
        //
        // PresentWeaponResult 는 여기서 부르지 않습니다. 쏜 본인은 무기가 이미 로컬로
        // 그렸으므로, 아래에서 남이 쏜 것만 골라 그립니다 — 여기서 부르면 로켓이 두 발
        // 날아갑니다.

        // 내가 미리 보여 준 발사라면 연출을 반복하지 않습니다. 다만 <b>맞은 결과</b>는
        // 호스트만 아는 것이므로 그쪽은 계속 처리합니다.
        if (shot.IsLocalActor && _predictedShotLookup.Remove(shot.ShotIdentifier))
        {
            ShotsSkippedAsPredicted++;
            PresentImpact(shot);
            return;
        }

        // 무기 전용 연출(예광탄·로켓)입니다. 내가 쏜 것을 다시 그릴지는 <b>무기가</b>
        // 정합니다 — 무기마다 로컬에서 미리 그리는지가 다릅니다
        // (IHostAttackWeapon.HostDrawsOwnShotLocally).
        PresentWeaponResult(shot);

        PresentMuzzleAndTrace(shot);
        PresentImpact(shot);
        ShotsPresented++;
    }

    private void PresentWeaponResult(in ConfirmedShot shot)
    {
        if (!_weapons.TryGet(shot.WeaponEntityIdentifier, out var weapon)) return;

        // 무기 종류를 묻지 않습니다. 무엇을 그릴지는 각 무기가 압니다.
        if (weapon.Component is not IHostAttackWeapon attack) return;

        // 내가 쏜 것을 무기가 이미 그렸다면 두 번 그리지 않습니다. 기다리는 무기라면
        // 여기서 그려야 쏜 사람 화면에도 탄도가 보입니다.
        if (shot.IsLocalActor && attack.HostDrawsOwnShotLocally) return;

        attack.HostPresentConfirmedAttack(
            shot.Origin, shot.EndPoint, shot.HitNormal, shot.HasHit);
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
            LogPrinter.LogWarning($"[HostAttack][애니메이션 생략] actor={shot.ActorEntityIdentifier} " +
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

        // 맨손 타격은 무기 오브젝트가 없어 PresentWeaponResult 가 찾지 못합니다
        // (2708 의 무기 엔티티 자리에 공격자 본인의 엔티티가 실립니다). 그래서 여기서
        // 직접 냅니다 — 예전에는 호스트의 판정 경로에서만 내고 있어 <b>호스트 화면에만</b>
        // 보였습니다.
        if (shot.WeaponDefinitionIdentifier == (uint)ePrefabId.BARE_HAND)
        {
            BareHandAttack.PresentHit(target.position, _poolScope);
        }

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
            LogPrinter.LogWarning($"[HostAttack] 장비 fence 불일치: actor={actor.EntityIdentifier} " +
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
            // 거절 사유를 남깁니다. 지금까지 이 두 갈래는 조용히 Rejected 만 돌려줬고,
            // 쏜 사람 화면에는 <b>로컬로 그린 연출만</b> 남아 "쏘는 시늉은 하는데
            // 아무 일도 안 일어난다"로 보였습니다.
            LogPrinter.LogWarning($"[HostAttack] 조준 중이 아니라 거절 — "
                + $"actor={actor.EntityIdentifier} aiming={input.IsAiming}");
            await SendResult(actor, input, weapon, hostTick, HostAttackOutcome.Rejected,
                HostObjectResultCode.Rejected, actor.transform.position, actor.transform.position,
                Vector3.zero, 0, actor.EntityIdentifier);
            return;
        }

        uint cooldownTicks = ResolveCooldownTicks(weapon.Component);
        if (_cooldownUntilTickByWeapon.TryGetValue(weapon.Replica.EntityIdentifier, out uint until) &&
            SequenceComparison.IsNewer(until, hostTick))
        {
            LogPrinter.LogWarning($"[HostAttack] 쿨타임이라 거절 — "
                + $"actor={actor.EntityIdentifier} until={until} now={hostTick}");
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

        // 무기 종류를 묻지 않습니다. IHostAttackWeapon 이 내주는 수치만 씁니다 —
        // 새 무기는 그 인터페이스만 구현하면 이 코드를 건드리지 않고 멀티에서 동작합니다.
        if (weapon.Component is not IHostAttackWeapon attack)
        {
            return;
        }

        if (attack.HostIsMelee)
        {
            ResolveMelee(actor, weapon.Replica.transform, attack.HostAttackRange,
                attack.HostHitRadius, direction, out outcome, out origin, out endPoint,
                out hitNormal, out targetEntity);
        }
        else
        {
            // 투사체 무기도 명중은 즉시 판정합니다. 날아가는 연출은 각 클라이언트가
            // 2708 을 받아 그리고, 맞고 안 맞고는 호스트가 정합니다.
            ResolveHitscan(actor, weapon.Replica.transform, attack.HostMuzzlePosition,
                ResolveViewOrigin(actor, input), ResolveViewDirection(input),
                attack.HostAttackRange, direction,
                out outcome, out origin, out endPoint, out hitNormal, out targetEntity);
        }

        // 투사체는 날아가는 시간만큼 기다렸다가 피해를 줍니다. 명중 지점은 지금 정해도
        // 되지만, 로켓이 닿기도 전에 상대가 밀려나면 보이는 것과 실제가 어긋납니다.
        float travelSeconds = attack.HostProjectileSpeed > 0f
            ? Vector3.Distance(origin, endPoint) / attack.HostProjectileSpeed
            : 0f;

        if (travelSeconds > 0f)
        {
            StartCoroutine(ApplyImpactAfterTravel(
                travelSeconds, endPoint, direction, targetEntity, attack));
        }
        else
        {
            ApplyResolvedImpact(endPoint, direction, targetEntity, attack);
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
    /// <b>무기 자리에 0을 넣을 수 없습니다.</b> 서버는 2707을 파싱할 때 무기 엔티티와
    /// 무기 정의가 <b>둘 다</b> 0이 아닌지 먼저 봅니다(<c>HostAuthorityHandler</c>의
    /// <c>IsValidAttack</c>). 하나라도 0이면 검증에 닿기도 전에 패킷째로 버려집니다.
    /// </para>
    /// <para>
    /// 그래서 무기 엔티티에는 <b>공격자 본인의 엔티티</b>를, 정의에는
    /// <see cref="ePrefabId.BARE_HAND"/>를 싣습니다. 본인 엔티티를 쓰는 것은 우회가
    /// 아닙니다 — <c>AcceptAttackCommit</c>의 <c>IsKnownEntityLocked</c>가 플레이어
    /// 엔티티를 "아는 엔티티"로 인정하고, 바로 윗줄에서 같은 값이 방 명단에 있는지
    /// 이미 검증하기 때문입니다. 맨손의 무기는 자기 몸이라는 뜻도 됩니다.
    /// </para>
    /// <para>
    /// 2708을 받는 쪽은 정의 번호로 모션을 고릅니다
    /// (<c>CharacterModeSelector.TryAttack</c>). 여기서 싣는 번호와 그쪽이 맨손으로
    /// 읽는 번호가 <b>같아야</b> 합니다 — 어긋나면 남의 화면에서 무기를 든 자세로
    /// 주먹을 휘두릅니다.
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
            await SendAttackResult(actor, input, actor.EntityIdentifier,
                (uint)ePrefabId.BARE_HAND, HostAttackMode.Melee, hostTick,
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
                target.GetComponent<StunnableActor>(), direction, _poolScope,
                DuelCombatEscalation.PushScale, DuelCombatEscalation.LaunchSpeed);
            target.AdvanceStateRevision();
        }

        await SendAttackResult(actor, input, actor.EntityIdentifier,
            (uint)ePrefabId.BARE_HAND, HostAttackMode.Melee, hostTick,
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
        bool isMelee = weapon.Component is IHostAttackWeapon attackWeapon && attackWeapon.HostIsMelee;
        HostAttackMode mode = isMelee ? HostAttackMode.Melee : HostAttackMode.Hitscan;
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
            LogPrinter.Log(LogTag.HostAttack, $"[HostAttack][2707 전송] actor={actor.EntityIdentifier} " +
                $"shot={input.ShotIdentifier} target={targetEntity} outcome={outcome} commit={commit}");
        }
        catch (Exception exception)
        {
            LogPrinter.LogException(exception);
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
        float seconds = component is IHostAttackWeapon attack
            ? attack.HostCooldownSeconds : 0.2f;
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

    /// <summary>연출용으로 날아다니는 탄입니다. 명중 판정을 가로막으면 안 됩니다.</summary>
    private static bool IsProjectile(Collider collider) =>
        collider != null &&
        (collider.GetComponentInParent<RocketProjectile>() != null ||
         collider.GetComponentInParent<CatalogWeaponProjectile>() != null);

    /// <summary>자기 자신과 든 무기, 그리고 날아다니는 탄을 건너뛰고 가장 가까운
    /// 충돌을 찾습니다.</summary>
    /// <remarks>
    /// <b>탄을 건너뛰는 이유.</b> 연출용 투사체는 쏜 사람의 화면에서 <b>총구에</b>
    /// 생기는데, 호스트는 자기 공격을 <b>같은 프레임에</b> 판정합니다. 그래서 호스트가
    /// 쏘면 이 레이가 방금 띄운 자기 로켓의 콜라이더를 맞고, 착탄점이 총구 바로 앞으로
    /// 잡혀 <b>발밑에서 터진 것처럼</b> 처리됐습니다 — 호스트만 로켓을 쏠 때마다 공중으로
    /// 뜨던 원인입니다. 게스트는 입력이 호스트에 닿을 때쯤 탄이 이미 지나가 있어
    /// 증상이 드러나지 않았습니다.
    ///
    /// 탄은 명중 판정의 대상이 아니라 <b>연출</b>입니다. 맞고 안 맞고는 이 레이가
    /// 정하므로, 탄이 그 판정을 가로막아서는 안 됩니다.
    /// </remarks>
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
            if (IsProjectile(hit.collider)) continue;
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

    /// <summary>투사체가 도달한 뒤에 피해를 줍니다.</summary>
    private System.Collections.IEnumerator ApplyImpactAfterTravel(
        float seconds, Vector3 endPoint, Vector3 direction, uint targetEntity,
        IHostAttackWeapon weapon)
    {
        yield return new WaitForSeconds(seconds);
        ApplyResolvedImpact(endPoint, direction, targetEntity, weapon);
    }

    /// <summary>범위 무기면 터진 자리 전부에, 아니면 직격 대상에게만 적용합니다.</summary>
    private void ApplyResolvedImpact(Vector3 endPoint, Vector3 direction, uint targetEntity,
        IHostAttackWeapon weapon)
    {
        if (weapon.HostBlast.HasBlast)
        {
            // 폭발은 터진 자리 기준입니다. 직격 대상이 없어도(빗나가 바닥에 맞아도)
            // 주변 사람은 밀려나야 합니다.
            ApplyHostBlast(ResolveBlastCenter(endPoint, targetEntity), weapon, direction);
            return;
        }

        if (targetEntity != 0 && _world.TryGetActor(targetEntity, out var target))
        {
            ApplyHostAttackImpact(target, direction, weapon);
        }
    }

    /// <summary>
    /// 폭발이 실제로 터질 자리입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 사람을 맞힌 발사라면 그 사람의 <b>지금 위치</b>에서 터집니다. 쏘는 순간의 좌표를
    /// 그대로 쓰면 <b>멀리 쏠수록</b> 비행 시간이 길어져, 그동안 상대가 걸어 나가 반경을
    /// 벗어납니다 — 가까이서는 맞고 멀리서는 넉백도 기절도 없던 이유입니다.
    /// </para>
    /// <para>
    /// 40m 를 22m/s 로 날면 1.8초가 걸립니다. 그 사이에 2.5m/s 로만 움직여도 반경
    /// 4.5m 를 벗어납니다 — 걷기만 해도 빠져나가는 거리입니다.
    /// </para>
    /// <para>
    /// 사람이 아니라 지형을 맞힌 발사는 그 자리에서 그대로 터집니다. 벽은 움직이지
    /// 않으므로 옮길 이유가 없습니다.
    /// </para>
    /// </remarks>
    private Vector3 ResolveBlastCenter(Vector3 endPoint, uint targetEntity)
    {
        if (targetEntity == 0 || !_world.TryGetActor(targetEntity, out var tracked))
        {
            return endPoint;
        }

        Collider body = tracked.GetComponent<Collider>();
        return body != null ? body.bounds.center : tracked.transform.position;
    }

    /// <summary>
    /// 착탄 지점 주변 전부에 타격을 적용합니다.
    /// </summary>
    /// <remarks>
    /// 밀려나는 방향은 무기가 향한 쪽이 아니라 <b>폭심에서 바깥</b>입니다. 그래야 옆에
    /// 있던 사람이 바깥으로 튕겨 나갑니다. 쏜 사람도 범위에 들면 함께 맞습니다 —
    /// 발밑에 쏘면 자기도 날아가는 것이 폭발 무기의 규칙입니다.
    ///
    /// 세기와 방향은 <see cref="BlastImpulse"/>가 정합니다. 쏜 본인의 화면에서는
    /// <see cref="RocketProjectile"/>이 같은 계산으로 로컬 폭발을 내므로, 본인과 남이
    /// 같은 식으로 뜹니다 — 예전에는 여기서 수평으로만 밀어내 남만 안 떴습니다.
    /// </remarks>
    /// <param name="impactDirection">
    /// 탄이 날아간 방향입니다. 직격은 폭심이 맞은 사람의 몸 중심이라 방사 성분이
    /// 수직만 남으므로, 이 방향으로 수평 성분을 따로 더해 뒤로 날아가게 합니다
    /// (<see cref="BlastProfile.ImpactPushRatio"/>).
    /// </param>
    private void ApplyHostBlast(Vector3 center, IHostAttackWeapon weapon,
        Vector3 impactDirection)
    {
        BlastProfile profile = weapon.HostBlast;

        foreach (HostAuthoritativeCharacter candidate in _world.Actors)
        {
            if (candidate == null) continue;

            StunnableActor stunnable = candidate.GetComponent<StunnableActor>();

            // 거리는 발밑이 아니라 몸 중심으로 잽니다. 발밑으로 재면 바로 옆에서 터져도
            // 실제보다 멀게 나와 세기가 깎입니다.
            Collider body = candidate.GetComponent<Collider>();
            Vector3 targetCenter = body != null
                ? body.bounds.center
                : candidate.transform.position + Vector3.up * 0.9f;

            // 남의 캐릭터에는 Rigidbody가 붙지 않습니다. 없으면 1이 아니라 내 캐릭터와
            // 같은 질량으로 칩니다 — 1로 치면 같은 폭발에 남만 세 배 높이 날아갑니다.
            Rigidbody rigid = candidate.GetComponent<Rigidbody>();
            float mass = rigid != null ? rigid.mass : BlastImpulse.PlayerMass;
            if (!BlastImpulse.TryResolveVelocity(profile, center, targetCenter, mass,
                    out Vector3 velocityChange, out float falloff, impactDirection))
            {
                continue;
            }

            bool pushes = velocityChange.sqrMagnitude > 0.0001f;

            // 감쇠에는 이미 바닥이 씌워져 있습니다(BlastProfile.MinimumFalloff). 여기서
            // 또 바닥을 두면 두 번 적용되어, 가장자리 기절이 의도보다 길어집니다.
            float stunSeconds = weapon.HostStunSeconds * falloff;

            if (stunnable != null && (pushes || stunSeconds > 0f))
            {
                // <b>기절은 착지할 때 시작합니다.</b> ApplyMotorBlast 가 넉백과 착지 대기를
                // 함께 걸어 줍니다. 예전에는 여기서 모터를 직접 밀고 ApplyStun 을 따로
                // 불러서, 날아가는 동안 기절 시간이 흘러 <b>공중에서 풀렸습니다</b>.
                //
                // 게이지(ApplyStunImpact)를 쓰지 않는 것도 의도입니다. 폭발은 게이지가
                // 가득 차야 걸리는 방식과 맞지 않습니다 — 감쇠된 게이지는 100에 닿지
                // 못해 아무도 기절하지 않습니다. 로컬 로켓(RocketProjectile)도 같은
                // 경로를 씁니다.
                stunnable.ApplyMotorBlast(velocityChange, stunSeconds);
            }
            else if (pushes)
            {
                // 판정기가 없는 대상(소품 등)은 밀기만 합니다.
                CharacterMotor motor = candidate.GetComponent<CharacterMotor>();
                motor?.ApplyImpulse(velocityChange);
            }

            candidate.AdvanceStateRevision();
        }
    }

    /// <summary>
    /// 확정된 타격을 적용합니다. 무기 종류가 아니라 <b>수치</b>로만 갈립니다.
    /// </summary>
    /// <remarks>
    /// 기절 방식이 무기마다 다른 것은 사실이지만, 그 차이를 타입이 아니라
    /// <see cref="IHostAttackWeapon.HostUsesStunGauge"/>라는 값으로 표현합니다. 타입으로
    /// 물으면 무기가 늘 때마다 여기에 갈래가 다시 생깁니다.
    /// </remarks>
    private static void ApplyHostAttackImpact(HostAuthoritativeCharacter target,
        Vector3 direction, IHostAttackWeapon weapon)
    {
        CharacterMotor motor = target.GetComponent<CharacterMotor>();
        if (motor != null && weapon.HostKnockbackSpeed > 0f)
        {
            motor.ApplyImpulse(direction * weapon.HostKnockbackSpeed + Vector3.up * 0.25f);
        }

        if (weapon.HostStunSeconds > 0f)
        {
            StunnableActor stunnable = target.GetComponent<StunnableActor>();
            if (weapon.HostUsesStunGauge)
                stunnable?.ApplyStunImpact(weapon.HostStunImpact, weapon.HostStunSeconds);
            else
                stunnable?.ApplyStun(weapon.HostStunSeconds);
        }

        target.AdvanceStateRevision();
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
