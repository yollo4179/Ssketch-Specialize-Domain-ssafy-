using UnityEngine;

/// <summary>
/// 호스트가 공격을 확정하는 데 필요한 수치입니다.
/// </summary>
/// <remarks>
/// <para>
/// 호스트는 남의 무기 인스턴스를 들고 있지 않고 <b>수치만</b> 씁니다. 예전에는 판정 코드가
/// 무기 종류를 <c>is HitscanGun</c> 식으로 하나씩 물어봤는데, 무기가 늘 때마다 판정·연출·
/// 쿨다운·공격모드·스폰 목록 다섯 곳에 갈래를 더해야 했습니다. 하나만 빠뜨려도 그 무기는
/// 조용히 멀티에서 동작하지 않습니다 — 혼자 테스트하면 멀쩡해 보여서 늦게 발견됩니다.
/// </para>
/// <para>
/// 그래서 "무엇인가" 대신 <b>"어떤 수치를 가졌는가"</b>를 묻습니다. 새 무기는 이 인터페이스만
/// 구현하면 판정 코드를 건드리지 않고 멀티에서 동작합니다.
/// </para>
/// </remarks>
public interface IHostAttackWeapon
{
    /// <summary>근접인지입니다. 호스트가 판정 방식(구 훑기 / 직선 쏘기)을 고르는 데 씁니다.</summary>
    bool HostIsMelee { get; }

    /// <summary>판정이 닿는 거리(m)입니다.</summary>
    float HostAttackRange { get; }

    /// <summary>근접 판정 구의 반지름(m)입니다. 원거리 무기는 쓰지 않습니다.</summary>
    float HostHitRadius { get; }

    /// <summary>맞은 대상이 기절하는 시간(초)입니다. 0이면 기절시키지 않습니다.</summary>
    float HostStunSeconds { get; }

    /// <summary>
    /// 한 대 맞을 때 기절 게이지에 더해지는 양입니다(가득 = 100).
    /// </summary>
    /// <remarks>
    /// <see cref="HostUsesStunGauge"/>가 false 인 무기는 이 값을 쓰지 않고 곧바로 기절시킵니다.
    /// </remarks>
    float HostStunImpact { get; }

    /// <summary>
    /// 기절을 게이지로 누적할지입니다.
    /// </summary>
    /// <remarks>
    /// 전용 무기 둘(권총·방망이)은 예전부터 즉시 기절을 써 왔고, 그 감각이 이미 검증되어
    /// 있어 바꾸지 않습니다. 카탈로그 무기와 맨손은 기획서 §4.1 의 게이지 규약을 씁니다.
    /// <b>타입이 아니라 이 값으로 갈라야</b> 판정 코드에 무기 종류가 다시 새어 들지 않습니다.
    /// </remarks>
    bool HostUsesStunGauge { get; }

    /// <summary>맞은 대상을 밀어내는 세기입니다.</summary>
    float HostKnockbackSpeed { get; }

    /// <summary>
    /// 투사체가 날아가는 속도(m/s)입니다. 0이면 즉시 명중하는 무기입니다(히트스캔·근접).
    /// </summary>
    /// <remarks>
    /// 호스트는 명중 지점을 쏘는 순간 계산하지만, <b>피해를 주는 시점</b>은 투사체가 그
    /// 지점에 닿았을 때여야 합니다. 그러지 않으면 로켓이 날아가기도 전에 상대가 밀려나
    /// 눈에 보이는 것과 실제가 어긋납니다.
    /// </remarks>
    float HostProjectileSpeed { get; }

    /// <summary>
    /// 범위 피해의 모양입니다. <see cref="BlastProfile.None"/>이면 직격한 한 명만 맞습니다.
    /// </summary>
    /// <remarks>
    /// 폭발은 <b>맞은 사람이 아니라 터진 자리</b>가 기준입니다. 직격당한 대상만 밀어내면
    /// 로켓이 발밑에 떨어져도 옆 사람은 멀쩡해, 범위 무기의 의미가 사라집니다.
    ///
    /// 반경만이 아니라 세기·감쇠·수직 배율까지 한 덩어리로 넘깁니다. 호스트가 자기 식으로
    /// 다시 계산하면 쏜 본인의 로컬 폭발과 갈라집니다.
    /// </remarks>
    BlastProfile HostBlast { get; }

    /// <summary>다음 공격까지의 간격(초)입니다.</summary>
    float HostCooldownSeconds { get; }

    /// <summary>탄도와 이펙트가 시작되는 지점입니다. 없으면 무기 위치를 씁니다.</summary>
    Vector3 HostMuzzlePosition { get; }

    /// <summary>
    /// 멀티플레이에서 이 무기를 가리키는 번호입니다. <see cref="ePrefabId.NONE"/>이면
    /// 네트워크에 올리지 않습니다(로컬 데모 전용).
    /// </summary>
    /// <remarks>
    /// 스폰 바인더가 이 값으로 무기를 모으므로, <b>새 무기를 추가할 때 바인더를 고칠
    /// 필요가 없습니다</b>. 프리팹 id 와 별개인 이유는 공용 픽업을 쓰는 무기끼리도 서로
    /// 구분되어야 하기 때문입니다.
    /// </remarks>
    ePrefabId HostNetworkDefinitionId { get; }

    /// <summary>
    /// 쏠 때 <b>자기 화면에는 직접</b> 그리는 무기인지입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 무기가 둘로 갈립니다. 카탈로그 무기와 바주카는 쏘는 순간 자기 화면에 탄도·투사체를
    /// 바로 그리고, 권총과 방망이는 <b>호스트의 2708 확정을 기다립니다</b>(각 클라이언트가
    /// 따로 raycast 하면 결과가 갈리기 때문입니다).
    /// </para>
    /// <para>
    /// 이 차이를 모르면 둘 중 하나가 깨집니다. "내가 쏜 것은 그리지 않는다"로 묶으면
    /// <b>권총 탄도가 쏜 사람에게 보이지 않고</b>, 반대로 늘 그리면 바주카 로켓이 두 발
    /// 날아갑니다 — 둘 다 실제로 있었던 증상입니다.
    /// </para>
    /// </remarks>
    bool HostDrawsOwnShotLocally { get; }

    /// <summary>
    /// 호스트가 확정한 공격을 <b>내 화면에</b> 그립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 탄도·로켓·폭발은 쏜 사람 화면에서만 로컬로 그려집니다. 남이 쏜 것은 2708 이 와야
    /// 알 수 있으므로, 그때 이 메서드로 같은 연출을 재생합니다. 이것이 없으면 <b>쏜
    /// 사람에게만 투사체가 보이고</b> 나머지 화면에는 아무것도 나타나지 않습니다.
    /// </para>
    /// <para>
    /// 무기마다 그릴 것이 다르지만(예광탄 / 로켓 / 히트플래시) 호출하는 쪽은 그 차이를
    /// 몰라야 합니다 — 알면 무기가 늘 때마다 연출 코드에 갈래가 생깁니다.
    /// </para>
    /// </remarks>
    void HostPresentConfirmedAttack(Vector3 origin, Vector3 endPoint, Vector3 hitNormal,
        bool hasHit);
}
