using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 연막이 피어 있는 동안 깔리는 "쉭—" 소리를 합성해 넣습니다. <b>이어 붙여도 티가 나지
/// 않는 루프</b>입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>팩의 폭발음을 루프로 돌릴 수 없어서 만듭니다.</b> `Epic Toon FX` 의 가스 소리는
/// 0.58초짜리 단발이라 반복하면 "퍽퍽퍽" 하고 뜁니다. 지속음은 <b>끝과 시작이 이어져야</b>
/// 하는데, 그런 클립은 팩에 없습니다.
/// </para>
/// <para>
/// <b>소리의 정체는 대역 제한 노이즈입니다.</b> 실제 연막의 쉭 소리도 넓은 대역의 잡음이라
/// 노이즈를 걸러 쓰면 거의 같습니다. 여기에 아주 느린 크기 흔들림을 얹어 "뭉게뭉게"
/// 움직이는 느낌을 만듭니다 — 크기가 일정하면 기계 환풍기처럼 들립니다.
/// </para>
/// <para>
/// <b>끝의 0.4초를 앞의 0.4초와 겹쳐</b> 이어 붙습니다. 그냥 자르면 이음매에서 "딱"
/// 소리가 납니다.
/// </para>
/// </remarks>
public static class SmokeHissClipBuilder
{
    private const int SampleRate = 44100;
    private const string OutputFolder = "Assets/Game/Shared/Audio/SFX/Combat";
    private const string ClipName = "Smoke_Hiss_Loop";

    /// <summary>루프 길이(초)입니다. 짧으면 반복이 귀에 잡힙니다.</summary>
    private const float Seconds = 3.0f;

    /// <summary>이음매를 겹치는 길이(초)입니다.</summary>
    private const float CrossfadeSeconds = 0.4f;

    [MenuItem("Tools/SSketch/Audio/Build Smoke Hiss Loop")]
    private static void Build()
    {
        Directory.CreateDirectory(OutputFolder);

        int loopCount = Mathf.RoundToInt(SampleRate * Seconds);
        int fadeCount = Mathf.RoundToInt(SampleRate * CrossfadeSeconds);

        // 이어 붙일 꼬리까지 넉넉히 만들어 두고 잘라 씁니다.
        var raw = new float[loopCount + fadeCount];
        var random = new System.Random(20260923);

        float lowState = 0f;
        float highState = 0f;

        for (int i = 0; i < raw.Length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);

            // 한 극 필터 둘로 가운데 대역만 남깁니다. 저역을 빼면 "웅" 하는 울림이,
            // 고역을 빼면 "치익" 하는 날카로움이 사라집니다.
            lowState += (noise - lowState) * 0.25f;        // 고역 깎기
            highState += (lowState - highState) * 0.02f;   // 저역 깎기
            float band = lowState - highState;

            // 아주 느린 두 파동을 겹쳐 크기를 흔듭니다. 주기가 서로 나누어떨어지지 않아야
            // 같은 패턴이 반복되는 것으로 들리지 않습니다.
            float swell =
                0.78f +
                0.14f * Mathf.Sin(2f * Mathf.PI * 0.23f * t) +
                0.08f * Mathf.Sin(2f * Mathf.PI * 0.41f * t);

            raw[i] = band * swell;
        }

        // 꼬리를 머리에 겹쳐 이음매를 없앱니다.
        var samples = new float[loopCount];
        System.Array.Copy(raw, samples, loopCount);

        for (int i = 0; i < fadeCount; i++)
        {
            float mix = i / (float)fadeCount;          // 0 → 1
            samples[i] = samples[i] * mix + raw[loopCount + i] * (1f - mix);
        }

        Normalize(samples, 0.62f);
        WriteClip(ClipName, samples);

        AssetDatabase.Refresh();
        Debug.Log($"[SmokeHissClipBuilder] 연막 지속음을 만들었습니다 → {OutputFolder}/{ClipName}.wav");
    }

    private static void Normalize(float[] samples, float peak)
    {
        float maximum = 0f;
        for (int i = 0; i < samples.Length; i++)
            maximum = Mathf.Max(maximum, Mathf.Abs(samples[i]));

        if (maximum <= 0.0001f) return;

        float scale = peak / maximum;
        for (int i = 0; i < samples.Length; i++) samples[i] *= scale;
    }

    /// <summary>16비트 모노 PCM wav 로 씁니다.</summary>
    private static void WriteClip(string name, float[] samples)
    {
        string path = $"{OutputFolder}/{name}.wav";

        using (var stream = new FileStream(path, FileMode.Create))
        using (var writer = new BinaryWriter(stream))
        {
            int dataBytes = samples.Length * 2;

            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataBytes);
            writer.Write(new[] { 'W', 'A', 'V', 'E' });
            writer.Write(new[] { 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(dataBytes);

            for (int i = 0; i < samples.Length; i++)
                writer.Write((short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue));
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;

        // 루프는 압축하지 않습니다. Vorbis 로 구우면 이음매에 미세한 클릭이 남습니다.
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;
        importer.SaveAndReimport();
    }
}
