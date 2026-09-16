using UnityEngine;

/// <summary>
/// 내 캐릭터가 함정을 밟았는지 살피고, 밟았으면 효과를 냅니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>밟은 사람의 클라이언트가 자기 몫을 판정합니다.</b> 암전과 속박은 화면과 입력에만
/// 걸리는 일이라 권위가 필요하지 않고, 함정 자리는 자기 클라이언트가 이미 알고 있습니다
/// — 섬광탄(<see cref="FlashBlast"/>)에서 쓴 분담과 같습니다.
/// </para>
/// <para>
/// 폭발만 다릅니다. 넉백과 기절은 여러 사람의 위치를 바꾸므로 호스트가 정해야 하고,
/// 그래서 여기서는 <see cref="BlastImpulse"/>로 <b>내 몫만</b> 적용합니다. 접속 상태에서
/// 남까지 밀어내는 일은 호스트 판정이 붙을 때 이어집니다.
/// </para>
/// <para>
/// 설치한 본인도 밟으면 걸립니다. 다만 설치 직후 1초는
/// <see cref="TrapDevice.IsArmed"/>가 막아 줍니다 — 자기 발밑에 놓고 그대로 걸리면
/// 아이템을 쓸 수가 없습니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class TrapTriggerWatcher : MonoBehaviour
{
    /// <summary>폭발 함정의 폭발 모양입니다. 로켓보다 넓고 세게 잡습니다.</summary>
    private static BlastProfile ExplosiveProfile => BlastProfile.Rocket
        .WithRadius(TrapDevice.ExplosiveRadius)
        .WithForce(48f, 2.4f);

    private StunnableActor _stunnable;
    private TrapDarknessEffect _darkness;

    private void Awake()
    {
        _stunnable = GetComponent<StunnableActor>();
        _darkness = GetComponent<TrapDarknessEffect>();
    }

    private void Update()
    {
        // 발끝이 아니라 몸 중심으로 봅니다. 원판 반경이 0.9m 라 발 위치로 재면 판 가장자리를
        // 스치고 지나갈 때 판정이 들쭉날쭉합니다.
        Vector3 here = transform.position;

        // 뒤에서부터 돕니다. 발동한 함정은 목록에서 빠지므로 앞에서부터 돌면 건너뜁니다.
        for (int i = TrapDevice.All.Count - 1; i >= 0; i--)
        {
            TrapDevice trap = TrapDevice.All[i];
            if (trap == null || !trap.IsArmed) continue;
            if (!trap.Covers(here)) continue;

            Trigger(trap);
        }
    }

    private void Trigger(TrapDevice trap)
    {
        switch (trap.Kind)
        {
            case eTrapKind.Vision:
                _darkness?.Apply(trap.EffectSeconds);
                break;

            case eTrapKind.Bind:
                PlayerActionGate.ApplyMovementBind(trap.EffectSeconds);
                break;

            case eTrapKind.Explosive:
                ApplyExplosion(trap.transform.position);
                break;
        }

        // 연출을 먼저 냅니다. Consume 이 오브젝트를 파괴하므로, 뒤에 두면 위치를 잃습니다.
        trap.PlayTriggerEffect();
        trap.Consume();
    }

    /// <summary>
    /// 폭발에 휘말립니다. 로켓런처와 <b>같은 계산</b>을 씁니다.
    /// </summary>
    /// <remarks>
    /// 기절은 착지 후에 시작합니다(<see cref="StunnableActor.ApplyMotorBlast"/>). 날아가는
    /// 도중에 시간이 흐르면 땅에 닿기 전에 풀려, 밀려나는 동안 조작이 돌아옵니다.
    /// </remarks>
    private void ApplyExplosion(Vector3 center)
    {
        if (_stunnable == null) return;

        Collider body = GetComponent<Collider>();
        Vector3 targetCenter = body != null ? body.bounds.center : transform.position;

        Rigidbody rigid = GetComponent<Rigidbody>();
        float mass = rigid != null ? rigid.mass : BlastImpulse.PlayerMass;

        if (!BlastImpulse.TryResolveVelocity(ExplosiveProfile, center, targetCenter, mass,
                out Vector3 velocityChange, out float falloff))
        {
            return;
        }

        _stunnable.ApplyMotorBlast(velocityChange, StunSeconds * falloff);
    }

    /// <summary>폭발 함정의 기절 시간(초)입니다. 로켓런처(1.5)보다 깁니다.</summary>
    private const float StunSeconds = 2f;
}
