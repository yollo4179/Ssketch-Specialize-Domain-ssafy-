using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 호스트가 확정한 전투 결과를 화면과 조작에 반영합니다.
/// </summary>
/// <remarks>
/// 클라이언트는 <b>맞았는지 스스로 판정하지 않습니다.</b> 발사 입력은 3101의 Fire edge와
/// shotId로만 나가고, 무엇을 맞혔고 얼마나 밀려나는지는 호스트가 7014로 확정해 줍니다.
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
        Func<uint, Transform> resolveEntity)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _localCharacter = localCharacter;
        _localStunnable = localStunnable;
        _resolveEntity = resolveEntity ?? (_ => null);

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
