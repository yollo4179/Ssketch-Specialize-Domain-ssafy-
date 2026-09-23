using UnityEngine;

/// <summary>
/// 폭발 넉백의 <b>모양</b>입니다. 반경·세기뿐 아니라 "어디서 밀어내는가"까지 담습니다.
/// </summary>
/// <remarks>
/// <para>
/// 폭심을 대상보다 <see cref="UpwardOffset"/>만큼 아래에 두는 것이 핵심입니다. 그래야
/// 발밑에서 터진 폭발이 대상을 <b>위로</b> 띄웁니다. 폭심을 그대로 쓰면 방향이 거의
/// 수평이 되어, 맞은 사람이 뜨지 않고 바닥을 미끄러지듯 밀려납니다.
/// </para>
/// <para>
/// <see cref="UpwardBoost"/>는 그렇게 얻은 수직 성분을 한 번 더 키웁니다. 이 프로젝트의
/// 중력은 -20으로 무거워서, 계산된 수직 속도를 그대로 주면 0.7m 정도 뜨다 말아 역시
/// "수평으로만 밀린다"고 느껴집니다.
/// </para>
/// </remarks>
[System.Serializable]
public struct BlastProfile
{
    [Tooltip("이 거리 안의 대상이 폭발에 휘말립니다(m). 0이면 범위 피해가 없습니다.")]
    [Min(0f)] public float Radius;

    [Tooltip("폭심에서의 임펄스 세기입니다. 대상 질량으로 나눠 속도 변화가 됩니다.")]
    [Min(0f)] public float Force;

    [Tooltip("거리에 따라 세기가 줄어드는 정도입니다. 클수록 가장자리가 급격히 약해집니다.")]
    [Min(0.1f)] public float FalloffPower;

    [Tooltip("폭심을 대상보다 이만큼 아래로 내려 잡습니다(m). 클수록 위로 뜹니다.")]
    [Min(0f)] public float UpwardOffset;

    [Tooltip("계산된 수직 성분에 곱하는 배율입니다. 1이면 계산값 그대로입니다.")]
    [Min(0f)] public float UpwardBoost;

    [Tooltip("반경 가장자리에서도 남겨 두는 세기의 비율입니다. 0이면 가장자리에서 0까지 "
        + "떨어지고, 1이면 반경 안이 전부 같은 세기가 됩니다.")]
    [Range(0f, 1f)] public float MinimumFalloff;

    [Tooltip("투사체가 날아온 방향으로 한 번 더 밀어내는 세기입니다. Force 에 대한 "
        + "비율이라 무기별로 세기를 바꿔도 함께 따라갑니다. 0이면 폭심에서 바깥으로 "
        + "미는 방사 성분만 씁니다.")]
    [Range(0f, 2f)] public float ImpactPushRatio;

    /// <summary>
    /// 착탄 지점 <b>주변</b>을 보는 무기인지입니다.
    /// </summary>
    /// <remarks>
    /// 세기(<see cref="Force"/>)는 보지 않습니다. 밀어내지 않지만 범위는 있는 무기가
    /// 있습니다 — 섬광탄과 함정이 그렇습니다. 세기까지 조건에 넣으면 그런 무기가 직격
    /// 판정으로 떨어져, 옆에 서 있던 사람이 아무 영향도 받지 않습니다.
    /// </remarks>
    public readonly bool HasBlast => Radius > 0f;

    /// <summary>범위 피해가 없습니다(권총·방망이 등 직격 무기).</summary>
    public static BlastProfile None => default;

    /// <summary>
    /// 로켓 폭발의 기본 모양입니다. <c>PF_Rocket</c>의 <see cref="RocketProjectile"/>에
    /// 맞춰 둔 값이라, 쏜 본인(로컬 폭발)과 남(호스트 판정)이 같게 느껴집니다.
    /// </summary>
    /// <summary>
    /// 반경 가장자리에서도 남겨 두는 기본 비율입니다.
    /// </summary>
    /// <remarks>
    /// 0 으로 두면 <c>(1 - d/r)^1.35</c> 곡선이 가장자리에서 급격히 죽습니다. 반경 4.5m
    /// 기준 2m 만 떨어져도 45%, 3m 에서 23% 로 떨어져 <b>발밑에 정확히 맞혀야 하는
    /// 무기</b>가 됩니다. 반경 안이면 "휘말렸다"고 느껴져야 범위 무기입니다.
    /// </remarks>
    public const float DefaultMinimumFalloff = 0.55f;

    /// <summary>
    /// 투사체 진행 방향으로 미는 기본 비율입니다.
    /// </summary>
    /// <remarks>
    /// <b>직격은 방사 성분이 수직밖에 남지 않습니다.</b> 폭심을 맞은 사람의 몸 중심에
    /// 두므로(<c>ResolveBlastCenter</c>) 폭심에서 대상으로 가는 벡터가 <see cref="UpwardOffset"/>
    /// 만큼의 <b>위쪽 성분 하나</b>가 되어, 가만히 선 상대가 제자리에서 솟구치기만 했습니다.
    /// 날아온 방향으로 미는 성분을 따로 더해 "앞에서 맞으면 뒤로 날아간다"를 만듭니다.
    ///
    /// <b>1 은 방사 성분과 같은 크기</b>라는 뜻입니다. 수직은 <see cref="UpwardBoost"/>
    /// 로 한 번 더 곱해지므로(로켓 기준 2배), 1 이어도 여전히 수직이 더 셉니다 —
    /// 0.55 로는 수직의 1/4 밖에 안 돼 "위로만 뜬다"로 느껴졌습니다. 수평이 수직과
    /// 맞먹게 하려면 UpwardBoost 와 같은 값을 주면 됩니다.
    /// </remarks>
    public const float DefaultImpactPushRatio = 1f;

    public static BlastProfile Rocket => new BlastProfile
    {
        Radius = 4.5f,
        Force = 35f,
        FalloffPower = 1.35f,
        UpwardOffset = 0.8f,
        UpwardBoost = 2f,
        MinimumFalloff = DefaultMinimumFalloff,
        ImpactPushRatio = DefaultImpactPushRatio,
    };

    /// <summary>반경만 바꾼 사본입니다. 모양은 그대로 두고 범위만 무기별로 조정합니다.</summary>
    public readonly BlastProfile WithRadius(float radius)
    {
        BlastProfile copy = this;
        copy.Radius = radius;
        return copy;
    }

    /// <summary>
    /// 세기와 수직 배율을 <b>그대로</b> 바꾼 사본입니다.
    /// </summary>
    /// <remarks>
    /// 0 을 넘기면 0 이 됩니다(= 밀지 않음). 예전에는 0 일 때 기본값을 유지했는데, 그
    /// 탓에 <b>KnockbackSpeed 가 0 인 섬광탄이 로켓과 같은 세기로</b> 사람을 날려
    /// 버렸습니다. 부르는 쪽이 무엇을 넣을지 정하게 두는 편이 안전합니다.
    /// </remarks>
    public readonly BlastProfile WithForce(float force, float upwardBoost)
    {
        BlastProfile copy = this;
        copy.Force = force;
        copy.UpwardBoost = upwardBoost > 0f ? upwardBoost : UpwardBoost;
        return copy;
    }
}

/// <summary>
/// 폭발이 대상을 어느 쪽으로 얼마나 밀어내는지 계산합니다.
/// </summary>
/// <remarks>
/// 이 계산이 <b>한 곳에만</b> 있어야 하는 이유가 있습니다. 로켓런처는 쏜 본인의 화면에서는
/// <see cref="RocketProjectile"/>이 로컬로 터뜨리고, 남에게는 호스트가 판정해 적용합니다.
/// 두 경로가 각자 계산하면 같은 폭발인데 본인만 뜨고 남은 미끄러지는 식으로 갈라집니다 —
/// 실제로 그렇게 갈라져 있었습니다.
/// </remarks>
public static class BlastImpulse
{
    /// <summary>
    /// 폭발 임펄스를 속도로 바꿀 때 나누는 플레이어 질량입니다.
    /// </summary>
    /// <remarks>
    /// 내 캐릭터에는 <c>InGameEntryPoint.EnsurePlayerStunnable</c>이 이 값을 가진 Rigidbody를
    /// 붙여 주지만, 호스트가 들고 있는 <b>남의 캐릭터에는 그 과정이 없습니다</b>. 그래서
    /// 질량을 못 찾으면 1로 계산되어 남만 세 배 세게 날아갔습니다. 못 찾을 때 쓸 값을
    /// 여기 하나로 두고, 붙이는 쪽도 이 값을 씁니다.
    /// </remarks>
    public const float PlayerMass = 3f;

    /// <summary>
    /// 밀려나는 방향과 거리 감쇠를 구합니다. 범위 밖이면 <c>false</c>입니다.
    /// </summary>
    public static bool TryResolveDirection(in BlastProfile profile, Vector3 center,
        Vector3 targetCenter, out Vector3 direction, out float falloff)
    {
        direction = Vector3.up;
        falloff = 0f;

        if (profile.Radius <= 0f) return false;

        // 반경 검사를 <b>바닥을 씌우기 전에</b> 합니다. 순서를 바꾸면 반경 밖에서도
        // 바닥값이 남아, 폭발이 사거리 없이 모두에게 닿습니다.
        float distance = Vector3.Distance(targetCenter, center);
        if (distance >= profile.Radius) return false;

        float curve = Mathf.Pow(
            1f - distance / profile.Radius,
            Mathf.Max(0.1f, profile.FalloffPower));

        // 가장자리에서도 이만큼은 남깁니다. 넉백과 기절이 <b>같은 값</b>을 쓰므로,
        // 세기와 기절 시간이 따로 놀지 않습니다.
        falloff = Mathf.Lerp(Mathf.Clamp01(profile.MinimumFalloff), 1f, curve);
        if (falloff <= 0f) return false;

        // 폭심을 대상보다 아래로 내려 잡아, 발밑 폭발이 위로 띄우게 합니다.
        Vector3 origin = center - Vector3.up * profile.UpwardOffset;
        Vector3 fromOrigin = targetCenter - origin;
        direction = fromOrigin.sqrMagnitude > 0.000001f ? fromOrigin.normalized : Vector3.up;
        return true;
    }

    /// <summary>
    /// <see cref="CharacterMotor"/>로 움직이는 대상(플레이어)에게 줄 속도 변화를 구합니다.
    /// </summary>
    /// <param name="impactDirection">
    /// 투사체가 날아온 방향입니다(진행 방향). <see cref="BlastProfile.ImpactPushRatio"/>
    /// 가 0보다 클 때만 씁니다. 비워 두면 방사 성분만 적용합니다 — 지뢰처럼 날아온
    /// 방향이 없는 폭발이 그렇습니다.
    /// </param>
    public static bool TryResolveVelocity(in BlastProfile profile, Vector3 center,
        Vector3 targetCenter, float mass, out Vector3 velocityChange, out float falloff,
        Vector3 impactDirection = default)
    {
        velocityChange = Vector3.zero;

        if (!TryResolveDirection(profile, center, targetCenter, out Vector3 direction, out falloff))
        {
            return false;
        }

        float safeMass = Mathf.Max(0.01f, mass);

        // 세기가 0이면 0 벡터가 나옵니다. 그래도 true 입니다 — 범위 안에 있다는 사실은
        // 기절처럼 밀어내기와 무관한 효과가 써야 하기 때문입니다.
        velocityChange = direction * (profile.Force * falloff / safeMass);
        velocityChange.y *= profile.UpwardBoost;

        // 날아온 방향으로 한 번 더 밉니다. 수평만 씁니다 — 위아래는 위에서 이미
        // UpwardOffset·UpwardBoost 가 정했고, 여기서 또 더하면 내리꽂는 사격이
        // 상대를 땅에 박아 넣습니다.
        if (profile.ImpactPushRatio > 0f)
        {
            Vector3 flat = Vector3.ProjectOnPlane(impactDirection, Vector3.up);
            if (flat.sqrMagnitude > 0.000001f)
            {
                velocityChange += flat.normalized *
                    (profile.Force * profile.ImpactPushRatio * falloff / safeMass);
            }
        }

        return true;
    }
}
