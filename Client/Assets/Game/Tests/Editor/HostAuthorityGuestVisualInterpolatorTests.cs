using NUnit.Framework;
using UnityEngine;

public sealed class HostAuthorityGuestVisualInterpolatorTests
{
    [Test]
    public void 기본값은_OFF이고_명시적_인자만_ON이다()
    {
        Assert.IsFalse(
            HostAuthorityGuestVisualInterpolator.IsEnabledFromArguments(
                new[] { "SSketch.exe" }));
        Assert.IsTrue(
            HostAuthorityGuestVisualInterpolator.IsEnabledFromArguments(
                new[]
                {
                    "SSketch.exe",
                    "-ENABLE-HOST-AUTHORITY-GUEST-VISUAL-INTERPOLATION",
                }));
        Assert.IsFalse(
            HostAuthorityGuestVisualInterpolator.IsEnabledFromArguments(
                new[] { "SSketch.exe", "-measure-host-authority-guest-visual" }));
        Assert.IsTrue(
            HostAuthorityGuestVisualInterpolator.IsMeasurementEnabledFromArguments(
                new[] { "SSketch.exe", "-measure-host-authority-guest-visual" }));
    }

    [Test]
    public void 최근_두_권위_위치_사이를_보간한다()
    {
        HostAuthorityVisualPositionHistory history = new();
        history.Reset(Vector3.zero, 1);
        history.Push(new Vector3(6f, 0f, 0f), 1);

        Assert.That(history.Sample(0f), Is.EqualTo(Vector3.zero));
        Assert.That(history.Sample(0.5f), Is.EqualTo(new Vector3(3f, 0f, 0f)));
        Assert.That(history.Sample(1f), Is.EqualTo(new Vector3(6f, 0f, 0f)));
        Assert.That(
            history.EstimateRenderTimePosition(0.5f),
            Is.EqualTo(new Vector3(9f, 0f, 0f)));
    }

    [Test]
    public void 상태_리비전이_바뀌면_순간이동_이력을_초기화한다()
    {
        HostAuthorityVisualPositionHistory history = new();
        history.Reset(Vector3.zero, 1);
        history.Push(new Vector3(1f, 0f, 0f), 1);
        history.Push(new Vector3(100f, 0f, 0f), 2);

        Assert.That(history.Sample(0f), Is.EqualTo(new Vector3(100f, 0f, 0f)));
        Assert.That(history.Sample(0.5f), Is.EqualTo(new Vector3(100f, 0f, 0f)));
    }

    [Test]
    public void 렌더_중에만_VisualRoot를_옮기고_권위_root는_바꾸지_않는다()
    {
        GameObject root = new GameObject("authority-root");
        GameObject visual = new GameObject("visual-root");
        visual.transform.SetParent(root.transform, false);
        HostAuthoritativeCharacter actor = root.AddComponent<HostAuthoritativeCharacter>();
        HostAuthorityGuestVisualInterpolator interpolation =
            root.AddComponent<HostAuthorityGuestVisualInterpolator>();

        try
        {
            interpolation.Configure(actor, visual.transform, 1f / 60f);
            root.transform.position = new Vector3(10f, 0f, 0f);
            interpolation.CaptureAuthoritativeTick();

            interpolation.ApplyVisualPositionForRender(0.5f);

            Assert.That(root.transform.position, Is.EqualTo(new Vector3(10f, 0f, 0f)));
            Assert.That(visual.transform.position, Is.EqualTo(new Vector3(5f, 0f, 0f)));
            Assert.That(visual.transform.rotation, Is.EqualTo(Quaternion.identity));

            interpolation.RestoreAuthoritativeVisualPosition();

            Assert.That(root.transform.position, Is.EqualTo(new Vector3(10f, 0f, 0f)));
            Assert.That(visual.transform.position, Is.EqualTo(new Vector3(10f, 0f, 0f)));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 측정전용_OFF에서는_표시위치를_보간하지_않는다()
    {
        GameObject root = new GameObject("authority-root");
        GameObject visual = new GameObject("visual-root");
        visual.transform.SetParent(root.transform, false);
        HostAuthoritativeCharacter actor = root.AddComponent<HostAuthoritativeCharacter>();
        HostAuthorityGuestVisualInterpolator interpolation =
            root.AddComponent<HostAuthorityGuestVisualInterpolator>();

        try
        {
            interpolation.Configure(
                actor,
                visual.transform,
                1f / 60f,
                interpolationEnabled: false);
            root.transform.position = new Vector3(10f, 0f, 0f);
            interpolation.CaptureAuthoritativeTick();

            interpolation.ApplyVisualPositionForRender(0.5f);

            Assert.IsFalse(interpolation.InterpolationEnabled);
            Assert.That(root.transform.position, Is.EqualTo(new Vector3(10f, 0f, 0f)));
            Assert.That(visual.transform.position, Is.EqualTo(new Vector3(10f, 0f, 0f)));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 다음_권위틱은_중첩된_렌더_적용도_모두_복원한다()
    {
        GameObject root = new GameObject("authority-root");
        GameObject visual = new GameObject("visual-root");
        visual.transform.SetParent(root.transform, false);
        HostAuthoritativeCharacter actor = root.AddComponent<HostAuthoritativeCharacter>();
        HostAuthorityGuestVisualInterpolator interpolation =
            root.AddComponent<HostAuthorityGuestVisualInterpolator>();

        try
        {
            interpolation.Configure(actor, visual.transform, 1f / 60f);
            root.transform.position = new Vector3(10f, 0f, 0f);
            interpolation.CaptureAuthoritativeTick();
            interpolation.ApplyVisualPositionForRender(0.5f);
            interpolation.ApplyVisualPositionForRender(0.5f);

            Assert.IsTrue(interpolation.IsApplyingRenderPosition);
            Assert.That(visual.transform.position, Is.EqualTo(new Vector3(5f, 0f, 0f)));

            interpolation.CaptureAuthoritativeTick();

            Assert.IsFalse(interpolation.IsApplyingRenderPosition);
            Assert.That(visual.transform.position, Is.EqualTo(new Vector3(10f, 0f, 0f)));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 상태_리비전_변경은_표시_위치를_즉시_스냅한다()
    {
        GameObject root = new GameObject("authority-root");
        GameObject visual = new GameObject("visual-root");
        visual.transform.SetParent(root.transform, false);
        HostAuthoritativeCharacter actor = root.AddComponent<HostAuthoritativeCharacter>();
        HostAuthorityGuestVisualInterpolator interpolation =
            root.AddComponent<HostAuthorityGuestVisualInterpolator>();

        try
        {
            interpolation.Configure(actor, visual.transform, 1f / 60f);
            root.transform.position = Vector3.right;
            interpolation.CaptureAuthoritativeTick();

            actor.AdvanceStateRevision();
            root.transform.position = Vector3.right * 100f;
            interpolation.CaptureAuthoritativeTick();
            interpolation.ApplyVisualPositionForRender(0f);

            Assert.That(visual.transform.position, Is.EqualTo(Vector3.right * 100f));
            Assert.That(root.transform.position, Is.EqualTo(Vector3.right * 100f));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void 고정틱_진행률은_0과_1_사이로_제한한다()
    {
        Assert.That(
            HostAuthorityGuestVisualInterpolator.CalculateFixedStepAlpha(9d, 10d, 0.02f),
            Is.EqualTo(0f));
        Assert.That(
            HostAuthorityGuestVisualInterpolator.CalculateFixedStepAlpha(10.01d, 10d, 0.02f),
            Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(
            HostAuthorityGuestVisualInterpolator.CalculateFixedStepAlpha(11d, 10d, 0.02f),
            Is.EqualTo(1f));
    }
}
