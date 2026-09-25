using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 무기 20종의 정의를 한 곳에 모아 둔 목록입니다.
///
/// 에셋을 20개로 쪼개지 않은 이유: 밸런스는 <b>나란히 놓고 비교해야</b> 잡힙니다. 권총과
/// 레이저의 쿨타임 차이를 보려고 에셋 두 개를 왔다갔다 열어야 하면 조정이 안 됩니다.
///
/// 구성(완전판 기획서 §4):
/// - 앞 10종은 기획서 §4.2의 아이템 로스터 그대로입니다(<see cref="WeaponDefinition.IsSpecItem"/> = true).
///   저녁 아이템 추첨(1-of-3, 순위 역보정)은 이 10종에서 뽑습니다.
/// - 뒤 10종은 Epic Toon FX의 원소별 이펙트 세트에 맞춘 변형입니다. 기획서 로스터가 아니므로
///   추첨에는 넣지 않고, 픽업으로만 놓아 데모에서 볼거리를 만듭니다.
///
/// 등급은 기획서 §4.1 기준(원거리 &gt; 근거리, 광범위 &gt; 좁은 범위)을 따랐습니다.
/// </summary>
[CreateAssetMenu(fileName = "WeaponCatalog", menuName = "Game/Combat/Weapon Catalog")]
public sealed class WeaponCatalog : ScriptableObject
{
    [SerializeField] private List<WeaponDefinition> _weapons = new List<WeaponDefinition>();

    public IReadOnlyList<WeaponDefinition> Weapons => _weapons;

    public int Count => _weapons.Count;

    /// <summary>
    /// 전용 프리팹 번호로 정의를 찾습니다. 없으면 <c>null</c> 입니다.
    /// </summary>
    /// <remarks>
    /// 전용 프리팹이 있는 무기는 카탈로그 항목에 <see cref="WeaponDefinition.LegacyPickupId"/>
    /// 로 자기 프리팹을 적어 둡니다. 스포너가 그 번호로 정의를 찾아 얹어 주면, 수치가
    /// 프리팹과 카탈로그 두 곳으로 갈라지지 않습니다.
    /// </remarks>
    /// <summary>
    /// <b>쓰이지 않습니다.</b> 전용 프리팹이 모두 없어져 이 조회의 호출부도 사라졌습니다.
    /// <see cref="WeaponDefinition.LegacyPickupId"/>는 이제 아이템 번호로만 쓰입니다.
    /// </summary>
    public WeaponDefinition FindByLegacyPickup(ePrefabId pickupId)
    {
        if (pickupId == ePrefabId.NONE) return null;

        for (int i = 0; i < _weapons.Count; i++)
        {
            if (_weapons[i] != null && _weapons[i].LegacyPickupId == pickupId)
            {
                return _weapons[i];
            }
        }

        return null;
    }

    public WeaponDefinition Get(int index) =>
        index >= 0 && index < _weapons.Count ? _weapons[index] : null;

    /// <summary>기획서 §4.2 로스터에 있는 것만 돌려줍니다. 저녁 아이템 추첨이 씁니다.</summary>
    public List<WeaponDefinition> SpecItems()
    {
        List<WeaponDefinition> items = new List<WeaponDefinition>();
        foreach (WeaponDefinition weapon in _weapons)
        {
            if (weapon != null && weapon.IsSpecItem) items.Add(weapon);
        }

        return items;
    }

    /// <summary>
    /// 목록이 비어 있을 때 기획서 §4.2 + 변형 10종으로 채웁니다. 에셋을 만든 직후 한 번
    /// 호출하면 20종이 들어오고, 그다음부터는 인스펙터에서 수치를 조정합니다.
    ///
    /// <see cref="WeaponDefinition.FxFamily"/>만 채워 두고 프리팹 참조는 비워 둡니다 —
    /// 이펙트 연결은 에디터 도구가 이름으로 찾아 붙입니다.
    /// </summary>
    public void ResetToDefaultRoster()
    {
        _weapons = new List<WeaponDefinition>
        {
            // ── 구현된 아이템 (카탈로그 1~6) ────────────────────────────────
            //
            // <b>순서가 계약입니다.</b> 서버는 카탈로그의 1-based 인덱스로 밤 아이템을
            // 지급하고(MaximumNightItemDefinitionId = 6), 클라이언트는
            // NightItemEquipmentBinder.ImplementedItemCount 로 같은 경계를 봅니다.
            // 구현된 것을 앞에 몰아 두었으니 순서를 바꾸면 세 곳을 함께 고쳐야 합니다.
            Spec("야구방망이", eWeaponGrade.C, eWeaponBehavior.Melee, "Sharp",
                cooldown: 1f, stun: 0.6f, knockback: 4f, range: 3f,
                legacyPickup: ePrefabId.PICKUP_CLUB,
                swingSfx: eSfxId.WEAPON_MELEE_SWING, hitSfx: eSfxId.WEAPON_MELEE_HIT),
            Spec("권총", eWeaponGrade.B, eWeaponBehavior.Hitscan, "Bullet",
                cooldown: 0.6f, stun: 0.45f, knockback: 1.8f, range: 60f,
                legacyPickup: ePrefabId.PICKUP_PISTOL),
            Spec("로켓런처", eWeaponGrade.A, eWeaponBehavior.Projectile, "Nuke",
                cooldown: 6f, stun: 1.5f, knockback: 9f, range: 80f,
                projectileSpeed: 22f, blastRadius: 6f,
                legacyPickup: ePrefabId.PICKUP_BAZOOKA),
            Spec("스턴건", eWeaponGrade.A, eWeaponBehavior.Hitscan, "Lightning",
                cooldown: 6f, stun: 3f, knockback: 1.8f, range: 30f,
                legacyPickup: ePrefabId.PICKUP_STUNGUN),
            Spec("섬광탄", eWeaponGrade.C, eWeaponBehavior.Projectile, "Magic",
                cooldown: 8f, stun: 0f, knockback: 0f, range: 25f,
                projectileSpeed: 16f, blastRadius: 12f,
                legacyPickup: ePrefabId.PICKUP_FLASHBANG),
            Spec("연막탄", eWeaponGrade.C, eWeaponBehavior.Projectile, "Magic",
                cooldown: 8f, stun: 0f, knockback: 0f, range: 25f,
                projectileSpeed: 16f,
                legacyPickup: ePrefabId.PICKUP_SMOKE_GRENADE),

            // ── 구현 예정 (7) ──────────────────────────────────────────────
            Spec("전기 충격기", eWeaponGrade.B, eWeaponBehavior.Melee, "Lightning",
                cooldown: 3f, stun: 2f, knockback: 1.5f, range: 2.2f,
                legacyPickup: ePrefabId.PICKUP_TASER),

            // ── 미구현 (8~11) ─────────────────────────────────────────────
            // 무기 동작이 아니라 별도 규칙이 필요합니다(QTE·치료·탈것).
            Spec("자물쇠", eWeaponGrade.C, eWeaponBehavior.Melee, "Sparkle",
                cooldown: 2f, stun: 0f, knockback: 0f, range: 2.5f,
                legacyPickup: ePrefabId.PICKUP_PADLOCK),
            Spec("도어락", eWeaponGrade.B, eWeaponBehavior.Melee, "Sparkle",
                cooldown: 2f, stun: 0f, knockback: 0f, range: 2.5f,
                legacyPickup: ePrefabId.PICKUP_DOORLOCK),
            Spec("약", eWeaponGrade.B, eWeaponBehavior.Melee, "Sparkle",
                cooldown: 1f, stun: 0f, knockback: 0f, range: 1.5f,
                legacyPickup: ePrefabId.PICKUP_MEDICINE),
            Spec("이동수단", eWeaponGrade.A, eWeaponBehavior.Melee, "Storm",
                cooldown: 1f, stun: 1f, knockback: 8f, range: 2f,
                legacyPickup: ePrefabId.PICKUP_MOUNT),

            // ── 변형 10종 (Epic Toon FX 원소별 완전 세트) ────────────────────
            Variant("물풍선 발사기", eWeaponGrade.C, eWeaponBehavior.Projectile, "Bubble",
                cooldown: 0.8f, stun: 0f, knockback: 3f, range: 40f,
                projectileSpeed: 18f, blastRadius: 1.5f),
            Variant("눈덩이 발사기", eWeaponGrade.C, eWeaponBehavior.Projectile, "Snow",
                cooldown: 0.8f, stun: 0.3f, knockback: 2f, range: 40f,
                projectileSpeed: 20f, blastRadius: 1.5f),
            Variant("얼음총", eWeaponGrade.B, eWeaponBehavior.Hitscan, "Frost",
                cooldown: 1.5f, stun: 1.2f, knockback: 1f, range: 45f),
            Variant("레이저 소총", eWeaponGrade.B, eWeaponBehavior.Hitscan, "Laser",
                cooldown: 0.5f, stun: 0.3f, knockback: 1.2f, range: 80f),
            Variant("마법 지팡이", eWeaponGrade.B, eWeaponBehavior.Projectile, "Magic",
                cooldown: 2f, stun: 1f, knockback: 3f, range: 50f,
                projectileSpeed: 24f, blastRadius: 2.5f),
            Variant("소울건", eWeaponGrade.B, eWeaponBehavior.Projectile, "Soul",
                cooldown: 2f, stun: 1.2f, knockback: 2f, range: 50f,
                projectileSpeed: 20f, blastRadius: 2f),
            Variant("수류탄", eWeaponGrade.B, eWeaponBehavior.Projectile, "Grenade",
                cooldown: 3f, stun: 1f, knockback: 6f, range: 30f,
                projectileSpeed: 14f, blastRadius: 4.5f),
            Variant("화염방사기", eWeaponGrade.A, eWeaponBehavior.Projectile, "FireballSoft",
                cooldown: 5f, stun: 1.5f, knockback: 4f, range: 35f,
                projectileSpeed: 16f, blastRadius: 5f),
            Variant("번개 소총", eWeaponGrade.A, eWeaponBehavior.Hitscan, "Storm",
                cooldown: 5f, stun: 2.5f, knockback: 2f, range: 60f),
            Variant("그림자 폭탄", eWeaponGrade.A, eWeaponBehavior.Projectile, "Shadow",
                cooldown: 6f, stun: 2f, knockback: 8f, range: 45f,
                projectileSpeed: 18f, blastRadius: 7f),

            // ── 구현했지만 쓰지 않는 아이템 (맨 뒤) ─────────────────────────
            //
            // 함정 3종은 동작이 전부 있으나 팀 결정으로 배포하지 않습니다. 지급 범위
            // (1~6) 밖으로 확실히 밀어 두려고 <b>목록 맨 끝</b>에 둡니다 — 앞쪽에 있으면
            // 구현 목록이 늘어날 때마다 번호가 밀려 서버와 어긋납니다.
            //
            // TrapKind 는 이 기본값 채우기로는 설정되지 않습니다. 함정을 다시 쓰려면
            // 인스펙터에서 종류를 지정하십시오.
            Spec("시야 방해 함정", eWeaponGrade.B, eWeaponBehavior.Melee, "Magic",
                cooldown: 0f, stun: 0f, knockback: 0f, range: 6f,
                legacyPickup: ePrefabId.PICKUP_TRAP_VISION),
            Spec("속박 함정", eWeaponGrade.B, eWeaponBehavior.Melee, "Magic",
                cooldown: 0f, stun: 3f, knockback: 0f, range: 6f,
                legacyPickup: ePrefabId.PICKUP_TRAP_BIND),
            Spec("폭발 함정", eWeaponGrade.B, eWeaponBehavior.Melee, "Magic",
                cooldown: 0f, stun: 2f, knockback: 0f, range: 6f,
                blastRadius: 6.5f,
                legacyPickup: ePrefabId.PICKUP_TRAP_EXPLOSIVE),
        };
    }

    private static WeaponDefinition Spec(string name, eWeaponGrade grade,
        eWeaponBehavior behavior, string fxFamily, float cooldown, float stun,
        float knockback, float range, float projectileSpeed = 0f, float blastRadius = 0f,
        ePrefabId legacyPickup = ePrefabId.NONE,
        eSfxId swingSfx = eSfxId.NONE, eSfxId hitSfx = eSfxId.NONE)
    {
        WeaponDefinition weapon = Variant(name, grade, behavior, fxFamily, cooldown, stun,
            knockback, range, projectileSpeed, blastRadius);
        weapon.IsSpecItem = true;
        weapon.LegacyPickupId = legacyPickup;

        // 소리는 무기가 직접 고릅니다 — behavior 로 묶으면 함정·자물쇠까지 휘두릅니다
        // (WeaponDefinition.SwingSfx 머리말).
        weapon.SwingSfx = swingSfx;
        weapon.HitSfx = hitSfx;
        return weapon;
    }

    private static WeaponDefinition Variant(string name, eWeaponGrade grade,
        eWeaponBehavior behavior, string fxFamily, float cooldown, float stun,
        float knockback, float range, float projectileSpeed = 0f, float blastRadius = 0f)
    {
        return new WeaponDefinition
        {
            DisplayName = name,
            Grade = grade,
            Behavior = behavior,
            FxFamily = fxFamily,
            CooldownSeconds = cooldown,
            StunSeconds = stun,
            KnockbackSpeed = knockback,
            Range = range,
            ProjectileSpeed = projectileSpeed,
            BlastRadius = blastRadius,
        };
    }

    /// <summary>수치가 조용히 어긋나는 것을 막습니다(BALANCE_TUNING.md).</summary>
    private void OnValidate()
    {
        foreach (WeaponDefinition weapon in _weapons)
        {
            if (weapon == null) continue;

            // 투사체가 아닌데 탄속이 있으면 읽는 사람이 오해한다.
            if (weapon.Behavior != eWeaponBehavior.Projectile)
            {
                weapon.ProjectileSpeed = 0f;
            }
            else if (weapon.ProjectileSpeed <= 0f)
            {
                weapon.ProjectileSpeed = 20f;
            }

            // 완전판 §7.3: 최대 기절 시간 3초.
            weapon.StunSeconds = Mathf.Clamp(weapon.StunSeconds, 0f, 3f);
        }
    }
}
