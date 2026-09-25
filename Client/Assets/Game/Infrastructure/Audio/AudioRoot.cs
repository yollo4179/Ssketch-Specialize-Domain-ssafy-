using System;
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

    /// <summary>
    /// 미리 만들어 두는 재생기 수입니다. 모자라면 <b>자기보다 덜 중요한 것</b>을 뺏습니다
    /// (<see cref="Take"/>).
    /// </summary>
    /// <remarks>
    /// 12개였을 때 넷이 풀숲을 뛰면 발소리만으로 다 찼습니다. 재생기 하나는 꺼져 있는
    /// 동안 비용이 없으므로 넉넉히 둡니다.
    /// </remarks>
    private const int VoiceCount = 24;

    /// <summary>
    /// 이 값보다 덜 중요한(숫자가 크거나 같은) 소리는 "깔리는 소리"로 봅니다 —
    /// 발소리·풀숲 스침이 여기 듭니다.
    /// </summary>
    private const int AmbientPriority = 200;

    /// <summary>깔리는 소리가 한 번에 차지할 수 있는 재생기 수입니다.</summary>
    /// <remarks>
    /// 넷을 넘겨도 사람 귀에는 "여럿이 뛰고 있다"로 똑같이 들립니다. 대신 남은 재생기가
    /// 총성·폭발음 몫으로 남습니다.
    /// </remarks>
    private const int MaxAmbientVoices = 4;

    private readonly List<AudioSource> _voices = new List<AudioSource>(VoiceCount);

    /// <summary>재생기마다 지금 울리고 있는 소리의 중요도입니다.</summary>
    private readonly List<int> _voicePriorities = new List<int>(VoiceCount);

    /// <summary>재생기마다 소리가 시작된 시각입니다. 같은 중요도면 오래된 쪽을 뺏습니다.</summary>
    private readonly List<float> _voiceStartedAt = new List<float>(VoiceCount);

    /// <summary>
    /// 배경음악 재생기 둘입니다. 갈아탈 때 <b>한쪽을 올리며 다른 쪽을 내립니다</b> —
    /// 하나로 하면 앞 곡을 끊고 새 곡을 시작하게 되어 뚝 끊기는 소리가 납니다.
    /// </summary>
    private AudioSource _bgmA;
    private AudioSource _bgmB;

    /// <summary>
    /// 귀에서 나는 소리(이명) 전용 재생기입니다. <b>Master 로 바로 나갑니다</b> —
    /// <see cref="PlayInEar"/> 참고.
    /// </summary>
    private AudioSource _ear;

    /// <summary>먹먹함이 회복되는 동안 도는 코루틴입니다.</summary>
    private Coroutine _deafen;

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
    public static AudioRoot Ensure(
        AudioMixerGroup sfxGroup, AudioMixerGroup bgmGroup = null,
        AudioMixerGroup masterGroup = null)
    {
        if (Instance != null) return Instance;

        var host = new GameObject(RootName);
        DontDestroyOnLoad(host);

        AudioRoot root = host.AddComponent<AudioRoot>();
        root.Build(sfxGroup);
        root.BuildBgm(bgmGroup);
        root.BuildEar(masterGroup);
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

            // 3D 거리는 여기서 정하지 않습니다. 한때 풀 전체를 4m·60m 로 박아 두었는데
            // (Unity 기본값 1m·500m 가 발소리에 맞지 않아서), 그러면 <b>폭발음도 60m 에서
            // 끊깁니다</b>. 지금은 카탈로그 항목마다 지정하고 PlayAt 이 매번 덮어씁니다
            // (AudioCatalog.Entry.MinDistance 머리말 참고).
            _voices.Add(source);

            // 재생기와 같은 길이로 나란히 둡니다. 인덱스가 곧 재생기 번호입니다.
            _voicePriorities.Add(int.MaxValue);
            _voiceStartedAt.Add(0f);
        }
    }

    private void BuildBgm(AudioMixerGroup bgmGroup)
    {
        _bgmA = CreateBgmSource("Bgm_A", bgmGroup);
        _bgmB = CreateBgmSource("Bgm_B", bgmGroup);
        _bgmActive = _bgmA;
    }

    /// <summary>
    /// 이명 재생기를 만듭니다. 그룹은 <b>Master</b> 입니다.
    /// </summary>
    /// <remarks>
    /// 그룹을 주지 않으면(<c>null</c>) 믹서를 아예 안 타서 <b>설정의 마스터 볼륨도
    /// 안 먹습니다</b>. 소리를 줄여 둔 사람 귀에 이명만 크게 울리면 안 됩니다.
    /// </remarks>
    private void BuildEar(AudioMixerGroup masterGroup)
    {
        var host = new GameObject("Ear");
        host.transform.SetParent(transform, worldPositionStays: false);

        _ear = host.AddComponent<AudioSource>();
        _ear.playOnAwake = false;
        _ear.loop = false;
        _ear.spatialBlend = 0f;
        _ear.outputAudioMixerGroup = masterGroup;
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
    public void Play(AudioClip clip, float volume, float pitch, int priority = 128)
    {
        AudioSource source = Take(priority);
        if (source == null) return;

        source.priority = Mathf.Clamp(priority, 0, 255);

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
    public void PlayAt(AudioClip clip, Vector3 position, float volume, float pitch,
        float minDistance, float maxDistance, int priority = 128)
    {
        AudioSource source = Take(priority);
        if (source == null) return;

        // Unity 자체 가상 보이스 제한에도 같은 값을 넘깁니다. 방향이 같습니다(작을수록 중요).
        source.priority = Mathf.Clamp(priority, 0, 255);

        source.transform.position = position;
        source.spatialBlend = 1f;
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;

        // 거리는 <b>소리마다</b> 다릅니다. 재생기는 돌려 쓰는 풀이라 지난 소리의 값이
        // 남아 있으므로 매번 덮어씁니다 — 안 덮으면 폭발 뒤에 난 발소리가 폭발의
        // 사거리로 들립니다.
        source.minDistance = minDistance > 0f ? minDistance : 1f;
        source.maxDistance = maxDistance > minDistance ? maxDistance : minDistance + 1f;

        source.Play();
    }

    /// <summary>
    /// 귀에서 나는 소리입니다 — 섬광탄의 이명.
    /// </summary>
    /// <remarks>
    /// <b>SFX 그룹을 타지 않고 Master 로 바로 나갑니다.</b> 이명이 울리는 동안 다른 소리를
    /// 줄이는데(<see cref="AudioManager.Deafen"/>는 <c>SfxVolume</c>·<c>BgmVolume</c>을
    /// 낮춥니다), 같은 그룹에 있으면 이명도 같이 줄어 아무 일도 일어나지 않습니다.
    ///
    /// 재생기도 풀에서 꺼내지 않고 <b>전용으로 하나</b> 둡니다. 풀을 쓰면 이명이 우는
    /// 동안 다른 소리가 그 자리를 뺏어 갈 수 있습니다.
    ///
    /// 2D 입니다. 터진 자리가 아니라 듣는 사람의 귀에서 나므로 거리로 줄지 않습니다.
    /// </remarks>
    public void PlayInEar(AudioClip clip, float volume)
    {
        if (_ear == null || clip == null) return;

        _ear.Stop();
        _ear.clip = clip;
        _ear.volume = volume;
        _ear.pitch = 1f;
        _ear.Play();
    }

    /// <summary>이명을 끊습니다. 다음 섬광이 겹칠 때 앞의 소리를 정리합니다.</summary>
    public void StopEar()
    {
        if (_ear != null) _ear.Stop();
    }

    /// <summary>
    /// 귀가 먹먹해집니다 — 이명이 울리는 동안 다른 소리를 줄였다 되돌립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 줄이는 일 자체는 <paramref name="applyDuck"/> 가 합니다(믹서 파라미터를 아는 것은
    /// <see cref="AudioManager"/> 쪽입니다). 여기서는 <b>시간만</b> 셉니다 — 코루틴을
    /// 돌릴 수 있는 <c>MonoBehaviour</c> 가 여기뿐입니다.
    /// </para>
    /// <para>
    /// <b>끝의 절반에 걸쳐 돌아옵니다.</b> 한 번에 되돌리면 소리가 뚝 켜져 "버그로 잠깐
    /// 음소거됐다"처럼 들립니다. 서서히 돌아와야 귀가 회복되는 것으로 읽힙니다.
    /// </para>
    /// <para>
    /// 게임이 멈춰도(일시정지·결과 화면) 회복은 흘러야 하므로 unscaled 입니다.
    /// </para>
    /// </remarks>
    public void Deafen(AudioClip tone, float toneVolume, float seconds, Action<float> applyDuck)
    {
        if (seconds <= 0f) return;

        if (_deafen != null) StopCoroutine(_deafen);
        _deafen = StartCoroutine(DeafenRoutine(tone, toneVolume, seconds, applyDuck));
    }

    private IEnumerator DeafenRoutine(
        AudioClip tone, float toneVolume, float seconds, Action<float> applyDuck)
    {
        if (tone != null) PlayInEar(tone, toneVolume);
        if (applyDuck != null) applyDuck(1f);

        float elapsed = 0f;
        float recoverFrom = seconds * 0.5f;

        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;

            float strength = elapsed <= recoverFrom
                ? 1f
                : 1f - Mathf.Clamp01((elapsed - recoverFrom) / Mathf.Max(0.01f, seconds - recoverFrom));

            if (applyDuck != null) applyDuck(strength);
            if (_ear != null && _ear.isPlaying) _ear.volume = toneVolume * strength;

            yield return null;
        }

        if (applyDuck != null) applyDuck(0f);
        StopEar();
        _deafen = null;
    }

    /// <summary>
    /// 쓸 재생기를 고릅니다.
    /// </summary>
    /// <remarks>
    /// 놀고 있는 것을 먼저 찾고, 전부 울리는 중이면 <b>가장 오래 전에 시작한 것을
    /// 뺏습니다</b>. 그냥 포기하면 소리가 몰리는 순간(폭발 여러 발)에 정작 중요한
    /// 소리가 안 납니다. 뺏긴 소리는 어차피 다른 소리에 묻힙니다.
    /// </remarks>
    private AudioSource Take(int priority)
    {
        if (_voices.Count == 0) return null;

        // 발소리·스침이 풀을 통째로 차지하지 못하게 막습니다. 여럿이 풀숲을 뛰면 이
        // 부류만으로 열두 개가 차고, 그러면 총성이 설 자리가 없습니다. 몇 개가 빠져도
        // 발소리는 어차피 연속으로 나므로 귀에 띄지 않습니다.
        if (priority >= AmbientPriority && CountPlaying(AmbientPriority) >= MaxAmbientVoices)
            return null;

        for (int index = 0; index < _voices.Count; index++)
        {
            AudioSource source = _voices[index];
            if (source != null && !source.isPlaying) return Claim(index, priority);
        }

        // 자기보다 <b>덜 중요한</b> 것 중 가장 덜 중요한 것을 뺏습니다. 같은 중요도끼리는
        // 오래된 쪽입니다.
        int victim = -1;
        int victimPriority = priority;
        float victimStartedAt = float.MaxValue;

        for (int index = 0; index < _voices.Count; index++)
        {
            if (_voices[index] == null) continue;

            int candidate = _voicePriorities[index];
            if (candidate < victimPriority) continue;
            if (candidate == victimPriority && _voiceStartedAt[index] >= victimStartedAt) continue;

            victim = index;
            victimPriority = candidate;
            victimStartedAt = _voiceStartedAt[index];
        }

        // 전부 나보다 중요하면 <b>이 소리는 내지 않습니다.</b> 중요한 소리를 끊는 것보다
        // 덜 중요한 소리 하나가 빠지는 쪽이 낫습니다.
        return victim < 0 ? null : Claim(victim, priority);
    }

    private AudioSource Claim(int index, int priority)
    {
        _voicePriorities[index] = priority;
        _voiceStartedAt[index] = Time.unscaledTime;
        return _voices[index];
    }

    /// <summary>지금 울리고 있는 것 중 이 중요도보다 덜 중요한(숫자가 크거나 같은) 수입니다.</summary>
    private int CountPlaying(int priorityAtLeast)
    {
        int count = 0;
        for (int index = 0; index < _voices.Count; index++)
        {
            AudioSource source = _voices[index];
            if (source != null && source.isPlaying && _voicePriorities[index] >= priorityAtLeast)
                count++;
        }
        return count;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
