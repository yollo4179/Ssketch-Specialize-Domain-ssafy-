using UnityEngine;

/// <summary>
/// 연막이 피어 있는 동안 "쉭—" 소리를 깔아 줍니다. 구름이 커지면 소리도 커지고,
/// 걷히면 함께 잦아듭니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>연막 오브젝트의 자식으로 따로 삽니다.</b> <see cref="SmokeCloud"/> 는 판정이
/// 끝나는 순간 자기 컴포넌트를 꺼 버리는데(남은 연기가 걷히는 동안 사람을 가리면 안
/// 되므로), 같은 컴포넌트에 소리를 얹으면 그 순간 소리도 멈춰 <b>아직 연기가 보이는데
/// 조용해집니다</b>. 따로 두면 꺼진 뒤에도 잦아드는 동안 계속 울립니다.
/// </para>
/// <para>
/// <b>재생기 풀을 쓰지 않습니다.</b> <see cref="AudioRoot"/> 의 풀은 단발용이라, 루프를
/// 맡기면 연막이 걷힐 때까지 재생기 하나가 묶여 다른 소리를 밀어냅니다. 대신 클립·볼륨·
/// 거리는 <see cref="AudioManager.TryGetSfx"/> 로 카탈로그에서 받아 옵니다 — 값이 코드에
/// 흩어지지 않게 합니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class SmokeCloudAudio : MonoBehaviour
{
    private AudioSource _source;
    private float _targetVolume;
    private float _spawnedAt;
    private float _expandSeconds = 1f;

    private bool _fading;
    private float _fadeStartedAt;
    private float _fadeSeconds;
    private float _fadeFromVolume;

    /// <summary>
    /// 연막에 소리를 붙입니다. 클립이 없으면 아무것도 만들지 않습니다.
    /// </summary>
    /// <param name="cloud">연막 오브젝트입니다. 이 밑에 자식으로 붙습니다.</param>
    /// <param name="expandSeconds">구름이 최대 반경까지 퍼지는 시간입니다. 소리도 같은 속도로 커집니다.</param>
    public static SmokeCloudAudio Attach(Transform cloud, float expandSeconds)
    {
        if (cloud == null) return null;

        GameInstance instance = GameInstance.Instance;
        AppServices services = instance != null ? instance.Services : null;
        if (services == null) return null;

        if (!services.Audio.TryGetSfx(eSfxId.WEAPON_SMOKE_LOOP,
                out AudioClip clip, out float volume,
                out float minDistance, out float maxDistance))
        {
            return null;
        }

        var host = new GameObject("SmokeCloudAudio");
        host.transform.SetParent(cloud, worldPositionStays: false);

        var audio = host.AddComponent<SmokeCloudAudio>();
        audio._targetVolume = volume;
        audio._spawnedAt = Time.time;
        audio._expandSeconds = Mathf.Max(0.01f, expandSeconds);

        AudioSource source = host.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.outputAudioMixerGroup = services.Audio.SfxGroup;
        source.volume = 0f;

        // 연막마다 다른 지점에서 시작합니다. 같은 자리에서 시작하면 두 개가 겹칠 때
        // 한 소리처럼 뭉쳐 들립니다.
        source.time = Random.Range(0f, clip.length);
        source.Play();

        audio._source = source;
        return audio;
    }

    /// <summary>연막이 걷히기 시작했습니다. 남은 시간에 걸쳐 잦아듭니다.</summary>
    public void BeginFade(float seconds)
    {
        if (_fading) return;

        _fading = true;
        _fadeStartedAt = Time.time;
        _fadeSeconds = Mathf.Max(0.2f, seconds);
        _fadeFromVolume = _source != null ? _source.volume : 0f;
    }

    private void Update()
    {
        if (_source == null) return;

        if (!_fading)
        {
            // 퍼지는 속도에 맞춰 커집니다. 처음부터 최대 크기로 나오면 "이미 다 퍼진
            // 연막"처럼 들려, 눈에 보이는 구름과 어긋납니다.
            float grown = Mathf.Clamp01((Time.time - _spawnedAt) / _expandSeconds);
            _source.volume = _targetVolume * grown;
            return;
        }

        float t = Mathf.Clamp01((Time.time - _fadeStartedAt) / _fadeSeconds);
        _source.volume = Mathf.Lerp(_fadeFromVolume, 0f, t);

        if (t < 1f) return;

        _source.Stop();
        Destroy(gameObject);
    }
}
