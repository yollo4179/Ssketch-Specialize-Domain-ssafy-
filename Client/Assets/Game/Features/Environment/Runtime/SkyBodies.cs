using UnityEngine;

/// <summary>
/// 하늘에 보이는 해와 달입니다. 조명은 <see cref="DayNightController"/>가 소유하고,
/// 이쪽은 눈에 보이는 원반만 맡습니다.
///
/// 원반을 따로 그려야 하는 이유는 하늘이 절차적 하늘이 아니라 <b>날씨별 사진 큐브맵</b>
/// 이기 때문입니다. 절차적 하늘이라면 방향광을 돌리는 것만으로 해가 따라 움직이지만,
/// 사진 하늘에는 해가 이미 찍혀 있고 그건 우리가 못 움직입니다.
///
/// 원반은 카메라를 따라다니며 늘 같은 거리에 놓입니다. 걸어가도 가까워지지 않아야
/// 멀리 있는 것처럼 보이기 때문입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class SkyBodies : MonoBehaviour
{
    /// <summary>카메라 far clip 대비 원반을 놓을 거리 비율입니다. 1에 가까우면 먼 평면에
    /// 잘려 사라집니다.</summary>
    private const float DistanceFraction = 0.7f;

    /// <summary>far clip 을 못 읽었을 때 쓸 거리(m)입니다.</summary>
    private const float FallbackDistance = 700f;

    private Transform _rig;
    private Transform _sunQuad;
    private Transform _moonQuad;
    private Material _sunMaterial;
    private Material _moonMaterial;
    private Camera _followCamera;

    private Vector3 _sunDirection = Vector3.up;
    private Vector3 _moonDirection = Vector3.down;
    private Color _sunColor = Color.white;
    private Color _moonColor = Color.white;
    private float _sunOpacity;
    private float _moonOpacity;
    private float _sunAngularSizeDeg = 4f;
    private float _moonAngularSizeDeg = 4.6f;

    /// <summary>원반 재질입니다. 둘 다 복제해서 쓰므로 원본 에셋은 바뀌지 않습니다.
    /// null 이면 아무것도 그리지 않고 조용히 넘어갑니다 — 해·달이 안 보일 뿐
    /// 조명과 게임은 그대로 돌아갑니다.</summary>
    public void Configure(Material sunSource, Material moonSource,
        float sunAngularSizeDeg, float moonAngularSizeDeg)
    {
        _sunAngularSizeDeg = sunAngularSizeDeg;
        _moonAngularSizeDeg = moonAngularSizeDeg;

        EnsureRig();
        _sunQuad = EnsureQuad(_sunQuad, "SunDisc", sunSource, ref _sunMaterial);
        _moonQuad = EnsureQuad(_moonQuad, "MoonDisc", moonSource, ref _moonMaterial);
    }

    /// <summary>이번 프레임의 천체 상태입니다. <see cref="DayNightController"/>가 시각을
    /// 계산한 뒤 넘겨줍니다. 실제 배치는 <see cref="LateUpdate"/>에서 하는데, 카메라가
    /// 움직인 뒤에 따라붙어야 원반이 한 프레임 늦게 끌려다니지 않기 때문입니다.</summary>
    public void SetBodies(
        Vector3 sunDirection, Color sunColor, float sunOpacity,
        Vector3 moonDirection, Color moonColor, float moonOpacity)
    {
        _sunDirection = sunDirection;
        _moonDirection = moonDirection;
        _sunColor = sunColor;
        _moonColor = moonColor;
        _sunOpacity = sunOpacity;
        _moonOpacity = moonOpacity;
    }

    private void EnsureRig()
    {
        if (_rig != null)
        {
            return;
        }

        var holder = new GameObject("SkyBodies");
        holder.transform.SetParent(transform, false);
        _rig = holder.transform;
    }

    private Transform EnsureQuad(Transform existing, string quadName, Material source,
        ref Material runtimeMaterial)
    {
        if (existing != null || source == null)
        {
            return existing;
        }

        // 원본 에셋에 런타임 색을 쓰면 그 값이 에셋에 저장됩니다. 복제본을 씁니다.
        runtimeMaterial = new Material(source) { name = source.name + " (runtime)" };

        var go = new GameObject(quadName);
        go.transform.SetParent(_rig, false);

        var filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = BuildQuad();

        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = runtimeMaterial;

        // 빛을 내는 쪽이지 받는 쪽이 아닙니다. 그림자·프로브를 모두 끊습니다.
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

        return go.transform;
    }

    /// <summary>1x1 사각형입니다. <c>CreatePrimitive</c>를 쓰지 않는 이유는 콜라이더와
    /// 기본 머티리얼이 딸려 오기 때문입니다 — 하늘에 뜬 해에 부딪힐 일은 없어야 합니다.</summary>
    private static Mesh BuildQuad()
    {
        var mesh = new Mesh { name = "SkyBodyQuad" };
        mesh.SetVertices(new System.Collections.Generic.List<Vector3>
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
        });
        mesh.SetUVs(0, new System.Collections.Generic.List<Vector2>
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0f, 1f), new Vector2(1f, 1f),
        });
        mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void LateUpdate()
    {
        if (_rig == null)
        {
            return;
        }

        if (_followCamera == null)
        {
            _followCamera = Camera.main;
            if (_followCamera == null)
            {
                return;
            }
        }

        // 카메라 위에 원점을 두면 원반이 걸어가도 가까워지지 않습니다.
        _rig.position = _followCamera.transform.position;

        float distance = _followCamera.farClipPlane > 1f
            ? _followCamera.farClipPlane * DistanceFraction
            : FallbackDistance;

        Place(_sunQuad, _sunMaterial, _sunDirection, _sunColor, _sunOpacity,
            _sunAngularSizeDeg, distance);
        Place(_moonQuad, _moonMaterial, _moonDirection, _moonColor, _moonOpacity,
            _moonAngularSizeDeg, distance);
    }

    private void Place(Transform quad, Material material, Vector3 direction, Color color,
        float opacity, float angularSizeDeg, float distance)
    {
        if (quad == null)
        {
            return;
        }

        // 완전히 투명하면 아예 끕니다. 알파 0 이어도 드로우콜과 오버드로는 그대로입니다.
        bool visible = opacity > 0.001f;
        if (quad.gameObject.activeSelf != visible)
        {
            quad.gameObject.SetActive(visible);
        }

        if (!visible)
        {
            return;
        }

        quad.position = _rig.position + direction.normalized * distance;

        // 카메라를 봅니다. 원반이 원점(=카메라)에서 direction 쪽에 있으므로, 카메라를
        // 향하는 방향은 -direction 입니다.
        quad.rotation = Quaternion.LookRotation(-direction.normalized, Vector3.up);

        // 크기는 거리와 무관하게 시야각으로 정합니다. 거리를 바꿔도 화면에서 같은
        // 크기로 보여야 카메라 far clip 설정에 그림이 끌려다니지 않습니다.
        float size = 2f * distance * Mathf.Tan(angularSizeDeg * 0.5f * Mathf.Deg2Rad);
        quad.localScale = new Vector3(size, size, 1f);

        if (material != null)
        {
            material.SetColor("_Color", color);
            material.SetFloat("_Opacity", opacity);
        }
    }

    private void OnDestroy()
    {
        if (_sunMaterial != null) Destroy(_sunMaterial);
        if (_moonMaterial != null) Destroy(_moonMaterial);
    }
}
