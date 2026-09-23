using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 섬광탄에 맞았을 때 들리는 이명("삐—")을 합성해 넣습니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>녹음본으로 구할 수 없는 소리입니다.</b> 이명은 바깥에서 나는 소리가 아니라 귀가
/// 만들어 내는 것이라, 효과음 팩에 들어 있지 않습니다(이 프로젝트의 Epic Toon FX 78개
/// 어디에도 없습니다). 대신 <b>사인파 하나</b>면 실제와 거의 같습니다 — 이명은 원래
/// 단일 주파수에 가깝습니다.
/// </para>
/// <para>
/// <b>4kHz 근처를 씁니다.</b> 사람이 가장 예민하게 듣는 대역이고, 실제 폭음성 난청의
/// 이명도 이 근처에서 옵니다. 정확히 한 음으로 두면 기계음처럼 들려서 <b>아주 약하게
/// 흔들리는 두 번째 음</b>을 겹칩니다(맥놀이). 살아 있는 소리가 됩니다.
/// </para>
/// <para>
/// 길이는 넉넉히 만들어 두고, <b>얼마나 들려줄지는 재생하는 쪽이 정합니다</b> —
/// 섬광을 정면으로 봤는지 곁눈으로 봤는지에 따라 달라지기 때문입니다.
/// </para>
/// </remarks>
public static class TinnitusClipBuilder
{
    private const int SampleRate = 44100;
    private const string OutputFolder = "Assets/Game/Shared/Audio/SFX/Combat";
    private const string ClipName = "Tinnitus_Ring";

    /// <summary>이명의 길이(초). 실제 재생 시간은 섬광 세기에 따라 이보다 짧습니다.</summary>
    private const float Seconds = 4.0f;

    [MenuItem("Tools/SSketch/Audio/Build Tinnitus Clip")]
    private static void Build()
    {
        Directory.CreateDirectory(OutputFolder);

        int count = Mathf.RoundToInt(SampleRate * Seconds);
        var samples = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;

            // 주파수가 약간 다른 두 음을 겹쳐 아주 느린 맥놀이를 만듭니다.
            float a = Mathf.Sin(2f * Mathf.PI * 4080f * t);
            float b = Mathf.Sin(2f * Mathf.PI * 4093f * t) * 0.6f;

            // 터지는 순간 가장 크고 서서히 잦아듭니다. 끝을 0 으로 만들지 않고 남겨 두어,
            // 재생을 도중에 멈춰도(짧게 맞은 경우) 어색하지 않게 합니다.
            float envelope = 0.35f + 0.65f * Mathf.Exp(-0.9f * t);

            // 처음 8ms 는 빠르게 올립니다. 0 에서 시작하지 않으면 "딱" 하고 끊깁니다.
            float attack = Mathf.Clamp01(t / 0.008f);

            samples[i] = (a + b) * 0.5f * envelope * attack;
        }

        // 끝의 40ms 를 닫습니다.
        int fadeOut = Mathf.RoundToInt(SampleRate * 0.04f);
        for (int i = 0; i < fadeOut; i++)
            samples[count - 1 - i] *= i / (float)fadeOut;

        WriteClip(ClipName, samples);
        AssetDatabase.Refresh();
        Debug.Log($"[TinnitusClipBuilder] 이명음을 만들었습니다 → {OutputFolder}/{ClipName}.wav");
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
        settings.compressionFormat = AudioCompressionFormat.PCM;
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;
        importer.SaveAndReimport();
    }
}
