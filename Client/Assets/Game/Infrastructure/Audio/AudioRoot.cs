using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// 효과음을 실제로 울리는 곳입니다. <see cref="AudioSource"/>를 풀로 돌립니다.
/// </summary>
/// <remarks>
/// <b>왜 풀인가.</b> 재생마다 <c>GameObject</c>를 만들고 끝나면 지우는 방식이 흔한데,
/// 효과음은 총알·발소리처럼 <b>초당 여러 번</b> 나므로 그때마다 생성·파괴하면 GC 가
/// 계속 돕니다. 미리 몇 개 만들어 돌려 씁니다.
///
/// <b>씬을 넘어 살아남습니다</b>(<c>DontDestroyOnLoad</c>). 씬 전환 소리가 씬과 함께
/// 사라지면 정작 그 순간에 아무것도 안 들립니다.
///
/// <b>믹서 SFX 그룹으로 보냅니다.</b> 설정 화면의 효과음 볼륨이 그 그룹을 줄이므로,
/// 여기를 거치지 않고 각자 <c>AudioSource</c>를 붙이면 <b>볼륨 설정이 안 먹습니다</b> —
/// 지금 <c>ExplosionAudio</c>·<c>DuelArenaMood</c>가 그런 상태입니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class AudioRoot : MonoBehaviour
{
    private const string RootName = "AudioRoot";

    /// <summary>미리 만들어 두는 재생기 수입니다. 모자라면 가장 오래된 것을 뺏습니다.</summary>
    private const int VoiceCount = 12;

    private readonly List<AudioSource> _voices = new List<AudioSource>(VoiceCount);
    private int _next;

    /// <summary>
    /// 배경음악 재생기 둘입니다. 갈아탈 때 <b>한쪽을 올리며 다른 쪽을 내립니다</b> —
    /// 하나로 하면 앞 곡을 끊고 새 곡을 시작하게 되어 뚝 끊기는 소리가 납니다.
    /// </summary>
    private AudioSource _bgmA;
    private AudioSource _bgmB;

    /// <summary>지금 곡이 흐르고 있는 쪽입니다.</summary>
    private AudioSource _bgmActive;

    /// <summary>지금 흐르는 곡의 번호입니다. 같은 곡을 다시 걸면 무시하기 위함입니다.</summary>
    private eBgmId _bgmId = eBgmId.NONE;

    private Coroutine _bgmFade;

    /// <summary>씬에 하나뿐인 재생기입니다. 없으면 만듭니다.</summary>
    public static AudioRoot Instance { get; private set; }

    /// <summary>지금 흐르는 배경음악입니다. 없으면 <see cref="eBgmId.NONE"/> 입니다.</summary>
    public eBgmId CurrentBgm => _bgmId;

    /// <summary>
    /// 재생기를 준비합니다. 이미 있으면 그대로 돌려줍니다.
    /// </summary>
    public static AudioRoot Ensure(AudioMixerGroup sfxGroup, AudioMixerGroup bgmGroup = null)
    {
        if (Instance != null) return Instance;

        var host = new GameObject(RootName);
        DontDestroyOnLoad(host);

        AudioRoot root = host.AddComponent<AudioRoot>();
        root.Build(sfxGroup);
        root.BuildBgm(bgmGroup);
        Instance = root;
        return root;
    }

    /// <summary>
    /// 재생기를 만듭니다.
    /// </summary>
    /// <remarks>
    /// <b>하나씩 자식 오브젝트에 붙입니다.</b> 한 오브젝트에 <see cref="AudioSource"/>를
    /// 여러 개 얹으면 <b>Transform 을 공유</b>해서, 월드 소리 하나가 자리를 옮기는 순간
    /// 그때 울리고 있던 <b>모든 소리가 같이 끌려갑니다</b> — 두 곳에서 동시에 나면 둘 다
    /// 나중 자리에서 들립니다.
    /// </remarks>
    private void Build(AudioMixerGroup sfxGroup)
    {
        for (int index = 0; index < VoiceCount; index++)
        {
            var host = new GameObject("Voice_" + index.ToString("00"));
            host.transform.SetParent(transform, worldPositionStays: false);

            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = sfxGroup;
            source.spatialBlend = 0f;
            _voices.Add(source);
        }
    }

    private void BuildBgm(AudioMixerGroup bgmGroup)
    {
        _bgmA = CreateBgmSource("Bgm_A", bgmGroup);
        _bgmB = CreateBgmSource("Bgm_B", bgmGroup);
        _bgmActive = _bgmA;
    }

    private AudioSource CreateBgmSource(string name, AudioMixerGroup bgmGroup)
    {
        var host = new GameObject(name);
        host.transform.SetParent(transform, worldPositionStays: false);

        var source = host.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = bgmGroup;

        // 배경음악은 어디서 나는 소리가 아닙니다. 3D 로 두면 카메라가 움직일 때마다
        // 좌우로 흔들리고 멀어지면 작아집니다.
        source.spatialBlend = 0f;
        source.volume = 0f;
        return source;
    }

    /// <summary>
    /// 배경음악을 겁니다. 이미 같은 곡이 흐르고 있으면 아무것도 하지 않습니다.
    /// </summary>
    /// <remarks>
    /// <b>같은 곡을 다시 걸어도 처음부터 되감지 않습니다.</b> 페이즈가 바뀔 때마다
    /// 같은 곡을 거는 코드가 흔한데, 그때마다 끊고 다시 시작하면 듣는 쪽에서는 음악이
    /// 계속 버벅입니다.
    /// </remarks>
    public void PlayBgm(eBgmId id, AudioClip clip, float volume, float fadeSeconds, bool loop)
    {
        if (_bgmA == null || _bgmB == null) return;
        if (_bgmId == id && _bgmActive != null && _bgmActive.isPlaying) return;

        AudioSource next = _bgmActive == _bgmA ? _bgmB : _bgmA;
        AudioSource previous = _bgmActive;

        next.clip = clip;
        next.loop = loop;
        next.volume = 0f;
        next.Play();

        _bgmActive = next;
        _bgmId = id;

        StartFade(next, volume, previous, fadeSeconds);
    }

    /// <summary>배경음악을 멈춥니다.</summary>
    public void StopBgm(float fadeSeconds)
    {
        if (_bgmActive == null) return;

        _bgmId = eBgmId.NONE;
        StartFade(null, 0f, _bgmActive, fadeSeconds);
    }

    private void StartFade(
        AudioSource rising, float targetVolume, AudioSource falling, float seconds)
    {
        if (_bgmFade != null) StopCoroutine(_bgmFade);

        if (seconds <= 0f)
        {
            // 즉시 바꿉니다. 페이드 0 을 코루틴으로 돌리면 한 프레임 무음이 생깁니다.
            if (rising != null) rising.volume = targetVolume;
            if (falling != null) { falling.Stop(); falling.volume = 0f; }
            _bgmFade = null;
            return;
        }

        _bgmFade = StartCoroutine(FadeRoutine(rising, targetVolume, falling, seconds));
    }

    private IEnumerator FadeRoutine(
        AudioSource rising, float targetVolume, AudioSource falling, float seconds)
    {
        float fromFalling = falling != null ? falling.volume : 0f;
        float elapsed = 0f;

        while (elapsed < seconds)
        {
            // 게임이 멈춰도(일시정지, 결과 화면) 음악은 흘러야 하므로 unscaled 입니다.
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / seconds);

            if (rising != null) rising.volume = Mathf.Lerp(0f, targetVolume, t);
            if (falling != null) falling.volume = Mathf.Lerp(fromFalling, 0f, t);
            yield return null;
        }

        if (rising != null) rising.volume = targetVolume;
        if (falling != null)
        {
            falling.Stop();
            falling.volume = 0f;
            falling.clip = null;
        }

        _bgmFade = null;
    }

    /// <summary>
    /// 화면 소리입니다. 거리와 무관하게 같은 크기로 들립니다 — UI, 페이즈 전환처럼
    /// "어디서 나는지"가 없는 소리에 씁니다.
    /// </summary>
    public void Play(AudioClip clip, float volume, float pitch)
    {
        AudioSource source = Take();
        if (source == null) return;

        source.transform.localPosition = Vector3.zero;
        source.spatialBlend = 0f;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.Play();
    }

    /// <summary>
    /// 월드 소리입니다. 자리에서 나고 거리에 따라 작아집니다 — 발소리, 총성, 문처럼
    /// "저쪽에서 났다"가 중요한 소리에 씁니다.
    /// </summary>
    public void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch)
    {
        AudioSource source = Take();
        if (source == null) return;

        source.transform.position = position;
        source.spatialBlend = 1f;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.Play();
    }

    /// <summary>
    /// 쓸 재생기를 고릅니다.
    /// </summary>
    /// <remarks>
    /// 놀고 있는 것을 먼저 찾고, 전부 울리는 중이면 <b>가장 오래 전에 시작한 것을
    /// 뺏습니다</b>. 그냥 포기하면 소리가 몰리는 순간(폭발 여러 발)에 정작 중요한
    /// 소리가 안 납니다. 뺏긴 소리는 어차피 다른 소리에 묻힙니다.
    /// </remarks>
    private AudioSource Take()
    {
        if (_voices.Count == 0) return null;

        for (int index = 0; index < _voices.Count; index++)
        {
            AudioSource source = _voices[index];
            if (source != null && !source.isPlaying) return source;
        }

        AudioSource oldest = _voices[_next];
        _next = (_next + 1) % _voices.Count;
        return oldest;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
