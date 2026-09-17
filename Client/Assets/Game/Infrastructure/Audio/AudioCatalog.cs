using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 효과음 번호(<see cref="eSfxId"/>)와 실제 클립을 잇는 표입니다.
/// </summary>
/// <remarks>
/// <see cref="PrefabCatalog"/>과 같은 관례입니다 — 코드는 번호만 알고, 무엇이 울릴지는
/// 이 에셋이 정합니다.
///
/// <b>없는 항목에 예외를 던지지 않습니다.</b> 프리팹은 없으면 화면이 비어 눈에 띄지만,
/// 효과음은 없어도 게임이 그대로 굴러갑니다. 소리 하나가 빠졌다고 플레이가 멈추는 쪽이
/// 더 나쁩니다. 대신 <see cref="AudioManager"/>가 <b>번호마다 한 번만</b> 경고를
/// 남깁니다 — 매 프레임 나는 소리라면 로그가 초당 수십 줄로 쌓입니다.
/// </remarks>
[CreateAssetMenu(
    fileName = "AudioCatalog",
    menuName = "Game/Audio/Audio Catalog")]
public sealed class AudioCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class Entry
    {
        [SerializeField] private eSfxId _id = eSfxId.NONE;
        [SerializeField] private AudioClip _clip;

        [Tooltip("이 소리의 기본 크기입니다. 클립마다 녹음 레벨이 달라, 믹서 볼륨을 "
            + "건드리지 않고 여기서 맞춥니다.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;

        [Tooltip("재생마다 음높이를 이만큼 위아래로 흔듭니다. 같은 소리가 연속으로 날 때 "
            + "기계처럼 들리는 것을 막습니다. 0이면 흔들지 않습니다.")]
        [SerializeField, Range(0f, 0.5f)] private float _pitchJitter = 0.05f;

        public eSfxId Id => _id;
        public AudioClip Clip => _clip;
        public float Volume => _volume;
        public float PitchJitter => _pitchJitter;
    }

    /// <summary>
    /// 배경음악 한 곡입니다.
    /// </summary>
    /// <remarks>
    /// 효과음과 달리 <b>음높이를 흔들지 않습니다</b> — 곡이 미묘하게 어긋나게 들립니다.
    /// 대신 곡마다 도입부 길이가 달라 <b>페이드 시간</b>을 따로 둡니다.
    /// </remarks>
    [System.Serializable]
    public sealed class BgmEntry
    {
        [SerializeField] private eBgmId _id = eBgmId.NONE;
        [SerializeField] private AudioClip _clip;

        [Tooltip("이 곡의 기본 크기입니다. 곡마다 마스터링 레벨이 달라 여기서 맞춥니다.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 0.6f;

        [Tooltip("이 곡으로 갈아탈 때 걸리는 시간(초)입니다. 0이면 즉시 바뀝니다.")]
        [SerializeField, Range(0f, 8f)] private float _fadeSeconds = 1.5f;

        [Tooltip("끝나면 처음부터 다시 흐릅니다. 배경음악은 보통 켭니다.")]
        [SerializeField] private bool _loop = true;

        public eBgmId Id => _id;
        public AudioClip Clip => _clip;
        public float Volume => _volume;
        public float FadeSeconds => _fadeSeconds;
        public bool Loop => _loop;
    }

    [Header("효과음")]
    [SerializeField] private List<Entry> _entries = new List<Entry>();

    [Header("배경음악")]
    [SerializeField] private List<BgmEntry> _bgmEntries = new List<BgmEntry>();

    private Dictionary<eSfxId, Entry> _byId;
    private Dictionary<eBgmId, BgmEntry> _bgmById;

    /// <summary>번호에 해당하는 항목입니다. 없으면 false 입니다.</summary>
    public bool TryGet(eSfxId id, out Entry entry)
    {
        entry = null;
        if (id == eSfxId.NONE) return false;

        Initialize();
        return _byId.TryGetValue(id, out entry);
    }

    /// <summary>번호에 해당하는 곡입니다. 없으면 false 입니다.</summary>
    public bool TryGetBgm(eBgmId id, out BgmEntry entry)
    {
        entry = null;
        if (id == eBgmId.NONE) return false;

        InitializeBgm();
        return _bgmById.TryGetValue(id, out entry);
    }

    private void InitializeBgm()
    {
        if (_bgmById != null) return;

        _bgmById = new Dictionary<eBgmId, BgmEntry>(_bgmEntries.Count);
        for (int index = 0; index < _bgmEntries.Count; index++)
        {
            BgmEntry entry = _bgmEntries[index];
            if (entry == null || entry.Id == eBgmId.NONE) continue;

            if (entry.Clip == null)
            {
                LogPrinter.LogWarning(
                    $"[Audio] AudioCatalog 의 {entry.Id} 에 곡이 비어 있습니다.", this);
                continue;
            }

            if (_bgmById.ContainsKey(entry.Id))
            {
                LogPrinter.LogWarning(
                    $"[Audio] AudioCatalog 에 {entry.Id} 가 두 번 있습니다. "
                    + "먼저 등록된 것을 씁니다.", this);
                continue;
            }

            _bgmById.Add(entry.Id, entry);
        }
    }

    private void Initialize()
    {
        if (_byId != null) return;

        _byId = new Dictionary<eSfxId, Entry>(_entries.Count);
        for (int index = 0; index < _entries.Count; index++)
        {
            Entry entry = _entries[index];
            if (entry == null || entry.Id == eSfxId.NONE) continue;

            if (entry.Clip == null)
            {
                LogPrinter.LogWarning(
                    $"[Audio] AudioCatalog 의 {entry.Id} 에 클립이 비어 있습니다.", this);
                continue;
            }

            // 같은 번호가 두 번 들어오면 뒤엣것이 조용히 이깁니다. 어느 쪽이 울릴지
            // 헷갈리므로 먼저 들어온 것을 남기고 알립니다.
            if (_byId.ContainsKey(entry.Id))
            {
                LogPrinter.LogWarning(
                    $"[Audio] AudioCatalog 에 {entry.Id} 가 두 번 있습니다. "
                    + "먼저 등록된 것을 씁니다.", this);
                continue;
            }

            _byId.Add(entry.Id, entry);
        }
    }

#if UNITY_EDITOR
    /// <summary>에디터에서 항목을 고치면 표를 다시 만듭니다.</summary>
    private void OnValidate()
    {
        _byId = null;
        _bgmById = null;
    }
#endif
}
