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
/// 음악은 <see cref="DuelArenaConfig.MoodMusic"/> 에 넣어 줘야 납니다. 저장소에 올라와
/// 있는 음원이 마을 분위기뿐이라 기본값은 비어 있습니다 — <b>비어 있으면 화면만
/// 바뀌고 소리는 그대로</b>입니다.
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

    private void PlayMusic(DuelArenaConfig config)
    {
        if (config.MoodMusic == null)
        {
            // 음원이 없는 것은 정상입니다(아직 고르지 않음). 조용히 넘어가면 "음악이
            // 왜 안 나오지"를 코드에서 찾게 되므로 한 줄 남깁니다.
            LogPrinter.Log(LogTag.DuelArena, "[DuelArena] 결투 음악이 설정에 없어 화면만 바꿉니다. "
                + "DuelArenaConfig 의 Mood Music 에 넣으면 함께 납니다.");
            return;
        }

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
    }
}
