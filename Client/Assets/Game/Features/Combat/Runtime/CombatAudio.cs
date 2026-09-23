using UnityEngine;

/// <summary>
/// 전투에서 나는 소리를 냅니다.
/// </summary>
/// <remarks>
/// <para>
/// <b><see cref="WeaponAudio"/>와 같은 자리, 같은 이유입니다.</b> 부르는 쪽이 매번
/// <c>GameInstance</c> → <c>Services</c> → <c>Audio</c> 를 더듬지 않게 모읍니다. 서비스가
/// 아직 없으면(부팅 전·전투 씬 단독 실행) 조용히 아무것도 하지 않습니다 — 소리 하나
/// 때문에 폭발 판정이 막히는 쪽이 더 나쁩니다.
/// </para>
/// <para>
/// <b><see cref="ExplosionAudio"/>와 다릅니다.</b> 그쪽은 <see cref="AudioSource"/>를 직접
/// 만들어 붙여 믹서를 타지 않고, 그래서 설정의 효과음 볼륨이 먹지 않습니다. 여기는
/// <see cref="AudioManager"/>를 거치므로 볼륨·거리 설정이 카탈로그 한 곳에서 정해집니다.
/// </para>
/// </remarks>
public static class CombatAudio
{
    /// <summary>터진 자리에서 나는 소리입니다. 거리에 따라 작아집니다.</summary>
    public static void PlayAt(eSfxId id, Vector3 position)
    {
        AppServices services = Services();
        if (services == null) return;

        services.Audio.PlaySfxAt(id, position);
    }

    /// <summary>
    /// 섬광에 맞은 <b>이 클라이언트의</b> 귀를 먹먹하게 합니다.
    /// </summary>
    /// <remarks>
    /// 이명은 터진 자리가 아니라 맞은 사람 귀에서 나므로 위치가 없습니다. 남에게는
    /// 들리지 않고, 그동안 다른 소리가 멀어집니다(<see cref="AudioManager.Deafen"/>).
    /// </remarks>
    public static void Deafen(float seconds)
    {
        AppServices services = Services();
        if (services == null) return;

        services.Audio.Deafen(seconds);
    }

    private static AppServices Services()
    {
        // UnityEngine.Object 는 파괴된 뒤에도 ?. 에 null 로 안 잡힙니다. 명시적으로 뺍니다.
        GameInstance instance = GameInstance.Instance;
        return instance != null ? instance.Services : null;
    }
}
