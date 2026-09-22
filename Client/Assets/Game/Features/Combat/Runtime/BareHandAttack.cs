using UnityEngine;

/// <summary>
/// 맨손 기본 공격(CHS-019)의 수치입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>정의는 여기 한 곳</b>입니다. 같은 판정을 호스트(<c>HostAuthorityCombatPresenter</c>)와
/// 오프라인(<c>PlayerBasicAttackState</c>) 두 경로가 쓰는데, 각자 숫자를 들고 있으면
/// "혼자 할 땐 맞는데 접속하면 안 맞는" 증상이 납니다.
/// </para>
/// <para>
/// 곤봉(<see cref="PickupStunWeapon"/>)보다 짧고 좁습니다 — 무기를 주울 이유가 있어야
/// 하므로, 사거리 2.2/반경 0.85인 곤봉에 비해 맨손은 팔 길이만큼만 닿습니다.
/// 누적량은 <see cref="StunGauge.BareHandImpact"/>가 정합니다(10대에 기절).
/// </para>
/// </remarks>
public static class BareHandAttack
{
    /// <summary>팔이 닿는 거리(m)입니다.</summary>
    public const float Range = 1.5f;

    /// <summary>타격 판정 구의 반지름(m)입니다.</summary>
    public const float HitRadius = 0.6f;

    /// <summary>
    /// 다음 타격까지의 간격(초)입니다. 야구방망이와 같습니다.
    /// </summary>
    /// <remarks>
    /// 이 값은 연출이 아니라 <b>회선 부담</b>도 정합니다. 좌클릭 한 번이 입력 패킷 하나가
    /// 되고, 호스트가 거절하면 응답까지 한 번 더 오갑니다. 쿨타임을 짧게 두면 연타 도구로
    /// 한 사람이 회선을 채울 수 있어, 0.4초에서 올렸습니다.
    ///
    /// 클라이언트(PlayerActionGate)와 호스트(ResolveBareHandAttack)가 <b>같은 상수</b>를
    /// 봅니다 — 여기만 고치면 양쪽이 함께 바뀝니다.
    /// </remarks>
    public const float CooldownSeconds = 0.8f;

    /// <summary>맞은 쪽을 밀어내는 세기입니다. 곤봉(2.2)보다 약합니다.</summary>
    /// <remarks>
    /// 이것은 <b>평소</b> 값입니다. 결투장에서는 <see cref="DuelCombatEscalation"/> 이
    /// 시간에 따라 배율을 곱합니다 — 이 값 그대로는 걷기(4m/s)에 상쇄돼 장외가
    /// 성립하지 않기 때문입니다. 자세한 근거는 그쪽 주석에 있습니다.
    /// </remarks>
    public const float PushStrength = 1.2f;

    /// <summary>
    /// 게이지가 가득 찼을 때의 기절 시간(초)입니다. 기획서 §7.3의 상한과 같습니다.
    /// </summary>
    public const float StunSeconds = 3f;

    /// <summary>
    /// 모션 시작부터 타격 판정까지의 지연(초)입니다.
    /// </summary>
    /// <remarks>
    /// 0이면 팔이 나가기도 전에 맞습니다. 애니메이션에 타격 이벤트를 심는 편이 정확하지만,
    /// 클립이 캐릭터마다 달라 이벤트를 다섯 번 심어야 하므로 지금은 고정 지연을 씁니다.
    /// 클립이 확정되면 이벤트로 바꾸고 이 상수를 지우면 됩니다.
    /// </remarks>
    public const float HitDelaySeconds = 0.15f;

    /// <summary>
    /// 맨손 사거리 안에서 가장 가까운 대상을 찾습니다. 오프라인 경로가 씁니다 —
    /// 호스트 경로는 엔티티 id가 필요해 <c>HostAuthorityCombatPresenter.ResolveMelee</c>를
    /// 쓰지만, <b>사거리·반경·각도 규칙은 같습니다</b>.
    /// </summary>
    public static bool TryFindTarget(
        Transform attacker, Vector3 aimDirection, out StunnableActor target)
    {
        target = null;
        if (attacker == null) return false;

        Vector3 flat = Vector3.ProjectOnPlane(aimDirection, Vector3.up).normalized;
        if (flat.sqrMagnitude < 0.001f) flat = attacker.forward;

        Vector3 center = attacker.position + Vector3.up * 0.65f + flat * (Range * 0.58f);
        float best = float.MaxValue;

        foreach (Collider hit in Physics.OverlapSphere(
                     center, HitRadius, ~0, QueryTriggerInteraction.Ignore))
        {
            StunnableActor candidate = hit.GetComponentInParent<StunnableActor>();
            if (candidate == null || candidate.transform.IsChildOf(attacker)) continue;

            Vector3 delta = candidate.transform.position - attacker.position;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.01f) continue;

            // 등 뒤의 대상까지 맞으면 휘두르는 방향이 의미가 없어집니다.
            if (Vector3.Dot(flat, delta.normalized) < 0.15f) continue;

            if (delta.sqrMagnitude >= best) continue;
            best = delta.sqrMagnitude;
            target = candidate;
        }

        return target != null;
    }

    /// <summary>
    /// 맨손 공격이 한 대 맞혔을 때의 처리입니다.
    /// </summary>
    /// <remarks>
    /// 무기와 달리 <b>한 방에 기절시키지 않습니다</b>. <see cref="StunGauge"/>를
    /// <see cref="StunGauge.BareHandImpact"/>만큼 채우고, 가득 찼을 때만 기절합니다
    /// (기획서 §4.1). 그래서 <c>ApplyStun</c>이 아니라 <c>ApplyStunImpact</c>입니다.
    /// </remarks>
    /// <param name="pushScale">
    /// 밀침에 곱할 배율입니다. 평소에는 1이고 결투장에서만
    /// <see cref="DuelCombatEscalation.PushScale"/> 이 시간에 따라 키웁니다.
    /// </param>
    /// <param name="launchSpeed">
    /// <b>이번 타격으로 기절했을 때만</b> 위로 더할 속도(m/s)입니다. 0이면 평소처럼
    /// 제자리에서 기절합니다.
    /// </param>
    /// <returns><b>이번 타격으로</b> 기절했으면 true입니다.</returns>
    public static bool ApplyImpact(
        StunnableActor target, Vector3 pushDirection, PoolScope poolScope,
        float pushScale = 1f, float launchSpeed = 0f)
    {
        if (target == null) return false;

        PushBack(target, pushDirection, pushScale);

        // 타격 이펙트는 여기서 내지 않습니다. 이 메서드는 <b>호스트에서만</b> 돌아가므로
        // 여기서 내면 호스트 화면에만 보입니다. 연출은 2708 확정을 받은 모든 클라이언트가
        // PresentHit 로 한 번씩 냅니다.
        bool stunned = target.ApplyStunImpact(
            StunGauge.BareHandImpact, StunSeconds, StunnableActor.StunKind.Generic);

        if (stunned) Launch(target, launchSpeed);

        return stunned;
    }

    /// <summary>기절시킨 상대를 위로 띄웁니다.</summary>
    /// <remarks>
    /// <para>
    /// <b>수직만 더합니다.</b> 수평은 <see cref="PushBack"/> 이 이미 배율까지 실어
    /// 밀어냈습니다. 여기서 또 옆으로 밀면 같은 타격이 두 번 세는 셈입니다.
    /// </para>
    /// <para>
    /// 임펄스를 직접 주지 않고 <see cref="StunnableActor.ApplyMotorBlast"/> 를 거치는
    /// 이유는 그쪽이 <b>기절 시작을 착지 시점으로 미루기</b> 때문입니다. 그냥 띄우면
    /// 날아가는 동안 기절 시간이 흘러 땅에 닿기도 전에 풀립니다. 착지까지는
    /// <see cref="StunnableActor.IsIncapacitated"/> 로 조작이 막히므로, 피격 경직 없이도
    /// 걸어서 되돌아 나올 수 없습니다 — 결투에서 이 한 방이 결정타가 되는 지점입니다.
    /// </para>
    /// <para>
    /// 모터로 움직이지 않는 대상(더미·소품)은 건너뜁니다. 그쪽은 Rigidbody 라
    /// <see cref="PushBack"/> 의 힘만으로도 이미 뜹니다.
    /// </para>
    /// </remarks>
    private static void Launch(StunnableActor target, float launchSpeed)
    {
        if (launchSpeed <= 0f || !target.UsesMotorKnockback) return;

        target.ApplyMotorBlast(Vector3.up * launchSpeed, StunSeconds);
    }

    /// <summary>
    /// 맞은 쪽을 밀어냅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 대상이 <b>둘 중 무엇으로 움직이는지</b>에 따라 경로가 갈립니다. 플레이어는
    /// <see cref="CharacterMotor"/>로 움직이므로 물리 힘을 줘도 꿈쩍하지 않고,
    /// 더미·소품은 Rigidbody라 모터가 없습니다. <see cref="StunnableActor.UsesMotorKnockback"/>
    /// 이 그 구분을 위해 이미 마련되어 있습니다.
    /// </para>
    /// <para>
    /// Rigidbody 쪽은 야구방망이(<c>CatalogWeaponDamage.ApplyDirect</c>)와 같은 식입니다 —
    /// 살짝 위로 섞어야 바닥 마찰에 먹히지 않고 밀려나는 것이 보입니다.
    /// </para>
    /// </remarks>
    private static void PushBack(
        StunnableActor target, Vector3 pushDirection, float pushScale)
    {
        float strength = PushStrength * Mathf.Max(0f, pushScale);
        if (strength <= 0f) return;

        Vector3 flat = Vector3.ProjectOnPlane(pushDirection, Vector3.up).normalized;
        if (flat.sqrMagnitude < 0.001f) return;

        Vector3 push = flat * strength + Vector3.up * 0.25f;

        if (target.UsesMotorKnockback)
        {
            target.GetComponent<CharacterMotor>().ApplyImpulse(push);
            return;
        }

        Rigidbody body = target.GetComponent<Rigidbody>();
        if (body == null || body.isKinematic) return;

        body.AddForce(push, ForceMode.VelocityChange);
    }

    /// <summary>
    /// 확정된 맨손 타격을 <b>내 화면에</b> 그립니다.
    /// </summary>
    /// <remarks>
    /// 맨손은 무기 오브젝트가 없어 <c>HostAuthorityWeaponObjectController</c>에 등록되지
    /// 않습니다. 그래서 무기가 있는 공격과 달리 <c>PresentWeaponResult</c>가 이 타격을
    /// 찾지 못하고, 확정 처리 쪽(<c>HostAuthorityCombatPresenter.PresentImpact</c>)에서
    /// 직접 불러 줘야 합니다.
    /// </remarks>
    public static void PresentHit(Vector3 targetPosition, PoolScope poolScope)
    {
        PlayHitEffect(targetPosition, poolScope);
    }

    /// <summary>
    /// 타격 이펙트입니다. <b>야구방망이와 같은 것</b>을 씁니다
    /// (<c>PickupStunWeapon.CreateHitFlash</c>).
    /// </summary>
    /// <remarks>
    /// Pool이 없으면 <see cref="PooledParticleEffect.Spawn"/>이 조용히 넘어갑니다 —
    /// 순수 연출이라 없다고 타격이 무효가 되면 안 됩니다.
    /// </remarks>
    private static void PlayHitEffect(Vector3 targetPosition, PoolScope poolScope)
    {
        PooledParticleEffect.Spawn(
            poolScope,
            ePrefabId.FX_HOVL_HIT,
            targetPosition + Vector3.up * 0.65f,
            Quaternion.identity,
            HitEffectLifetimeSeconds);
    }

    /// <summary>타격 이펙트의 수명(초)입니다. 방망이의 기본값과 같습니다.</summary>
    private const float HitEffectLifetimeSeconds = 1f;
}
