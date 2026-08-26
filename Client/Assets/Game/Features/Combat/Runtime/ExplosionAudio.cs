using UnityEngine;

/// <summary>
/// 오디오 에셋 없이 폭발음을 재생합니다. 사인 바디음 + 저역통과 노이즈 럼블 + 짧은 크랙으로
/// 첫 사용 시 한 번 합성해 캐싱합니다.
/// </summary>
public static class ExplosionAudio
{
    private const int SampleRate = 44100;
    private const float ClipDuration = 1.6f;

    private static AudioClip _cachedClip;

    public static void Play(Vector3 position, float volume, float pitchScale = 1f)
    {
        AudioClip clip = GetClip();
        if (clip == null)
        {
            return;
        }

        GameObject holder = new GameObject("ExplosionAudio");
        holder.transform.position = position;

        AudioSource source = holder.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume);
        source.pitch = Random.Range(0.88f, 1.1f) * Mathf.Max(0.05f, pitchScale);
        source.spatialBlend = 0.75f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 6f;
        source.maxDistance = 70f;
        source.Play();

        Object.Destroy(holder, clip.length / source.pitch + 0.2f);
    }

    private static AudioClip GetClip()
    {
        if (_cachedClip != null)
        {
            return _cachedClip;
        }

        int sampleCount = Mathf.RoundToInt(SampleRate * ClipDuration);
        float[] samples = new float[sampleCount];

        System.Random random = new System.Random(20260821);
        float lowPassed = 0f;
        float phase = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float time = (float)i / SampleRate;
            float white = (float)(random.NextDouble() * 2.0 - 1.0);

            lowPassed += (white - lowPassed) * 0.05f;

            float frequency = Mathf.Lerp(90f, 28f, Mathf.Clamp01(time / ClipDuration));
            phase += 2f * Mathf.PI * frequency / SampleRate;
            float body = Mathf.Sin(phase);

            float attack = Mathf.Clamp01(time / 0.006f);
            float bodyEnvelope = attack * Mathf.Exp(-time * 3.1f);
            float crackEnvelope = attack * Mathf.Exp(-time * 16f);

            samples[i] = Mathf.Clamp(
                body * bodyEnvelope * 0.75f +
                lowPassed * bodyEnvelope * 2.2f +
                white * crackEnvelope * 0.35f,
                -1f, 1f);
        }

        _cachedClip = AudioClip.Create("ProceduralExplosion", sampleCount, 1, SampleRate, false);
        _cachedClip.SetData(samples, 0);
        return _cachedClip;
    }
}
