using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.InferenceEngine;
using UnityEngine;

/// <summary>
/// 기기 안에서 그림을 판정합니다. 서버도 네트워크도 쓰지 않습니다.
///
/// <b>무엇을 할 수 있고 없는지부터.</b> 이것은 Quick Draw 데이터로 학습한 <b>낙서
/// 분류기</b>입니다. "이 그림이 무엇인가"만 답하며, 다섯 범주만 압니다. 제시어가
/// "접두사 + 접미사" 구조이므로(<c>PromptConfig</c>, 기획서 §2.1) <b>접미사만 검증하고
/// 접두사는 보지 못합니다</b> — "빛나는 고양이"에서 빛나는지는 알 수 없습니다. 그쪽까지
/// 필요하면 멀티모달을 쓰는 <see cref="BackendArtworkEvaluationService"/>로 가야 합니다.
///
/// <b>모르는 주제는 실패로 돌립니다.</b> 우주선·해파리·탐정·로봇·기사는 Quick Draw
/// 345범주에 대응이 없습니다. 그런 주제가 오면 다섯 중 하나를 억지로 고르지 않고
/// <see cref="ArtworkVerdict.Failure"/>를 돌려줍니다 — 엉뚱한 점수를 내보내는 것보다
/// "판정 못 함"이 정직하고, 부르는 쪽이 다른 판정기로 넘길 수 있습니다.
///
/// <b>왜 있는가.</b> 판정 서버 경로가 크레딧과 네트워크에 기대는 것에 대한 대비입니다.
/// 모델이 1.8 MB라 들고 다니는 비용이 크지 않습니다.
/// </summary>
public sealed class OnDeviceArtworkEvaluationService : IArtworkEvaluationService, IDisposable
{
    /// <summary>화면·로그에서 이 판정기가 낸 점수를 구분하는 이름입니다.</summary>
    public const string SourceName = "ondevice";

    /// <summary><c>Resources.Load</c>로 찾는 모델 경로입니다.</summary>
    public const string ModelResourcePath = "QuickDraw5";

    /// <summary>모델이 아는 범주입니다. 순서가 곧 출력 인덱스라 바꾸면 안 됩니다 —
    /// 학습 쪽 <c>CLASSES</c>(cat·teapot·lighthouse·apple·cloud)와 같은 순서입니다.</summary>
    private static readonly string[] Suffixes = { "고양이", "찻잔", "등대", "사과", "구름" };

    private const int InputSize = 28;
    private const int FitSize = 20;          // 28 안에 20으로 넣고 가운데 정렬합니다
    private const float InkThreshold = 0.15f;
    private const float MatchConfidence = 0.40f;

    private readonly Worker _worker;
    private readonly Color32 _canvasBaseColor;
    private bool _disposed;

    /// <param name="modelAsset">ONNX 임포터가 읽은 <c>QuickDraw5.onnx</c>입니다.</param>
    /// <param name="canvasBaseColor"><c>DrawingConfig.CanvasBaseColor</c>를 넘깁니다.
    /// 잉크를 뽑을 때 바탕색과의 차이를 쓰므로, 팔레트나 바탕이 바뀌어도 따라갑니다
    /// (<c>PaintingSurface</c>가 지우개를 판정하는 것과 같은 방식입니다).</param>
    public OnDeviceArtworkEvaluationService(ModelAsset modelAsset, Color canvasBaseColor)
    {
        if (modelAsset == null) throw new ArgumentNullException(nameof(modelAsset));
        _worker = new Worker(ModelLoader.Load(modelAsset), BackendType.CPU);
        _canvasBaseColor = canvasBaseColor;
    }

    /// <summary>
    /// <c>Resources</c>에서 모델을 찾아 만듭니다. 모델이 없으면 <c>null</c>입니다 —
    /// 예외를 던지지 않는 이유는 이것이 대체 경로라서, 없으면 다른 판정기로 넘어가는
    /// 것이 맞기 때문입니다.
    /// </summary>
    public static OnDeviceArtworkEvaluationService TryCreate(Color canvasBaseColor)
    {
        ModelAsset asset = Resources.Load<ModelAsset>(ModelResourcePath);
        return asset == null ? null : new OnDeviceArtworkEvaluationService(asset, canvasBaseColor);
    }

    public Task<ArtworkVerdict> EvaluateAsync(ArtworkEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        // 동기로 끝나지만 계약이 Task라 맞춰 돌려줍니다. 28x28 한 장이라 CPU로도 밀리초
        // 단위이고, 아침 페이즈를 막을 만한 작업이 아닙니다.
        return Task.FromResult(Evaluate(request, cancellationToken));
    }

    /// <summary>같은 판정을 동기로 합니다. 테스트와 진단에서 씁니다.</summary>
    public ArtworkVerdict Evaluate(ArtworkEvaluationRequest request,
        CancellationToken cancellationToken = default)
    {
        System.Diagnostics.Stopwatch stopwatch = System.Diagnostics.Stopwatch.StartNew();
        if (_disposed) return ArtworkVerdict.Failure("판정기가 이미 정리되었습니다");
        if (!request.IsValid) return ArtworkVerdict.Failure("주제나 그림이 비어 있습니다");

        // 아는 접미사인지 먼저 봅니다. 모르면 추론까지 갈 이유가 없습니다.
        int expected = FindSuffix(request.PromptText);
        if (expected < 0)
        {
            return ArtworkVerdict.Failure(
                $"이 판정기가 모르는 주제입니다: {request.PromptText}",
                (int)stopwatch.ElapsedMilliseconds);
        }

        Texture2D texture = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(request.PngBytes, markNonReadable: false))
            {
                return ArtworkVerdict.Failure("PNG를 읽지 못했습니다",
                    (int)stopwatch.ElapsedMilliseconds);
            }

            float[] input = BuildInput(texture, out bool hasInk);
            if (!hasInk)
            {
                // 백지는 실패가 아니라 "아무것도 못 알아봤다"는 정상 판정입니다.
                return ArtworkVerdict.Success(0, false, "빈 캔버스", string.Empty,
                    SourceName, (int)stopwatch.ElapsedMilliseconds);
            }

            cancellationToken.ThrowIfCancellationRequested();

            float[] probabilities = Infer(input);
            int best = ArgMax(probabilities);
            float confidence = probabilities[expected];

            // 맞힌 것으로 볼 기준을 둘 다 봅니다 — 1등이면서 확률이 어느 정도 있어야
            // 합니다. 1등만 보면 다섯 중 아무거나로도 통과하고, 확률만 보면 다른 범주가
            // 더 높은데도 통과합니다.
            bool matched = best == expected && confidence >= MatchConfidence;
            int score = Mathf.Clamp(Mathf.RoundToInt(confidence * 10f), 0, 10);

            string seen = best == expected
                ? $"{Suffixes[expected]} {confidence:0.00}"
                : $"{Suffixes[best]}로 보입니다 ({Suffixes[expected]} {confidence:0.00})";

            return ArtworkVerdict.Success(score, matched, seen,
                comment: string.Empty,      // 분류기라 한 줄 평을 만들 수 없습니다
                source: SourceName,
                elapsedMilliseconds: (int)stopwatch.ElapsedMilliseconds);
        }
        catch (OperationCanceledException)
        {
            return ArtworkVerdict.Failure("판정이 취소되었습니다",
                (int)stopwatch.ElapsedMilliseconds);
        }
        catch (Exception exception)
        {
            // 계약상 예외를 밖으로 던지지 않습니다 — 아침은 60초짜리라 화면이 멈추면 안 됩니다.
            return ArtworkVerdict.Failure($"판정 중 오류: {exception.Message}",
                (int)stopwatch.ElapsedMilliseconds);
        }
        finally
        {
            DestroyTexture(texture);
        }
    }

    /// <summary>
    /// 임시 텍스처를 지웁니다. 판정 한 번마다 512×512 한 장을 만들기 때문에 안 지우면
    /// 라운드가 갈수록 쌓입니다.
    ///
    /// 에디트 모드에서는 <c>Destroy</c> 가 <b>지우지 않고 오류만 남깁니다</b>. 게임을
    /// 돌릴 때는 안 드러나고 에디터 테스트에서만 드러나는 종류라, 모드를 보고 갈라
    /// 부릅니다.
    /// </summary>
    private static void DestroyTexture(Texture2D texture)
    {
        if (texture == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
        else UnityEngine.Object.DestroyImmediate(texture);
    }

    /// <summary>주제 문장에서 아는 접미사를 찾습니다. 없으면 -1입니다.</summary>
    private static int FindSuffix(string promptText)
    {
        for (int index = 0; index < Suffixes.Length; index++)
            if (promptText.Contains(Suffixes[index])) return index;
        return -1;
    }

    /// <summary>
    /// 캔버스 그림을 모델 입력 (1,1,28,28)로 바꿉니다.
    ///
    /// 학습 쪽 <c>verify_pipeline.to_model_input</c>과 같은 순서여야 합니다 — 여기서
    /// 어긋나면 학습 때와 다른 그림을 넣는 셈이 됩니다.
    ///   1. 바탕색과의 차이로 잉크를 뽑는다
    ///   2. 잉크가 있는 사각형만 자른다 (사람이 어디에 그렸든 무관해집니다)
    ///   3. 비율을 지켜 20x20에 맞추고 28x28 가운데 놓는다
    ///   4. 가장 밝은 점이 1이 되도록 늘린다
    /// </summary>
    private float[] BuildInput(Texture2D texture, out bool hasInk)
    {
        int width = texture.width;
        int height = texture.height;
        Color32[] pixels = texture.GetPixels32();

        // 1) 잉크
        float[] ink = new float[width * height];
        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color32 pixel = pixels[y * width + x];
                int difference = Mathf.Abs(pixel.r - _canvasBaseColor.r)
                    + Mathf.Abs(pixel.g - _canvasBaseColor.g)
                    + Mathf.Abs(pixel.b - _canvasBaseColor.b);
                float value = Mathf.Clamp01(difference / 255f);
                ink[y * width + x] = value;
                if (value <= InkThreshold) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        hasInk = maxX >= 0;
        float[] result = new float[InputSize * InputSize];
        if (!hasInk) return result;

        // 2) 자르기 + 3) 넣기. 면적 평균으로 줄입니다 — 이웃 몇 점만 보면 가는 선을
        // 통째로 건너뜁니다(파이썬 쪽에서 BILINEAR로 4px 선이 통째로 사라진 적이 있습니다).
        int cropWidth = maxX - minX + 1;
        int cropHeight = maxY - minY + 1;
        float scale = FitSize / (float)Mathf.Max(cropWidth, cropHeight);
        int targetWidth = Mathf.Max(1, Mathf.RoundToInt(cropWidth * scale));
        int targetHeight = Mathf.Max(1, Mathf.RoundToInt(cropHeight * scale));
        int left = (InputSize - targetWidth) / 2;
        int top = (InputSize - targetHeight) / 2;

        // 칸 경계가 원본 픽셀 한가운데를 지나면 그 픽셀을 걸친 만큼만 셉니다. 경계를
        // 정수로 반올림해도 판정이 뒤집히지는 않았지만, 칸 하나가 최대 0.24까지 벌어졌습니다
        // — 모델이 학습한 것은 파이썬 쪽 값이라 굳이 다른 값을 넣을 이유가 없습니다.
        float rowStep = cropHeight / (float)targetHeight;
        float columnStep = cropWidth / (float)targetWidth;

        float peak = 0f;
        for (int ty = 0; ty < targetHeight; ty++)
        {
            float sourceTop = ty * rowStep;
            float sourceBottom = sourceTop + rowStep;
            for (int tx = 0; tx < targetWidth; tx++)
            {
                float sourceLeft = tx * columnStep;
                float sourceRight = sourceLeft + columnStep;

                float sum = 0f;
                float weightSum = 0f;
                for (int y = (int)sourceTop; y < Mathf.Min(Mathf.CeilToInt(sourceBottom), cropHeight); y++)
                {
                    float rowWeight = Mathf.Min(y + 1, sourceBottom) - Mathf.Max(y, sourceTop);
                    if (rowWeight <= 0f) continue;
                    int rowOffset = (minY + y) * width + minX;
                    for (int x = (int)sourceLeft; x < Mathf.Min(Mathf.CeilToInt(sourceRight), cropWidth); x++)
                    {
                        float weight = rowWeight * (Mathf.Min(x + 1, sourceRight) - Mathf.Max(x, sourceLeft));
                        if (weight <= 0f) continue;
                        sum += ink[rowOffset + x] * weight;
                        weightSum += weight;
                    }
                }
                float value = weightSum > 0f ? sum / weightSum : 0f;
                if (value > peak) peak = value;

                // GetPixels32는 아래에서 위로 쌓이고 모델은 위에서 아래로 봅니다 — 세로를
                // 뒤집습니다. 뒤집는 것은 28줄 전체가 아니라 그림이 놓인 칸 안에서입니다.
                // 28줄을 통째로 뒤집으면 위아래 여백이 서로 바뀌는데, 여백은 홀수일 때
                // 한 줄 차이가 나므로(예: 13줄짜리 그림은 위 7 아래 8) 그림이 한 줄
                // 밀립니다. 실제로 구름 한 장이 그 한 줄 때문에 고양이로 뒤집혔습니다.
                int row = top + (targetHeight - 1 - ty);
                result[row * InputSize + (left + tx)] = value;
            }
        }

        // 4) 밝기를 학습 데이터 쪽으로 올립니다. 가는 선은 줄이는 과정에서 흐려지는데,
        // 학습 데이터는 선이 꽉 찬 그림이라 그대로 넣으면 못 보던 분포가 됩니다.
        if (peak > 0.01f)
        {
            for (int index = 0; index < result.Length; index++)
                result[index] = Mathf.Clamp01(result[index] / peak);
        }

        return result;
    }

    private float[] Infer(float[] input)
    {
        using (Tensor<float> tensor = new Tensor<float>(
                   new TensorShape(1, 1, InputSize, InputSize), input))
        {
            _worker.Schedule(tensor);

            // PeekOutput이 준 텐서는 Worker 소유라 여기서 Dispose하면 안 됩니다. 값을
            // 읽으려면 사본을 만들어야 하고, 사본만 우리가 정리합니다.
            Tensor<float> peeked = _worker.PeekOutput() as Tensor<float>;
            if (peeked == null)
                throw new InvalidOperationException("모델 출력이 float 텐서가 아닙니다");

            using (Tensor<float> readback = peeked.ReadbackAndClone())
                return Softmax(readback.DownloadToArray());
        }
    }

    private static float[] Softmax(IReadOnlyList<float> logits)
    {
        float max = float.NegativeInfinity;
        for (int index = 0; index < logits.Count; index++)
            if (logits[index] > max) max = logits[index];

        float sum = 0f;
        float[] result = new float[logits.Count];
        for (int index = 0; index < logits.Count; index++)
        {
            result[index] = Mathf.Exp(logits[index] - max);
            sum += result[index];
        }
        for (int index = 0; index < result.Length; index++) result[index] /= sum;
        return result;
    }

    private static int ArgMax(IReadOnlyList<float> values)
    {
        int best = 0;
        for (int index = 1; index < values.Count; index++)
            if (values[index] > values[best]) best = index;
        return best;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _worker?.Dispose();
    }
}
