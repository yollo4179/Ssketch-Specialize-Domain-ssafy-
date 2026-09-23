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

        /// <summary>
        /// 같은 소리의 <b>변형 클립들</b>입니다. 비어 있으면 <see cref="_clip"/> 하나만 씁니다.
        /// </summary>
        /// <remarks>
        /// <b>음높이 흔들기만으로는 부족한 소리가 있습니다.</b> 발소리처럼 1초에 두 번씩
        /// 나는 소리는 같은 파형이 반복되는 것이 그대로 들려, 이른바 기관총 소리가 됩니다.
        /// 음원 팩은 표면마다 10~50개 변형을 주므로 그중 몇 개를 넣고 매 재생마다 하나를
        /// 고릅니다.
        ///
        /// <b>기존 항목을 건드리지 않습니다.</b> 이 배열이 비면 예전처럼 <see cref="_clip"/>
        /// 을 씁니다 — 이미 등록된 소리들의 직렬화 값을 옮길 필요가 없습니다.
        /// </remarks>
        [Tooltip("변형 클립. 비우면 위의 단일 클립을 씁니다. 매 재생마다 무작위로 하나 고릅니다.")]
        [SerializeField] private AudioClip[] _clips;

        [Tooltip("이 소리의 기본 크기입니다. 클립마다 녹음 레벨이 달라, 믹서 볼륨을 "
            + "건드리지 않고 여기서 맞춥니다.")]
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;

        [Tooltip("재생마다 음높이를 이만큼 위아래로 흔듭니다. 같은 소리가 연속으로 날 때 "
            + "기계처럼 들리는 것을 막습니다. 0이면 흔들지 않습니다.")]
        [SerializeField, Range(0f, 0.5f)] private float _pitchJitter = 0.05f;

        /// <summary>
        /// 3D 로 낼 때 <b>이 거리까지는 최대 크기</b>로 들립니다(m).
        /// </summary>
        /// <remarks>
        /// <b>소리마다 달라야 합니다.</b> 한때 재생기 풀에 1m·500m 를 박아 두었는데, 1m 는
        /// 3인칭 카메라가 캐릭터 뒤 4~6m 에 있어 <b>내 발소리가 나에게 안 들리는</b> 값이고,
        /// 500m 는 <b>지도 반대편 발소리까지</b> 들리게 합니다. 그래서 한동안 풀 전체를
        /// 4m·60m 로 바꿔 두었는데, 그러면 폭발음도 60m 에서 끊깁니다.
        ///
        /// 지금은 항목마다 지정합니다 — 발소리는 4·60, 폭발은 더 멀리 둘 수 있습니다.
        /// 기본값은 Unity 기본값과 같아서, 값을 넣지 않은 기존 항목의 동작이 바뀌지 않습니다.
        /// </remarks>
        [Tooltip("3D 재생 시 이 거리까지 최대 크기(m). 2D 재생에는 영향이 없습니다.")]
        [SerializeField, Min(0.01f)] private float _minDistance = 1f;

        [Tooltip("3D 재생 시 이 거리에서 완전히 안 들립니다(m).")]
        [SerializeField, Min(0.02f)] private float _maxDistance = 500f;

        /// <summary>
        /// 소리가 몰릴 때 누가 살아남는지입니다. <b>작을수록 중요합니다</b>(0~255).
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>왜 필요한가.</b> 재생기는 열두 개뿐인 풀이라 다 차면 누군가를 뺏어야 합니다.
        /// 예전에는 <b>가장 오래된 것</b>을 뺏었는데, 발소리는 초당 여러 번 나므로 풀을
        /// 채우고 총성·폭발음을 밀어냈습니다 — 풀숲을 뛰면서 쏘면 발사음이 묻혔습니다.
        /// </para>
        /// <para>
        /// 이제 <see cref="AudioRoot"/> 가 <b>자기보다 덜 중요한 소리만</b> 뺏습니다.
        /// 뺏을 것이 없으면 그 소리는 나지 않습니다 — 발소리 한 번이 빠지는 것은 아무도
        /// 모르지만, 총성이 빠지면 판이 바뀝니다.
        /// </para>
        /// <para>
        /// 기준값: 전투 20~40, UI 60, 상호작용 100, 발소리 200, 스침 220.
        /// Unity 의 <see cref="AudioSource.priority"/> 와 같은 방향(작을수록 중요)이라
        /// 그 값으로도 그대로 넘깁니다.
        /// </para>
        /// </remarks>
        [Tooltip("소리가 몰릴 때의 중요도입니다. 작을수록 중요합니다(0~255). "
            + "전투 20~40, UI 60, 발소리 200 정도를 씁니다.")]
        [SerializeField, Range(0, 255)] private int _priority = 128;

        public eSfxId Id => _id;
        public AudioClip Clip => _clip;
        public float Volume => _volume;
        public float PitchJitter => _pitchJitter;
        public float MinDistance => _minDistance;
        public float MaxDistance => _maxDistance;
        public int Priority => _priority;

        /// <summary>
        /// 이번에 낼 클립입니다. 변형이 있으면 그중 무작위, 없으면 단일 클립입니다.
        /// </summary>
        /// <remarks>
        /// 배열에 빈 칸(null)이 섞여 있어도 넘어갑니다 — 인스펙터에서 크기만 늘려 두고
        /// 아직 채우지 않은 상태가 흔합니다. 전부 비어 있으면 단일 클립으로 물러납니다.
        /// </remarks>
        public AudioClip PickClip()
        {
            if (_clips == null || _clips.Length == 0) return _clip;

            int usable = 0;
            for (int index = 0; index < _clips.Length; index++)
                if (_clips[index] != null) usable++;

            if (usable == 0) return _clip;

            int chosen = Random.Range(0, usable);
            for (int index = 0; index < _clips.Length; index++)
            {
                if (_clips[index] == null) continue;
                if (chosen == 0) return _clips[index];
                chosen--;
            }

            return _clip;
        }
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
