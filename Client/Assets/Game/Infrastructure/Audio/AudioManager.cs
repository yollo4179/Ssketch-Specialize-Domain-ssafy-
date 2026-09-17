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

    public void SetVolumes(int master, int bgm, int sfx)
    {
        if (_mixer == null) return;
        _mixer.SetFloat("MasterVolume", ToDecibels(master));
        _mixer.SetFloat("BgmVolume", ToDecibels(bgm));
        _mixer.SetFloat("SfxVolume", ToDecibels(sfx));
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
        root.Play(entry.Clip, entry.Volume, Pitch(entry));
    }

    /// <summary>
    /// 월드 소리를 냅니다. 그 자리에서 나고 거리에 따라 작아집니다 — 발소리, 총성,
    /// 문처럼 "저쪽에서 났다"가 중요한 소리에 씁니다.
    /// </summary>
    public void PlaySfxAt(eSfxId id, Vector3 position)
    {
        if (!TryResolve(id, out AudioCatalog.Entry entry, out AudioRoot root)) return;
        root.PlayAt(entry.Clip, position, entry.Volume, Pitch(entry));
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

        AudioRoot root = AudioRoot.Ensure(ResolveGroup("SFX"), ResolveGroup("BGM"));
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

        root = AudioRoot.Ensure(ResolveGroup("SFX"), ResolveGroup("BGM"));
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
