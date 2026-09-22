using System.IO;
using NUnit.Framework;
using Unity.InferenceEngine;
using UnityEngine;

/// <summary>
/// 기기 내 그림 판정기(<see cref="OnDeviceArtworkEvaluationService"/>)를 고정합니다.
/// </summary>
/// <remarks>
/// 이 판정기는 <b>틀려도 조용합니다</b> — 예외도 없고 빌드도 되고, 그냥 점수만 이상하게
/// 나옵니다. 게다가 고장 날 수 있는 곳이 코드 밖에 둘이나 더 있습니다.
///
/// <list type="number">
/// <item>ONNX 가 가중치를 옆 파일(<c>.onnx.data</c>)로 빼서 내보내지는 경우. 임포트는
/// 성공하고 추론도 돌지만 가중치가 비어 있어 아무 그림에나 같은 답을 냅니다. 실제로
/// 처음 내보낸 파일이 그랬습니다.</item>
/// <item>전처리가 학습 때와 어긋나는 경우. 모델은 파이썬 <c>to_model_input()</c> 이
/// 만든 그림으로 배웠으므로, C# 이 한 줄이라도 다르게 만들면 못 보던 입력이 됩니다.
/// 세로 뒤집기를 28줄 전체에 걸었다가 그림이 한 줄 밀린 적이 있습니다.</item>
/// </list>
///
/// 그래서 여기서는 가중치 개수와, 사람이 눈으로 확인한 그림 세 장의 판정을 못박습니다.
/// 고정값은 파이썬 쪽과 250장을 대조해 250/250 같은 답이 나오는 것을 확인한 뒤의
/// 값입니다(2026-09-18).
/// </remarks>
public sealed class OnDeviceArtworkEvaluationTests
{
    /// <summary>학습한 <c>SmallNet</c> 의 파라미터 수입니다. 이 값이 맞아야 가중치가
    /// ONNX 안에 실제로 들어 있는 것입니다.</summary>
    private const int ExpectedWeightCount = 457_925;

    private const string FixtureDirectory = "Game/Tests/Editor/Fixtures/QuickDraw";

    /// <summary><c>DrawingConfig</c> 의 기본 바탕색입니다.</summary>
    private static readonly Color CanvasBaseColor = new Color(0.96f, 0.93f, 0.85f);

    private static byte[] LoadFixture(string fileName)
    {
        string path = Path.Combine(Application.dataPath, FixtureDirectory, fileName);
        Assert.IsTrue(File.Exists(path), $"검증용 그림이 없습니다: {path}");
        return File.ReadAllBytes(path);
    }

    private static OnDeviceArtworkEvaluationService CreateService()
    {
        OnDeviceArtworkEvaluationService service =
            OnDeviceArtworkEvaluationService.TryCreate(CanvasBaseColor);
        Assert.IsNotNull(service,
            $"Resources/{OnDeviceArtworkEvaluationService.ModelResourcePath} 을 찾지 못했습니다.");
        return service;
    }

    /// <summary>
    /// 가중치가 모델 파일 안에 들어 있는지 봅니다. 밖으로 빠져 있으면 임포트도 추론도
    /// 성공하면서 답만 무의미해지므로, 개수를 직접 셉니다.
    /// </summary>
    [Test]
    public void 모델에_가중치가_들어_있다()
    {
        var asset = Resources.Load<ModelAsset>(OnDeviceArtworkEvaluationService.ModelResourcePath);
        Assert.IsNotNull(asset, "모델 에셋을 찾지 못했습니다.");

        Model model = ModelLoader.Load(asset);
        long weights = 0;
        foreach (Constant constant in model.constants) weights += constant.shape.length;

        Assert.AreEqual(ExpectedWeightCount, weights,
            "가중치 수가 다릅니다 — ONNX 를 다시 내보낼 때 한 파일로 나왔는지 확인하십시오.");
    }

    /// <summary>
    /// 세 범주를 각각 알아보는지 봅니다. 한 범주만 보면 전부 그 범주로 답하는 고장을
    /// 놓칩니다 — 가중치가 비었을 때 정확히 그렇게 됩니다.
    /// </summary>
    [TestCase("Cat.png", "새콤한 고양이", "고양이")]
    [TestCase("Teapot.png", "낡은 찻잔", "찻잔")]
    [TestCase("Lighthouse.png", "빛나는 등대", "등대")]
    public void 아는_그림을_알아본다(string fixture, string prompt, string expected)
    {
        using (OnDeviceArtworkEvaluationService service = CreateService())
        {
            ArtworkVerdict verdict = service.Evaluate(
                new ArtworkEvaluationRequest(prompt, LoadFixture(fixture)));

            Assert.IsTrue(verdict.IsSuccess, verdict.FailureReason);
            Assert.IsTrue(verdict.Matched, $"{expected} 을 알아보지 못했습니다: {verdict.Seen}");
            Assert.AreEqual(OnDeviceArtworkEvaluationService.SourceName, verdict.Source);
            Assert.GreaterOrEqual(verdict.Score, 9,
                $"확신이 낮습니다 — 전처리가 어긋났을 수 있습니다: {verdict.Seen}");
        }
    }

    /// <summary>
    /// 주제가 맞지 않으면 통과시키지 않습니다. 이것이 없으면 아무 그림이나 그려도
    /// 다섯 중 하나에는 걸려 점수가 나옵니다.
    /// </summary>
    [Test]
    public void 다른_그림은_통과시키지_않는다()
    {
        using (OnDeviceArtworkEvaluationService service = CreateService())
        {
            ArtworkVerdict verdict = service.Evaluate(
                new ArtworkEvaluationRequest("낡은 찻잔", LoadFixture("Cat.png")));

            Assert.IsTrue(verdict.IsSuccess, verdict.FailureReason);
            Assert.IsFalse(verdict.Matched, $"고양이를 찻잔으로 통과시켰습니다: {verdict.Seen}");
        }
    }

    /// <summary>
    /// 모르는 주제는 <b>실패</b>이지 0점이 아닙니다. 다섯 범주 밖(우주선·로봇 등)을
    /// 억지로 다섯 중 하나로 답하면 화면이 플레이어에게 거짓말을 하게 됩니다.
    /// </summary>
    [Test]
    public void 모르는_주제는_실패로_돌린다()
    {
        using (OnDeviceArtworkEvaluationService service = CreateService())
        {
            ArtworkVerdict verdict = service.Evaluate(
                new ArtworkEvaluationRequest("우주를 나는 로봇", LoadFixture("Cat.png")));

            Assert.IsFalse(verdict.IsSuccess, "모르는 주제인데 점수를 냈습니다.");
            Assert.IsFalse(string.IsNullOrEmpty(verdict.FailureReason));
        }
    }

    /// <summary>
    /// 백지는 반대로 <b>실패가 아니라</b> 0점입니다. 판정기가 못 돈 것이 아니라 정말로
    /// 아무것도 없는 것이므로, 둘을 같은 값으로 뭉치면 안 됩니다.
    /// </summary>
    [Test]
    public void 백지는_실패가_아니라_0점이다()
    {
        var blank = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        var pixels = new Color32[64 * 64];
        for (int index = 0; index < pixels.Length; index++) pixels[index] = CanvasBaseColor;
        blank.SetPixels32(pixels);
        blank.Apply();

        try
        {
            using (OnDeviceArtworkEvaluationService service = CreateService())
            {
                ArtworkVerdict verdict = service.Evaluate(
                    new ArtworkEvaluationRequest("새콤한 고양이", blank.EncodeToPNG()));

                Assert.IsTrue(verdict.IsSuccess, verdict.FailureReason);
                Assert.IsFalse(verdict.Matched);
                Assert.AreEqual(0, verdict.Score);
            }
        }
        finally
        {
            Object.DestroyImmediate(blank);
        }
    }

    /// <summary>주제나 그림이 비어 있으면 추론까지 가지 않고 실패입니다.</summary>
    [Test]
    public void 빈_요청은_실패다()
    {
        using (OnDeviceArtworkEvaluationService service = CreateService())
        {
            Assert.IsFalse(service.Evaluate(
                new ArtworkEvaluationRequest(string.Empty, LoadFixture("Cat.png"))).IsSuccess);
            Assert.IsFalse(service.Evaluate(
                new ArtworkEvaluationRequest("새콤한 고양이", new byte[0])).IsSuccess);
        }
    }
}
