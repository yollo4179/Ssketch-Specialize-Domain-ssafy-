using NUnit.Framework;
using UnityEngine;
using System.Reflection;

public sealed class FallTransitionTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void Iris_HasRendererAndBuildsOpaqueCentreWhenClosed()
    {
        var root = new GameObject("Iris test", typeof(RectTransform), typeof(FallIrisGraphic));
        var mesh = new Mesh();
        try
        {
            var iris = root.GetComponent<FallIrisGraphic>();
            Assert.IsNotNull(root.GetComponent<CanvasRenderer>());
            ((RectTransform)root.transform).sizeDelta = new Vector2(1920, 1080);
            iris.SetFrame(1f, 1f);
            using (var vh = new UnityEngine.UI.VertexHelper())
            {
                typeof(FallIrisGraphic).GetMethod("OnPopulateMesh", Private | BindingFlags.DeclaredOnly).Invoke(iris, new object[] { vh });
                vh.FillMesh(mesh);
            }
            Assert.Greater(mesh.vertexCount, 0);
            Assert.AreEqual(Vector3.zero, mesh.vertices[0]);
            Assert.AreEqual(255, mesh.colors32[0].a);
        }
        finally { Object.DestroyImmediate(root); Object.DestroyImmediate(mesh); }
    }

    [Test]
    public void MainMapFall_HasVisibleFallBeforeRecovery_AndPreservesDestination()
    {
        var config = ScriptableObject.CreateInstance<FallRecoveryConfig>();
        var root = new GameObject("Fall test zone");
        root.transform.position = new Vector3(10000, 0, 10000);
        try
        {
            typeof(FallRecoveryConfig).GetField("_presentationFallDepth", Private).SetValue(config, 50f);
            var zone = root.AddComponent<FallRecoveryZone>();
            zone.Configure(config);
            typeof(FallRecoveryZone).GetMethod("OnEnable", Private).Invoke(zone, null);
            Vector3 entry = root.transform.TransformPoint(new Vector3(0, -11, 0));
            Assert.IsTrue(FallRecoveryZone.TryGetFallProgress(entry, out float progress));
            Assert.That(progress, Is.InRange(0f, .1f));
            Assert.IsFalse(FallRecoveryZone.TryGetReturnPosition(entry, out _));
            Vector3 deep = root.transform.TransformPoint(new Vector3(0, -61, 0));
            Assert.IsTrue(FallRecoveryZone.TryGetReturnPosition(deep, out Vector3 destination));
            Assert.AreEqual(root.transform.TransformPoint(config.ReturnLocalPosition), destination);
        }
        finally { Object.DestroyImmediate(root); Object.DestroyImmediate(config); }
    }

    [Test]
    public void WaitingRoom_DefaultRecoveryRemainsImmediateWithoutIris()
    {
        var config = ScriptableObject.CreateInstance<FallRecoveryConfig>();
        var root = new GameObject("Waiting fall test");
        root.transform.position = new Vector3(10000, 0, 10000);
        try
        {
            var zone = root.AddComponent<FallRecoveryZone>();
            zone.Configure(config);
            typeof(FallRecoveryZone).GetMethod("OnEnable", Private).Invoke(zone, null);
            Vector3 entry = root.transform.TransformPoint(new Vector3(0, -11, 0));
            Assert.IsFalse(FallRecoveryZone.TryGetFallProgress(entry, out _));
            Assert.IsTrue(FallRecoveryZone.TryGetReturnPosition(entry, out _));
        }
        finally { Object.DestroyImmediate(root); Object.DestroyImmediate(config); }
    }
}
