using UnityEngine;

/// <summary>
/// 무기 정의의 기절·넉백을 실제 대상에게 적용합니다.
///
/// 근접·사격·투사체 셋이 <b>맞은 뒤에 하는 일</b>은 같습니다. 세 곳에 같은 코드를 두면
/// 기획서 §7.3(최대 기절 3초) 같은 규칙을 고칠 때 한 곳을 빠뜨리게 되므로 여기로 모읍니다.
/// </summary>
public static class CatalogWeaponDamage
{
    /// <summary>넉백을 "밀려나는 게 보이는" 것으로 칠 최소 속도(m/s)입니다. 이보다 약하면
    /// 몸을 물리에 넘기지 않고 기절만 겁니다 — 살짝 흔들리자고 조작을 뺏으면 손해입니다.</summary>
    private const float TumbleThreshold = 1.5f;

    /// <summary>
    /// 대상 하나에게 적용합니다. 근접·히트스캔이 씁니다.
    ///
    /// 순서가 중요합니다. <see cref="StunnableActor.ApplyStun"/>은 수평 속도를 35%로 깎고,
    /// AI는 기절 중에 속도를 0으로 당깁니다. 그래서 <b>기절을 먼저 걸고 넉백을 나중에</b>
    /// 줘야 밀려나는 게 남습니다 — 반대로 하면 넉백이 같은 프레임에 지워져서, 맞아도
    /// 아무 반응이 없는 것처럼 보였습니다.
    ///
    /// 넉백이 셀 때는 <see cref="StunnableActor.RegisterBlastImpact"/>로 몸을 물리에
    /// 넘깁니다. 그래야 AI가 매 스텝 속도를 덮어쓰지 않고, 회전 제약도 풀려 실제로 굴러갑니다.
    /// </summary>
    public static void ApplyDirect(WeaponDefinition weapon, StunnableActor target, Vector3 pushDirection)
    {
        if (weapon == null || target == null)
        {
            return;
        }

        // 기절은 한 방에 걸리는 것이 아니라 게이지가 가득 찰 때 걸립니다
        // (기획서 §4.1). StunImpact가 100인 아이템만 예전처럼 즉시 기절시킵니다.
        //
        // StunSeconds가 0인 아이템은 게이지를 올리지 않습니다 — 연막탄·섬광탄처럼
        // 기절과 무관한 순수 방해 아이템이 여기 해당합니다(기획서 §7.1의
        // "방해용 아이템을 골랐다면 기절은 손발로").
        if (weapon.StunSeconds > 0f)
        {
            target.ApplyStunImpact(
                weapon.StunImpact, weapon.StunSeconds, StunKindFor(weapon));
        }

        // ITM-014 섬광은 여기서 걸지 않습니다. 눈이 부신 것은 <b>맞은 몸</b>이 아니라
        // 보고 있던 <b>화면</b>에서 일어나는 일이라, 대상마다 거는 대신 각 클라이언트가
        // 자기 화면에 대해 한 번 계산합니다 — FlashBlast 를 보세요.
        //
        // 예전에는 이 자리에 같은 블록이 두 번 있어 섬광 시간이 두 배로 걸렸습니다.

        if (weapon.KnockbackSpeed <= 0f)
        {
            return;
        }

        Rigidbody body = target.GetComponent<Rigidbody>();
        if (body == null || body.isKinematic)
        {
            return;
        }

        // 중력을 받는 대상만 물리에 넘깁니다. 블라스트 추적은 <b>착지</b>로 끝나는데,
        // 하늘을 나는 고래는 영영 착지하지 않아 10초 타임아웃까지 AI가 멈춰 버립니다.
        // 나는 것은 기절과 넉백 속도만 받고 스스로 자세를 회복합니다.
        if (weapon.KnockbackSpeed >= TumbleThreshold && body.useGravity)
        {
            target.RegisterBlastImpact();
        }

        // 살짝 위로 섞어야 바닥 마찰에 먹히지 않고 밀려나는 게 보입니다.
        Vector3 push = pushDirection.normalized * weapon.KnockbackSpeed + Vector3.up * 0.25f;
        body.AddForce(push, ForceMode.VelocityChange);
    }

    /// <summary>
    /// 착탄 지점 주변 전체에 적용합니다. 투사체가 씁니다.
    /// </summary>
    /// <param name="hostJudgesActors">
    /// 사람에게 주는 기절·넉백을 호스트가 판정하면 <c>true</c>입니다. 이때도 연막과
    /// 섬광은 그대로 냅니다 — 그 둘은 <b>보이는 것</b>이라 각 화면이 스스로 정합니다.
    /// </param>
    public static void ApplyBlast(WeaponDefinition weapon, Vector3 center, Transform owner,
        bool hostJudgesActors = false)
    {
        if (weapon == null)
        {
            return;
        }

        // 연막은 폭발 반경과 무관합니다 — 연막탄은 사람을 밀지 않으므로 BlastRadius가
        // 0일 수 있고, 그 경우에도 연막은 피어야 합니다. 아래 조기 반환보다 먼저 둡니다.
        if (weapon.SmokeSeconds > 0f && weapon.SmokeRadius > 0f)
        {
            SmokeCloud.Spawn(center, weapon.SmokeRadius, weapon.SmokeSeconds, weapon.SmokeEffect);

            // 연막은 "퍽" 하고 터진 뒤 가스가 새어 나옵니다. 두 소리를 같은 자리에서
            // 함께 내면 한 덩어리로 들립니다 — 터짐은 짧고 또렷하게, 가스는 그 뒤로
            // 길게 깔립니다.
            CombatAudio.PlayAt(eSfxId.WEAPON_SMOKE_BURST, center);
        }

        // 섬광도 마찬가지로 반경 밖 조기 반환보다 먼저 둡니다. 다만 섬광의 범위는
        // BlastRadius 입니다 — 넉백이 0인 섬광탄이라도 이 값으로 "얼마나 가까웠나"를 봅니다.
        if (weapon.BlindSeconds > 0f)
        {
            // 터지는 소리는 그 자리에서 — 멀리 있는 사람도 "저기서 터졌다"를 압니다.
            CombatAudio.PlayAt(eSfxId.WEAPON_FLASHBANG_BURST, center);
        }

        float blinded = FlashBlast.ApplyToLocalPlayer(
            center, weapon.BlindSeconds, weapon.BlastRadius);

        // 눈이 먼 사람만 귀가 먹먹해집니다. 화면이 하얘진 시간과 같은 값을 쓰되 조금 더
        // 끕니다 — 눈이 돌아온 뒤에도 귀가 잠깐 남아 있는 것이 실제에 가깝고, 동시에
        // 풀리면 "효과가 끊겼다"처럼 느껴집니다.
        if (blinded > 0f) CombatAudio.Deafen(blinded * 1.4f);

        if (weapon.BlastRadius <= 0f || hostJudgesActors)
        {
            return;
        }

        Collider[] hits = Physics.OverlapSphere(
            center, weapon.BlastRadius, ~0, QueryTriggerInteraction.Ignore);

        // 한 대상에 콜라이더가 여러 개 달려 있으면 같은 대상을 여러 번 밀게 됩니다.
        // StunnableActor 기준으로 한 번만 처리하려고 이미 처리한 것을 기억합니다.
        StunnableActor lastApplied = null;

        foreach (Collider hit in hits)
        {
            StunnableActor actor = hit.GetComponentInParent<StunnableActor>();
            if (actor == null || actor == lastApplied) continue;
            if (owner != null && actor.transform.IsChildOf(owner)) continue;

            Vector3 away = actor.transform.position - center;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;

            // 중심에서 멀수록 약해집니다 — 반경 끝에서도 똑같이 날아가면 폭발로 안 보입니다.
            float falloff = 1f - Mathf.Clamp01(away.magnitude / weapon.BlastRadius);
            ApplyDirect(ScaledByFalloff(weapon, falloff), actor, away);
            lastApplied = actor;
        }
    }

    private static StunnableActor.StunKind StunKindFor(WeaponDefinition weapon)
    {
        // 전기 계열 이펙트를 쓰는 무기는 감전 연출(별이 도는 대신 스파크)을 씁니다.
        bool electric = weapon.FxFamily == "Lightning" || weapon.FxFamily == "Storm";
        return electric ? StunnableActor.StunKind.Electric : StunnableActor.StunKind.Generic;
    }

    /// <summary>폭발 감쇠를 적용한 임시 정의입니다. 원본을 건드리면 에셋의 밸런스 수치가
    /// 실행 중에 바뀌어 버립니다 — ScriptableObject 변경은 에디터에서 영구히 남습니다.</summary>
    private static WeaponDefinition ScaledByFalloff(WeaponDefinition weapon, float falloff)
    {
        return new WeaponDefinition
        {
            DisplayName = weapon.DisplayName,
            FxFamily = weapon.FxFamily,
            StunSeconds = weapon.StunSeconds * falloff,

            // 누적량도 감쇠합니다. 이 값을 빼먹으면 폭발 반경 끝에서 스친 사람도
            // 정면으로 맞은 것과 똑같이 게이지가 차오릅니다.
            StunImpact = weapon.StunImpact * falloff,
            KnockbackSpeed = weapon.KnockbackSpeed * falloff,
        };
    }
}
