using UnityEngine;
using UnityEngine.Audio;

public sealed class AudioManager
{
    private readonly AudioMixer _mixer;
    public bool IsAvailable => _mixer != null;

    public AudioManager()
    {
        _mixer = Resources.Load<AudioMixer>("GameAudioMixer");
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
}
