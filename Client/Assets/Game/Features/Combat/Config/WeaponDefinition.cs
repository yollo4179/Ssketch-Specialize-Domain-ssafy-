using System;
using UnityEngine;

/// <summary>
/// 무기가 실제로 하는 일입니다. 20종을 만들려고 클래스를 20개 쓰면 유지가 안 되므로,
/// 동작은 이 셋으로 고정하고 나머지 차이는 전부 <see cref="WeaponDefinition"/>의 수치와
/// 이펙트로 표현합니다.
/// </summary>
public enum eWeaponBehavior
{
    /// <summary>손이 닿는 거리에서 때립니다. 야구방망이, 전기 충격기.</summary>
    Melee = 0,

    /// <summary>즉시 명중하는 사격. 탄이 날아가지 않으므로 탄속·낙차가 없습니다. 권총, 레이저.</summary>
    Hitscan = 1,

    /// <summary>날아가서 터집니다. 착탄 지점 주변에 효과가 미칩니다. 로켓런처, 수류탄.</summary>
    Projectile = 2,
}

/// <summary>
/// 완전판 기획서 §4.1의 아이템 등급입니다. 등급 기준은 <b>원거리 &gt; 근거리, 광범위 &gt; 좁은 범위</b>이고,
/// 저녁 아이템 추첨에서 순위가 낮은 사람일수록 높은 등급이 뜰 확률이 올라갑니다(러버밴딩).
/// </summary>
public enum eWeaponGrade
{
    C = 0,
    B = 1,
    A = 2,
}

/// <summary>
/// 무기 한 종의 정의입니다. 별도 에셋 20개로 쪼개지 않고 <see cref="WeaponCatalog"/> 하나가
/// 목록으로 들고 있습니다 — 20종을 나란히 놓고 비교하며 조정해야 밸런스를 잡을 수 있고,
/// 에셋이 20개면 그게 안 됩니다.
///
/// 이펙트는 Epic Toon FX의 <c>Muzzleflash / Missiles / Explosions</c>가 같은 원소 이름으로
/// 짝지어져 있어서, <see cref="FxFamily"/>에 원소 이름만 적어두면 에디터 도구가 세 프리팹을
/// 한 번에 찾아 채웁니다(<c>WeaponCatalogAutoFill</c>).
/// </summary>
[Serializable]
public sealed class WeaponDefinition
{
    [Header("정체")]
    [Tooltip("픽업 프롬프트와 HUD에 그대로 나오는 이름입니다.")]
    public string DisplayName = "새 무기";

    [Tooltip("완전판 §4.2의 아이템이면 그 이름을 적습니다. 데모용 변형이면 비워 둡니다 — "
        + "저녁 아이템 추첨에 넣을지 판단하는 기준이 됩니다.")]
    public bool IsSpecItem;

    public eWeaponGrade Grade = eWeaponGrade.C;
    public eWeaponBehavior Behavior = eWeaponBehavior.Hitscan;

    [Tooltip("함정 아이템이면 그 종류입니다. None 이면 함정이 아닙니다. 함정은 공격이 "
        + "아니라 설치·회수로 동작하므로, 이 값이 있으면 다른 수치의 뜻도 달라집니다 "
        + "— BlindSeconds 는 암전 시간, StunSeconds 는 속박 시간입니다.")]
    public eTrapKind TrapKind = eTrapKind.None;

    [Tooltip("이 무기에 전용 프리팹과 전용 스크립트가 이미 있으면 그 ID입니다. "
        + "NONE이면 공용 픽업 프리팹에 CatalogWeapon을 붙여 이 정의대로 굴립니다. "
        + "테이저/클럽/권총/바주카는 트레이서·로켓 Pool 같은 전용 연출이 붙어 있어서 "
        + "범용 코드로 갈아끼우지 않고 기존 것을 그대로 씁니다.")]
    public ePrefabId LegacyPickupId = ePrefabId.NONE;

    [Tooltip("픽업과 손에 들었을 때 보여 줄 모델입니다. 비워 두면 공용 픽업 프리팹의 "
        + "기본 형상을 그대로 씁니다. 무기마다 프리팹을 새로 만들지 않고 여기에 모델만 "
        + "꽂으면 되도록 데이터로 둡니다 — PICKUP_CATALOG_WEAPON 의 설계 의도와 같습니다.")]
    public GameObject Model;

    [Tooltip("Model 이 비었을 때 코드로 만들 형상입니다. 쓸 만한 모델을 못 구한 아이템이 "
        + "프리팹의 회색 원기둥으로 남지 않게 하는 자리입니다. Model 을 넣으면 무시됩니다.")]
    public eWeaponPlaceholderShape PlaceholderShape = eWeaponPlaceholderShape.None;

    [Tooltip("코드로 만든 형상의 색입니다.")]
    public Color PlaceholderColor = Color.black;

    [Tooltip("코드로 만든 형상의 실제 크기(미터)입니다. Slab 은 x=길이, y=두께, z=폭 "
        + "입니다. ModelScale 은 이 형상에 적용되지 않습니다 — 여기 숫자가 곧 크기입니다.")]
    public Vector3 PlaceholderSize = new Vector3(0.15f, 0.025f, 0.07f);

    [Tooltip("멀티플레이에서 이 무기를 가리키는 번호입니다. NONE 이면 네트워크에 올리지 "
        + "않습니다(로컬 데모 전용). 공용 픽업 프리팹을 쓰는 무기끼리도 서로 구분되어야 "
        + "해서 프리팹 id 와 별도로 둡니다 — 스폰 알림과 2708 이 이 번호로 무기를 찾습니다.")]
    public ePrefabId NetworkDefinitionId = ePrefabId.NONE;

    [Tooltip("Model 을 붙일 때 곱하는 배율입니다. 에셋 팩마다 실제 크기가 달라(FBX 의 "
        + "Scale Factor) 그대로 놓으면 너무 작거나 큽니다. 프리팹을 만들지 않고 여기서 "
        + "맞춥니다.")]
    [Min(0.01f)] public float ModelScale = 1f;

    [Tooltip("Model 의 위치 보정입니다. 모델의 원점이 손잡이가 아니라 총구나 바닥에 "
        + "있을 때 씁니다.")]
    public Vector3 ModelLocalPosition;

    [Tooltip("Model 의 회전 보정(도)입니다. 모델이 눕거나 뒤를 보고 있을 때 씁니다.")]
    public Vector3 ModelLocalEuler;

    [Header("PICKUP socket pose")]
    [Tooltip("소켓에 붙는 PICKUP 루트의 위치와 회전을 지정합니다.")]
    public bool OverrideHeldRootPose;
    public Vector3 HeldRootLocalPosition;
    public Vector3 HeldRootLocalEuler;

    [Header("공통 수치")]
    [Tooltip("한 번 쓰고 다시 쓸 수 있게 되기까지의 시간(초)입니다. "
        + "완전판 §4.1: 사용 횟수 제한은 없고 등급·성능에 따라 쿨타임이 다릅니다.")]
    [Min(0f)] public float CooldownSeconds = 0.5f;

    [Tooltip("한 번 장전으로 쏠 수 있는 횟수입니다. 1이면 쏠 때마다 재장전합니다. "
        + "쿨타임과 다른 축입니다 — 쿨타임은 연사 간격, 이쪽은 '몇 발 뒤에 멈추는가'입니다.")]
    [Min(1)] public int MagazineSize = 1;

    [Tooltip("탄창을 비운 뒤 다시 채우는 데 걸리는 시간(초)입니다. 0이면 재장전이 없습니다.")]
    [Min(0f)] public float ReloadSeconds;

    [Tooltip("맞은 대상이 기절하는 시간(초). 0이면 기절시키지 않습니다. "
        + "완전판 §7.3: 최대 기절 시간은 3초입니다.")]
    [Range(0f, 3f)] public float StunSeconds;

    [Tooltip("한 대 맞을 때 기절 게이지에 더해지는 양입니다(가득 = 100). "
        + "100이면 한 방에 기절시키고, 15면 일곱 대쯤 맞아야 기절합니다. "
        + "StunSeconds가 0인 아이템은 이 값과 무관하게 게이지를 올리지 않습니다 — "
        + "연막탄·섬광탄 같은 순수 방해 아이템이 그렇습니다. "
        + "기본값이 100이라 값을 적지 않은 기존 항목은 예전처럼 즉시 기절시킵니다.")]
    [Min(0f)] public float StunImpact = 100f;

    [Tooltip("맞은 대상을 밀어내는 속도(m/s)입니다.")]
    [Min(0f)] public float KnockbackSpeed = 2f;

    [Header("시야 방해 (ITM-014)")]
    [Tooltip("섬광탄: 맞은 대상의 화면이 하얘지는 시간(초)입니다. 0이면 섬광이 없습니다. "
        + "기존 20종은 전부 0이라 동작이 바뀌지 않습니다.")]
    [Min(0f)] public float BlindSeconds;

    [Tooltip("연막탄: 착탄 지점에 남는 연막의 지속 시간(초)입니다. 0이면 연막이 없습니다.")]
    [Min(0f)] public float SmokeSeconds;

    [Tooltip("연막의 반경(m)입니다. SmokeSeconds와 함께 0보다 커야 연막이 생깁니다.")]
    [Min(0f)] public float SmokeRadius;

    [Tooltip("연막이 피울 때 쓰는 연기 파티클 프리팹입니다. 비워 두면 판정만 동작하고 "
        + "연기는 보이지 않습니다. 반경에 맞춰 자동으로 크기가 조정됩니다.")]
    public GameObject SmokeEffect;

    [Header("사거리")]
    [Tooltip("근접은 팔이 닿는 거리, 사격은 유효 사거리입니다.")]
    [Min(0f)] public float Range = 20f;

    [Tooltip("투사체 속도(m/s). Projectile에서만 씁니다.")]
    [Min(0f)] public float ProjectileSpeed = 25f;

    [Tooltip("투사체가 받는 중력 배율입니다. 0이면 직선으로 날아가고, 1이면 물리 중력을 "
        + "그대로 받습니다. 수류탄처럼 던지는 것은 1 이상이 자연스럽습니다. 기본값이 0인 "
        + "것은 기존 투사체 무기들이 직선으로 날던 동작을 그대로 두기 위해서입니다.")]
    [Min(0f)] public float ProjectileGravityScale;

    [Tooltip("전용 투사체의 풀 번호입니다. NONE이면 이 정의의 수치대로 굴러가는 공용 "
        + "투사체(CatalogWeaponProjectile)를 만듭니다.\n\n"
        + "로켓처럼 전용 Pool·연기 트레일·폭발 연출이 이미 붙어 있는 투사체를 그대로 "
        + "쓰기 위한 자리입니다. 그 연출을 공용 투사체로 다시 만들면 같은 무기가 예전과 "
        + "다르게 보이고, 만드는 값도 두 곳으로 갈립니다.")]
    public ePrefabId PooledProjectileId = ePrefabId.NONE;

    [Tooltip("착탄 지점에서 효과가 미치는 반경(m). 0이면 맞은 대상에게만 적용합니다.")]
    [Min(0f)] public float BlastRadius;

    [Tooltip("폭발이 대상을 밀어내는 세기입니다. 대상 질량으로 나눠 속도가 되며, 0이면 "
        + "로켓 기본값(35)을 씁니다. BlastRadius 가 0인 무기에는 쓰이지 않습니다.")]
    [Min(0f)] public float BlastForce;

    [Tooltip("폭발의 수직 성분에 곱하는 배율입니다. 클수록 높이 뜨고, 0이면 로켓 "
        + "기본값(2)을 씁니다. 중력이 무거워 1로 두면 거의 뜨지 않습니다.")]
    [Min(0f)] public float BlastUpwardBoost;

    [Header("사격 감각")]
    [Tooltip("탄이 흩어지는 각도(도)입니다. 0이면 조준한 그대로 나갑니다. 전용 프리팹에만 "
        + "있던 값을 카탈로그로 옮긴 것이라 기존 무기는 전부 0이고, 값을 넣은 무기만 "
        + "흩어집니다.")]
    [Min(0f)] public float SpreadDegrees;

    [Tooltip("쏜 사람이 뒤로 밀리는 세기입니다(VelocityChange). 0이면 반동이 없습니다.")]
    [Min(0f)] public float SelfRecoil;

    [Tooltip("발사 순간 화면이 흔들리는 세기입니다. 0이면 흔들지 않습니다. "
        + "이름이 CameraShake가 아닌 것은 같은 이름의 연출 컴포넌트와 헷갈리지 않기 "
        + "위해서입니다.")]
    [Min(0f)] public float CameraShakeStrength;

    [Tooltip("발사음 크기입니다. 0이면 소리를 내지 않습니다 — 근접·설치 아이템이 그렇습니다.")]
    [Min(0f)] public float FireAudioVolume;

    /// <summary>
    /// 휘두를 때 나는 소리입니다. <see cref="eSfxId.NONE"/>이면 나지 않습니다.
    /// </summary>
    /// <remarks>
    /// <b><see cref="eWeaponBehavior.Melee"/>로 묶어 내지 않습니다.</b> 이 behavior 는
    /// "휘두른다"가 아니라 <b>"가까이서 쓴다"</b>입니다 — 방망이뿐 아니라 전기 충격기,
    /// 자물쇠, 약, 함정 3종까지 아홉 개가 여기 듭니다. 한때 behavior 로 걸었더니
    /// <b>자물쇠를 채울 때 방망이 휘두르는 소리가 났습니다</b>.
    ///
    /// 그래서 소리는 무기가 직접 지정합니다. 비워 두는 것이 기본입니다.
    /// </remarks>
    [Tooltip("휘두르는 소리입니다. 비우면(NONE) 나지 않습니다. 방망이처럼 실제로 "
        + "휘두르는 무기에만 넣습니다 — 전기 충격기·자물쇠·함정은 비워 둡니다.")]
    public eSfxId SwingSfx = eSfxId.NONE;

    /// <summary>맞혔을 때 나는 소리입니다. <see cref="eSfxId.NONE"/>이면 나지 않습니다.</summary>
    [Tooltip("때렸을 때 나는 소리입니다. 비우면(NONE) 나지 않습니다.")]
    public eSfxId HitSfx = eSfxId.NONE;

    [Tooltip("발사음 피치 배율입니다. 같은 폭발음 클립을 높여 총성으로 씁니다. "
        + "FireAudioVolume이 0이면 쓰이지 않습니다.")]
    [Min(0.01f)] public float FireAudioPitch = 1f;

    [Tooltip("총구에서 탄착점까지 남는 선이 보이는 시간(초)입니다. 히트스캔에서만 씁니다.")]
    [Min(0f)] public float TracerSeconds = 0.06f;

    [Tooltip("그 선의 굵기(m)입니다.")]
    [Min(0f)] public float TracerWidth = 0.05f;

    [Header("풀 이펙트 (저장소 내장)")]
    // 아래 Epic Toon FX 참조와 <b>둘 중 하나</b>를 씁니다. 이쪽이 채워져 있으면 이쪽이
    // 이깁니다.
    //
    // Epic Toon FX 팩은 `.gitignore` 대상이라 팀원 저장소에는 없을 수 있습니다. 없으면
    // 프리팹 참조가 끊겨 이펙트가 조용히 사라지고, 팩을 가진 사람과 아닌 사람이 서로 다른
    // 화면을 보게 됩니다. Hovl 계열은 `ThirdPartyUsed/`로 커밋되어 풀에 등록돼 있으므로
    // (`CombatSliceBootstrap.RegisterPools`) 누구 저장소에서든 똑같이 나옵니다.

    [Tooltip("총구 화염으로 쓸 풀 프리팹 번호입니다. NONE이면 아래 MuzzleEffect를 씁니다.")]
    public ePrefabId PooledMuzzleEffectId = ePrefabId.NONE;

    [Tooltip("그 총구 화염이 남아 있는 시간(초)입니다.")]
    [Min(0f)] public float PooledMuzzleEffectSeconds = 0.5f;

    [Tooltip("명중·착탄 이펙트로 쓸 풀 프리팹 번호입니다. NONE이면 아래 ImpactEffect를 씁니다.")]
    public ePrefabId PooledImpactEffectId = ePrefabId.NONE;

    [Tooltip("그 명중 이펙트가 남아 있는 시간(초)입니다.")]
    [Min(0f)] public float PooledImpactEffectSeconds = 1f;

    [Header("이펙트 (Epic Toon FX)")]
    [Tooltip("Muzzleflash/Missiles/Explosions에서 공통으로 쓰는 원소 이름입니다. "
        + "예: Fireball, Frost, Lightning. 이 이름으로 에디터 도구가 아래 셋을 채웁니다.")]
    public string FxFamily = string.Empty;

    [Tooltip("발사 순간 총구에서 터지는 이펙트입니다.")]
    public GameObject MuzzleEffect;

    [Tooltip("날아가는 투사체 이펙트입니다. Projectile에서만 씁니다.")]
    public GameObject ProjectileEffect;

    [Tooltip("명중·착탄 지점에서 터지는 이펙트입니다.")]
    public GameObject ImpactEffect;

    /// <summary>등급이 높을수록 쿨타임이 길어야 균형이 맞습니다. 값을 직접 만지지 않고
    /// 등급만 바꿨을 때 참고하라고 계산해 둡니다(강제하지는 않습니다).</summary>
    public float SuggestedCooldown
    {
        get
        {
            switch (Grade)
            {
                case eWeaponGrade.A: return 6f;
                case eWeaponGrade.B: return 3f;
                default: return 1.2f;
            }
        }
    }
}
