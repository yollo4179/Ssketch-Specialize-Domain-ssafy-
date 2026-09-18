using UnityEngine;

/// <summary>
/// 결투가 벌어지는 동안 화면과 소리를 불길하게 바꿉니다. 끝나면 되돌립니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>낮밤 컨트롤러를 재웁니다.</b> <see cref="DayNightController"/>는 매 프레임
/// <c>Update</c> 에서 <c>RenderSettings</c> 를 다시 칠합니다. 그래서 값만 바꿔 두면
/// <b>한 프레임 만에 되돌아갑니다</b> — 잠깐 어두워졌다 돌아오는 깜빡임으로만 보입니다.
/// 결투 동안에는 아예 꺼 두고, 끝나면 다시 켭니다. 다시 켜진 컨트롤러가 다음 프레임에
/// 자기 값을 새로 칠하므로 복원은 그쪽이 마무리합니다.
/// </para>
/// <para>
/// <b>마을 전체가 함께 어두워집니다.</b> 지금 바꾸는 것은 전역
/// <c>RenderSettings</c> 라, 결투장에 안 내려간 사람의 화면도 같이 바뀝니다. 구역별로
/// 가르는 장치가 이미 있지만(<see cref="LocalDaylightZone"/>) 여기서는 일부러 전역으로
/// 둡니다 — 결투는 매치의 마지막 순간이고, 구경하는 사람도 같은 긴장을 보는 편이
/// 낫습니다. 그리고 결투가 끝나면 곧바로 엔딩으로 넘어갑니다.
/// </para>
/// <para>
/// 음악은 <see cref="BgmPlan"/>이 <see cref="eBgmId.DEATHMATCH"/>로 정하고
/// <see cref="BgmDirector"/>가 겁니다. 이 컴포넌트가 씬에 있는 동안이 곧 "결투 중"이라,
/// <b>여기서 소리를 직접 틀 필요가 없습니다.</b>
/// <see cref="DuelArenaConfig.MoodMusic"/> 은 카탈로그를 거치지 않고 특정 곡을 시험할 때
/// 쓰는 덮어쓰기이고, 평소에는 비워 둡니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class DuelArenaMood : MonoBehaviour
{
    private DayNightController _dayNight;
    private AudioSource _music;

    private bool _applied;
    private bool _dayNightWasEnabled;

    private Color _savedAmbient;
    private Material _savedSkybox;
    private UnityEngine.Rendering.AmbientMode _savedAmbientMode;
    private bool _savedFog;
    private Color _savedFogColor;
    private FogMode _savedFogMode;
    private float _savedFogDensity;
    private Light _sun;
    private Color _savedSunColor;
    private float _savedSunIntensity;

    /// <summary>
    /// 결투 분위기를 켭니다. 여러 번 불러도 처음 한 번만 먹습니다 — 두 번 저장하면
    /// 되돌릴 원본이 이미 바뀐 값이 됩니다.
    /// </summary>
    public void Apply(DuelArenaConfig config)
    {
        if (_applied || config == null) return;
        _applied = true;

        _dayNight = FindFirstObjectByType<DayNightController>();
        if (_dayNight != null)
        {
            _dayNightWasEnabled = _dayNight.enabled;
            _dayNight.enabled = false;
        }

        _savedAmbient = RenderSettings.ambientLight;
        _savedSkybox = RenderSettings.skybox;
        _savedAmbientMode = RenderSettings.ambientMode;
        _savedFog = RenderSettings.fog;
        _savedFogColor = RenderSettings.fogColor;
        _savedFogMode = RenderSettings.fogMode;
        _savedFogDensity = RenderSettings.fogDensity;

        RenderSettings.ambientLight = config.MoodAmbient;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        if (config.MoodSkybox != null) RenderSettings.skybox = config.MoodSkybox;
        RenderSettings.fog = true;
        RenderSettings.fogColor = config.MoodFogColor;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = config.MoodFogDensity;

        _sun = RenderSettings.sun;
        if (_sun != null)
        {
            _savedSunColor = _sun.color;
            _savedSunIntensity = _sun.intensity;
            _sun.color = config.MoodSunColor;
            _sun.intensity = config.MoodSunIntensity;
        }

        PlayMusic(config);
    }

    /// <summary>원래 분위기로 되돌립니다. 켜지 않았으면 아무것도 하지 않습니다.</summary>
    public void Restore()
    {
        if (!_applied) return;
        _applied = false;

        RenderSettings.ambientLight = _savedAmbient;
        RenderSettings.skybox = _savedSkybox;
        RenderSettings.ambientMode = _savedAmbientMode;
        RenderSettings.fog = _savedFog;
        RenderSettings.fogColor = _savedFogColor;
        RenderSettings.fogMode = _savedFogMode;
        RenderSettings.fogDensity = _savedFogDensity;

        if (_sun != null)
        {
            _sun.color = _savedSunColor;
            _sun.intensity = _savedSunIntensity;
        }

        if (_music != null) _music.Stop();

        // 마지막에 켭니다. 켜진 컨트롤러가 다음 프레임에 자기 값을 새로 칠하므로,
        // 위에서 되돌린 값은 그때까지의 한 프레임을 메우는 몫입니다.
        if (_dayNight != null) _dayNight.enabled = _dayNightWasEnabled;
    }

    private void OnDestroy() => Restore();

    /// <summary>
    /// 결투 음악을 겁니다.
    /// </summary>
    /// <remarks>
    /// <b>평소에는 아무것도 하지 않습니다.</b> 결투 곡은 <see cref="BgmPlan"/>이
    /// <see cref="eBgmId.DEATHMATCH"/>로 정하고 <see cref="BgmDirector"/>가 겁니다 —
    /// 이 컴포넌트가 씬에 있는 동안이 곧 "결투 중"입니다. 그쪽을 거치면 크로스페이드가
    /// 걸리고, 결투가 끝나 무대가 사라지면 다음 곡으로 저절로 돌아갑니다.
    ///
    /// 여기서 <see cref="AudioSource"/>를 따로 만들어 틀면 <b>두 곡이 겹칩니다</b> —
    /// 배경음악은 계속 흐르는 채로 그 위에 결투 곡이 얹힙니다.
    ///
    /// <see cref="DuelArenaConfig.MoodMusic"/>이 채워져 있을 때만 예전처럼 직접 틉니다.
    /// 카탈로그를 거치지 않고 특정 곡을 시험해 보고 싶을 때를 위한 <b>덮어쓰기</b>이고,
    /// 그때는 배경음악을 멈춰 겹치지 않게 합니다.
    /// </remarks>
    private void PlayMusic(DuelArenaConfig config)
    {
        if (config.MoodMusic == null) return;

        // 덮어쓰기 경로입니다. 배경음악을 먼저 멈춰야 두 곡이 겹치지 않습니다.
        AudioRoot.Instance?.StopBgm(0.4f);

        if (_music == null)
        {
            _music = gameObject.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.loop = true;

            // 결투장은 넓고 사람이 움직이므로 거리로 줄어들면 안 됩니다.
            _music.spatialBlend = 0f;
        }

        _music.clip = config.MoodMusic;
        _music.volume = config.MoodMusicVolume;
        _music.Play();

        LogPrinter.Log(LogTag.DuelArena,
            "[DuelArena] DuelArenaConfig 의 Mood Music 으로 덮어씁니다. 평소에는 비워 두면 "
            + "BgmDirector 가 eBgmId.DEATHMATCH 를 크로스페이드로 겁니다.");
    }
}
