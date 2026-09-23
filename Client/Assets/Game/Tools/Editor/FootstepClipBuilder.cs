using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 발소리 wav 를 코드로 합성해 프로젝트에 넣습니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>왜 만들어 쓰는가.</b> 이 프로젝트에는 발소리 음원이 하나도 없고, 가진 오디오는
/// 전부 BGM·환경음이라 잘라 쓸 것이 없습니다. 진짜 녹음본을 구해 넣는 것이 낫지만
/// (품질이 다릅니다), 그때까지 발소리 계층 전체를 못 만들어 두는 쪽이 더 손해입니다.
/// 여기서 만든 것은 <b>자리를 채우는 소리</b>이고, 나중에 같은 이름의 wav 를 덮어쓰면
/// 카탈로그·프리팹은 그대로 둔 채 소리만 바뀝니다.
/// </para>
/// <para>
/// <b>발소리 하나는 세 겹입니다.</b> 몸무게가 실리는 낮은 쿵(사인 + 빠른 감쇠), 신발창이
/// 닿는 중역의 퍽, 그리고 살짝 늦게 따라오는 흙·풀의 서걱임(고역 노이즈)입니다. 셋 중
/// 하나라도 빠지면 발소리가 아니라 북소리나 백색소음처럼 들립니다.
/// </para>
/// <para>
/// <b>클립은 종류마다 하나씩만 만듭니다.</b> 같은 소리가 반복되는 문제는
/// <see cref="AudioCatalog"/> 의 피치 흔들기가 이미 맡고 있습니다(항목마다
/// <c>_pitchJitter</c>). 변주를 파일로 늘리면 카탈로그가 번호 하나에 클립 하나를 무는
/// 구조와 어긋납니다.
/// </para>
/// <para>
/// 난수 씨앗을 고정해 두었으므로 다시 눌러도 <b>같은 파일</b>이 나옵니다 — 메뉴를 누를
/// 때마다 소리가 달라지면 "무엇이 들어 있는지"를 아무도 말할 수 없게 됩니다.
/// </para>
/// </remarks>
public static class FootstepClipBuilder
{
    private const int SampleRate = 44100;
    private const string OutputFolder = "Assets/Game/Shared/Audio/SFX/Player";

    [MenuItem("Tools/SSketch/Audio/Build Footstep Clips")]
    private static void Build()
    {
        Directory.CreateDirectory(OutputFolder);

        // 걷기: 낮고 부드럽게. 뛰기: 더 세고 짧게, 서걱임도 크게.
        WriteClip("Footstep_Walk", Synthesize(
            seed: 1201, seconds: 0.30f, thumpHz: 78f, thumpGain: 0.85f,
            bodyGain: 0.45f, gritGain: 0.22f, decay: 22f));

        WriteClip("Footstep_Run", Synthesize(
            seed: 1202, seconds: 0.26f, thumpHz: 88f, thumpGain: 1.00f,
            bodyGain: 0.60f, gritGain: 0.38f, decay: 28f));

        AssetDatabase.Refresh();
        Debug.Log($"[FootstepClipBuilder] 발소리 2종을 만들었습니다 → {OutputFolder}");
    }

    /// <summary>
    /// 발소리 한 번을 샘플 배열로 만듭니다.
    /// </summary>
    /// <param name="decay">클수록 빨리 잦아듭니다. 길게 끌면 발소리가 아니라 북이 됩니다.</param>
    private static float[] Synthesize(
        int seed, float seconds, float thumpHz, float thumpGain,
        float bodyGain, float gritGain, float decay)
    {
        var random = new System.Random(seed);
        int count = Mathf.RoundToInt(SampleRate * seconds);
        var samples = new float[count];

        // 한 극 필터 두 개로 노이즈의 대역을 나눕니다. 제대로 된 필터가 필요할 만큼
        // 정교한 소리가 아니고, 여기서 중요한 것은 "낮은 쪽"과 "높은 쪽"의 구분뿐입니다.
        float lowState = 0f;
        float highState = 0f;

        // 서걱임은 발이 닿은 뒤에 따라옵니다. 동시에 내면 한 덩어리로 뭉쳐 들립니다.
        int gritDelay = Mathf.RoundToInt(SampleRate * 0.008f);

        for (int i = 0; i < count; i++)
        {
            float t = i / (float)SampleRate;
            float envelope = Mathf.Exp(-decay * t);

            // 1) 쿵 — 닿는 순간 음이 살짝 아래로 미끄러집니다(실제 충격음의 특징).
            float slide = thumpHz * (1f - 0.35f * Mathf.Clamp01(t * 12f));
            float thump = Mathf.Sin(2f * Mathf.PI * slide * t) * thumpGain * envelope;

            float noise = (float)(random.NextDouble() * 2.0 - 1.0);

            // 2) 퍽 — 신발창. 노이즈를 낮은 쪽으로 눌러 씁니다.
            lowState += (noise - lowState) * 0.08f;
            float body = lowState * bodyGain * Mathf.Exp(-decay * 1.6f * t);

            // 3) 서걱 — 흙과 풀. 높은 쪽만 남기고 조금 늦게 시작합니다.
            highState += (noise - highState) * 0.65f;
            float gritEnvelope = i < gritDelay
                ? 0f
                : Mathf.Exp(-decay * 2.4f * (t - gritDelay / (float)SampleRate));
            float grit = (noise - highState) * gritGain * gritEnvelope;

            samples[i] = thump + body + grit;
        }

        Normalize(samples, 0.72f);
        ApplyEdgeFades(samples);
        return samples;
    }

    /// <summary>가장 큰 값을 기준으로 맞춥니다. 클립마다 레벨이 들쭉날쭉하면
    /// 카탈로그에서 볼륨을 하나하나 다시 맞춰야 합니다.</summary>
    private static void Normalize(float[] samples, float peak)
    {
        float maximum = 0f;
        for (int i = 0; i < samples.Length; i++)
            maximum = Mathf.Max(maximum, Mathf.Abs(samples[i]));

        if (maximum <= 0.0001f) return;

        float scale = peak / maximum;
        for (int i = 0; i < samples.Length; i++) samples[i] *= scale;
    }

    /// <summary>양끝을 짧게 여닫습니다. 0이 아닌 값에서 끊기면 "딱" 하는 클릭이 납니다.</summary>
    private static void ApplyEdgeFades(float[] samples)
    {
        int fadeIn = Mathf.RoundToInt(SampleRate * 0.002f);
        int fadeOut = Mathf.RoundToInt(SampleRate * 0.010f);

        for (int i = 0; i < fadeIn && i < samples.Length; i++)
            samples[i] *= i / (float)fadeIn;

        for (int i = 0; i < fadeOut && i < samples.Length; i++)
            samples[samples.Length - 1 - i] *= i / (float)fadeOut;
    }

    /// <summary>16비트 모노 PCM wav 로 씁니다. Unity 가 그대로 읽습니다.</summary>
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
            writer.Write(16);                       // fmt 청크 크기
            writer.Write((short)1);                 // PCM
            writer.Write((short)1);                 // 모노
            writer.Write(SampleRate);
            writer.Write(SampleRate * 2);           // 초당 바이트
            writer.Write((short)2);                 // 블록 정렬
            writer.Write((short)16);                // 비트 깊이
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(dataBytes);

            for (int i = 0; i < samples.Length; i++)
                writer.Write((short)(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue));
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        // 발소리는 짧고 자주 납니다. 압축을 풀어 두어야 재생 순간에 지연이 없습니다.
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;

        // Unity 6 에서 preloadAudioData 는 임포터가 아니라 플랫폼별 설정으로 옮겨졌습니다.
        settings.preloadAudioData = true;
        importer.defaultSampleSettings = settings;
        importer.forceToMono = true;          // 3D 로 재생하려면 모노여야 합니다.
        importer.SaveAndReimport();
    }
}
