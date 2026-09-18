using UnityEngine;

/// <summary>
/// 무기에서 나는 소리를 냅니다.
/// </summary>
/// <remarks>
/// <b><see cref="ExplosionAudio"/>와 달리 <see cref="AudioManager"/>를 거칩니다.</b>
/// 직접 <see cref="AudioSource"/>를 붙이면 믹서 SFX 그룹을 안 지나 <b>설정의 효과음
/// 볼륨이 안 먹습니다</b> — 폭발음이 지금 그런 상태입니다(<see cref="AudioRoot"/>).
///
/// 부르는 쪽이 매번 <c>GameInstance</c> → <c>Services</c> → <c>Audio</c> 를 더듬지
/// 않도록 여기 모읍니다. 서비스가 아직 없으면(부팅 전, 전투 씬 단독 실행) <b>조용히
/// 아무것도 하지 않습니다</b> — 소리 하나 때문에 발사가 막히는 쪽이 더 나쁩니다.
/// </remarks>
public static class WeaponAudio
{
    /// <summary>투사체가 날아가기 시작하는 소리입니다. 그 자리에서 나고 멀면 작아집니다.</summary>
    public static void PlayFlightWhoosh(Vector3 position) =>
        PlayAt(eSfxId.WEAPON_FLIGHT_WHOOSH, position);

    private static void PlayAt(eSfxId id, Vector3 position)
    {
        // UnityEngine.Object 는 파괴된 뒤에도 ?. 에는 null 로 안 잡힙니다. 명시적으로 뺍니다.
        GameInstance instance = GameInstance.Instance;
        AppServices services = instance != null ? instance.Services : null;
        if (services == null) return;

        services.Audio.PlaySfxAt(id, position);
    }
}
