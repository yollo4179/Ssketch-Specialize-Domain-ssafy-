using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 소리를 담당합니다. 볼륨 설정과 효과음 재생이 여기로 모입니다.
/// </summary>
/// <remarks>
/// <b>효과음은 이 창구로만 냅니다.</b> 각자 <see cref="AudioSource"/>를 붙여 쓰면
/// 믹서 SFX 그룹을 안 거쳐 <b>설정의 효과음 볼륨이 안 먹고</b>, 소리가 몰릴 때 서로를
/// 밀어내는 것도 제어할 수 없습니다.
///
/// 이미 <c>services.Audio</c>로 어디서나 닿으므로 새 배선이 필요 없습니다.
/// </remarks>
public sealed class AudioManager
{
    private readonly AudioMixer _mixer;
    private readonly AudioCatalog _catalog;

    /// <summary>이미 경고한 번호입니다. 같은 소리로 로그를 도배하지 않기 위해서입니다.</summary>
    private readonly HashSet<eSfxId> _warned = new HashSet<eSfxId>();

    public bool IsAvailable => _mixer != null;

    public AudioManager()
    {
        _mixer = Resources.Load<AudioMixer>("GameAudioMixer");
        _catalog = Resources.Load<AudioCatalog>("AudioCatalog");
    }

    /// <summary>
    /// 설정 화면이 정한 볼륨입니다. <see cref="Deafen"/> 이 끝난 뒤 <b>여기로</b>
    /// 돌아옵니다 — 기억해 두지 않으면 먹먹함이 풀릴 때 100%로 되돌아가 버립니다.
    /// </summary>
    private int _bgmPercent = 100;
    private int _sfxPercent = 100;

    public void SetVolumes(int master, int bgm, int sfx)
    {
        _bgmPercent = bgm;
        _sfxPercent = sfx;

        if (_mixer == null) return;
        _mixer.SetFloat("MasterVolume", ToDecibels(master));
        _mixer.SetFloat("BgmVolume", ToDecibels(bgm));
        _mixer.SetFloat("SfxVolume", ToDecibels(sfx));
    }

    /// <summary>
    /// 귀가 먹먹해집니다 — 이명이 울리고 그동안 다른 소리가 멀어집니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 섬광탄에 눈이 먼 사람에게만 부릅니다. <b>이명은 맞은 사람 귀에서 나는 소리</b>라
    /// 거리로 줄지 않고 다른 사람에게 들리지도 않으므로, 월드 소리가 아니라
    /// <see cref="AudioRoot.PlayInEar"/> 로 나갑니다(Master 직행).
    /// </para>
    /// <para>
    /// <b>줄이는 것은 볼륨뿐입니다.</b> 진짜 먹먹함은 고음이 깎이는 것이라 믹서에
    /// 로우패스가 필요한데, 이 프로젝트 믹서에는 그룹 셋과 스냅샷 하나뿐이고 이펙트를
    /// 코드로 추가하는 길이 막혀 있습니다. 볼륨만으로도 "소리가 멀어졌다 돌아온다"는
    /// 읽힙니다 — 로우패스를 넣으려면 믹서 창에서 사람이 한 번 붙여야 합니다.
    /// </para>
    /// </remarks>
    /// <param name="seconds">먹먹함이 유지됐다 회복되기까지의 시간입니다.</param>
    public void Deafen(float seconds)
    {
        if (seconds <= 0f) return;

        AudioRoot root = AudioRoot.Ensure(
            ResolveGroup("SFX"), ResolveGroup("BGM"), ResolveGroup("Master"));
        if (root == null) return;

        AudioClip tone = null;
        float toneVolume = 0.5f;
        if (_catalog != null &&
            _catalog.TryGet(eSfxId.PLAYER_TINNITUS, out AudioCatalog.Entry entry))
        {
            tone = entry.PickClip();
            toneVolume = entry.Volume;
        }

        root.Deafen(tone, toneVolume, seconds, ApplyDuck);
    }

    /// <summary>
    /// 먹먹한 정도를 믹서에 적습니다. <paramref name="strength"/> 는 1이 가장 먹먹하고
    /// 0이 평소입니다.
    /// </summary>
    /// <remarks>
    /// 설정값에서 빼는 방식이라, 먹먹한 도중에 사용자가 볼륨을 바꿔도 그 값을 기준으로
    /// 회복합니다.
    /// </remarks>
    private void ApplyDuck(float strength)
    {
        if (_mixer == null) return;

        // 24dB 는 "거의 안 들림"입니다. 완전히 죽이지 않는 것은, 아무 소리도 없으면
        // 게임이 멈춘 것처럼 느껴지기 때문입니다.
        float duck = 24f * Mathf.Clamp01(strength);
        _mixer.SetFloat("SfxVolume", ToDecibels(_sfxPercent) - duck);
        _mixer.SetFloat("BgmVolume", ToDecibels(_bgmPercent) - duck);
    }

    public static float ToDecibels(int percent)
    {
        int value = Mathf.Clamp(percent, 0, 100);
        return value == 0 ? -80f : 20f * Mathf.Log10(Mathf.Max(value, 1) / 100f);
    }

    /// <summary>
    /// 화면 소리를 냅니다. 거리와 무관하게 같은 크기로 들립니다 — UI, 페이즈 전환처럼
    /// 나는 자리가 없는 소리에 씁니다.
    /// </summary>
    public void PlaySfx(eSfxId id)
    {
        if (!TryResolve(id, out AudioCatalog.Entry entry, out AudioRoot root)) return;
        root.Play(entry.Clip, entry.Volume, Pitch(entry), entry.Priority);
    }

    /// <summary>
    /// 이 번호로 실제로 낼 소리가 있습니까.
    /// </summary>
    /// <remarks>
    /// <b>부르기 전에 물어볼 수 있게 둔 것입니다.</b> 등록되지 않은 번호를 그냥 부르면
    /// 경고 한 줄이 남고 <b>아무 소리도 나지 않는데</b>, 부르는 쪽에 대안이 있는 경우가
    /// 있습니다 — 발소리는 표면별 클립이 아직 없으면 합성 기본음으로 떨어집니다
    /// (<see cref="FootstepPlayer"/>).
    ///
    /// 경고를 남기지 않습니다. 물어보는 것 자체는 잘못이 아닙니다.
    /// </remarks>
    public bool HasSfx(eSfxId id)
    {
        if (id == eSfxId.NONE || _catalog == null) return false;

        return _catalog.TryGet(id, out AudioCatalog.Entry entry) && entry.PickClip() != null;
    }

    /// <summary>
    /// 카탈로그에 적힌 값을 그대로 꺼내 줍니다.
    /// </summary>
    /// <remarks>
    /// <b>스스로 <see cref="AudioSource"/>를 들어야 하는 소리를 위한 창구입니다.</b>
    /// 지금은 연막 지속음 하나뿐입니다 — 루프라서 재생기 풀에 맡길 수 없습니다
    /// (<see cref="SmokeCloudAudio"/>). 그런 경우에도 <b>클립·볼륨·거리는 카탈로그
    /// 한 곳에서</b> 정해야, 소리마다 값이 코드에 흩어지지 않습니다.
    ///
    /// 이 길을 단발 소리에 쓰지 마십시오. 믹서 그룹 배선과 재생기 재사용을 스스로
    /// 챙겨야 하고, 그것이 <see cref="ExplosionAudio"/> 가 볼륨 설정을 못 먹는 이유입니다.
    /// </remarks>
    public bool TryGetSfx(eSfxId id, out AudioClip clip, out float volume,
        out float minDistance, out float maxDistance)
    {
        clip = null;
        volume = 1f;
        minDistance = 1f;
        maxDistance = 500f;

        if (id == eSfxId.NONE || _catalog == null) return false;
        if (!_catalog.TryGet(id, out AudioCatalog.Entry entry)) return false;

        clip = entry.PickClip();
        volume = entry.Volume;
        minDistance = entry.MinDistance;
        maxDistance = entry.MaxDistance;
        return clip != null;
    }

    /// <summary>효과음이 나갈 믹서 그룹입니다. 스스로 재생기를 드는 쪽이 씁니다.</summary>
    public AudioMixerGroup SfxGroup => ResolveGroup("SFX");

    /// <summary>
    /// 월드 소리를 냅니다. 그 자리에서 나고 거리에 따라 작아집니다 — 발소리, 총성,
    /// 문처럼 "저쪽에서 났다"가 중요한 소리에 씁니다.
    /// </summary>
    public void PlaySfxAt(eSfxId id, Vector3 position)
    {
        if (!TryResolve(id, out AudioCatalog.Entry entry, out AudioRoot root)) return;
        root.PlayAt(entry.PickClip(), position, entry.Volume, Pitch(entry),
            entry.MinDistance, entry.MaxDistance, entry.Priority);
    }

    /// <summary>
    /// 배경음악을 겁니다. 이미 같은 곡이 흐르고 있으면 아무것도 하지 않습니다.
    /// </summary>
    /// <remarks>
    /// 페이드 시간과 볼륨, 루프 여부는 카탈로그의 곡마다 정해 둡니다 — 부르는 쪽은
    /// "무엇을 틀지"만 정하면 됩니다.
    /// </remarks>
    public void PlayBgm(eBgmId id)
    {
        if (id == eBgmId.NONE) { StopBgm(); return; }

        if (_catalog == null)
        {
            WarnBgm(id, "Resources 에 AudioCatalog 이 없습니다.");
            return;
        }

        if (!_catalog.TryGetBgm(id, out AudioCatalog.BgmEntry entry))
        {
            WarnBgm(id, "AudioCatalog 에 등록되지 않았습니다.");
            return;
        }

        AudioRoot root = AudioRoot.Ensure(ResolveGroup("SFX"), ResolveGroup("BGM"), ResolveGroup("Master"));
        if (root == null) return;

        root.PlayBgm(id, entry.Clip, entry.Volume, entry.FadeSeconds, entry.Loop);
    }

    /// <summary>배경음악을 멈춥니다.</summary>
    /// <param name="fadeSeconds">사라지는 데 걸리는 시간(초)입니다.</param>
    public void StopBgm(float fadeSeconds = 1f) =>
        AudioRoot.Instance?.StopBgm(fadeSeconds);

    /// <summary>지금 흐르는 배경음악입니다. 없으면 <see cref="eBgmId.NONE"/> 입니다.</summary>
    public eBgmId CurrentBgm =>
        AudioRoot.Instance != null ? AudioRoot.Instance.CurrentBgm : eBgmId.NONE;

    /// <summary>
    /// 울릴 수 있는지 확인하고 필요한 것을 꺼내 옵니다.
    /// </summary>
    /// <remarks>
    /// <b>소리가 없다고 예외를 던지지 않습니다.</b> 효과음 하나가 빠졌다고 플레이가
    /// 멈추는 쪽이 더 나쁩니다. 대신 번호마다 <b>한 번만</b> 경고합니다 — 매 프레임
    /// 나는 소리라면 로그가 초당 수십 줄로 쌓입니다.
    /// </remarks>
    private bool TryResolve(eSfxId id, out AudioCatalog.Entry entry, out AudioRoot root)
    {
        entry = null;
        root = null;
        if (id == eSfxId.NONE) return false;

        if (_catalog == null)
        {
            Warn(id, "Resources 에 AudioCatalog 이 없습니다.");
            return false;
        }

        if (!_catalog.TryGet(id, out entry))
        {
            Warn(id, "AudioCatalog 에 등록되지 않았습니다.");
            return false;
        }

        root = AudioRoot.Ensure(ResolveGroup("SFX"), ResolveGroup("BGM"), ResolveGroup("Master"));
        return root != null;
    }

    private float Pitch(AudioCatalog.Entry entry) =>
        entry.PitchJitter <= 0f
            ? 1f
            : 1f + Random.Range(-entry.PitchJitter, entry.PitchJitter);

    /// <summary>
    /// 효과음을 흘려보낼 믹서 그룹입니다. 못 찾으면 null 이고, 그때는 그룹 없이
    /// 울립니다 — 볼륨 설정은 안 먹지만 소리는 납니다.
    /// </summary>
    private AudioMixerGroup ResolveGroup(string groupName)
    {
        if (_mixer == null) return null;

        AudioMixerGroup[] groups = _mixer.FindMatchingGroups(groupName);
        return groups != null && groups.Length > 0 ? groups[0] : null;
    }

    private readonly HashSet<eBgmId> _warnedBgm = new HashSet<eBgmId>();

    private void WarnBgm(eBgmId id, string reason)
    {
        if (!_warnedBgm.Add(id)) return;
        LogPrinter.LogWarning($"[Audio] {id} 를 재생하지 못했습니다 — {reason}");
    }

    private void Warn(eSfxId id, string reason)
    {
        if (!_warned.Add(id)) return;
        LogPrinter.LogWarning($"[Audio] {id} 를 재생하지 못했습니다 — {reason}");
    }
}
