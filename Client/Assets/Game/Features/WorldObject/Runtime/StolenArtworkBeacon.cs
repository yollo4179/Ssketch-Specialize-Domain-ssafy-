using UnityEngine;

/// <summary>
/// 밖에 떨어져 있는 그림 위에 서는 빛기둥입니다.
/// </summary>
/// <remarks>
/// <b>에셋 없이 만듭니다.</b> 쓸 만한 빛기둥 프리팹이 서드파티 팩에 없고, 있다 해도
/// 팩 하나를 이것 하나 때문에 반출해야 합니다(<c>Docs/THIRD_PARTY_ASSETS.md</c>).
/// <c>House.BuildFlag</c> 가 깃발을 프리미티브로 세우는 것과 같은 판단입니다.
///
/// <b>콜라이더를 지웁니다.</b> 프리미티브는 콜라이더를 달고 나오는데, 그대로 두면
/// 그림을 든 사람이 자기 머리 위 기둥에 걸려 못 움직이고, 집 배달 존
/// (<see cref="House"/>의 SphereCollider 트리거)도 이 기둥에 반응합니다.
/// </remarks>
[DisallowMultipleComponent]
public sealed class StolenArtworkBeacon : MonoBehaviour
{
    private const string ChildName = "StolenBeacon";

    /// <summary>기둥 높이(m)입니다. 지붕과 나무 위로 보여야 찾는 의미가 있습니다.</summary>
    private const float Height = 14f;

    private const float Radius = 0.55f;

    /// <summary>그림 중심에서 기둥 밑동까지의 높이입니다. 바닥을 파고들지 않게 합니다.</summary>
    private const float BaseOffset = -0.5f;

    private static readonly Color BeamColor = new Color(1f, 0.82f, 0.28f, 0.42f);

    private Transform _beam;
    private Material _material;
    private bool _visible;

    /// <summary>기둥을 켜고 끕니다. 같은 값을 다시 넣으면 아무 일도 하지 않습니다.</summary>
    public void SetVisible(bool visible)
    {
        if (_visible == visible && _beam != null) return;

        _visible = visible;
        if (visible) EnsureBuilt();
        if (_beam != null) _beam.gameObject.SetActive(visible);
    }

    private void Update()
    {
        if (!_visible || _material == null) return;

        // 가만히 서 있으면 배경으로 묻힙니다. 천천히 밝기를 흔들어 눈에 걸리게 합니다.
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3.2f);
        Color color = BeamColor;
        color.a = Mathf.Lerp(BeamColor.a * 0.45f, BeamColor.a, pulse);
        _material.SetColor("_BaseColor", color);

        // 기둥은 그림과 함께 돌면 안 됩니다 — 하늘로 곧게 서야 기둥으로 읽힙니다.
        _beam.rotation = Quaternion.identity;
    }

    private void OnDestroy()
    {
        if (_material != null) Destroy(_material);
    }

    private void EnsureBuilt()
    {
        if (_beam != null) return;

        Transform existing = transform.Find(ChildName);
        if (existing != null)
        {
            _beam = existing;
            Renderer existingRenderer = _beam.GetComponent<Renderer>();
            if (existingRenderer != null) _material = existingRenderer.material;
            return;
        }

        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beam.name = ChildName;

        Collider collider = beam.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        _beam = beam.transform;
        _beam.SetParent(transform, worldPositionStays: false);

        // Cylinder 는 높이 2 짜리라 절반을 씁니다. 밑동이 그림 아래에서 시작하도록 올립니다.
        _beam.localScale = new Vector3(Radius * 2f, Height * 0.5f, Radius * 2f);
        _beam.localPosition = new Vector3(0f, BaseOffset + Height * 0.5f, 0f);

        _material = BuildBeamMaterial();

        Renderer renderer = beam.GetComponent<Renderer>();
        renderer.material = _material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    /// <summary>
    /// 가산 합성 반투명 재질입니다.
    /// </summary>
    /// <remarks>
    /// URP 셰이더는 <c>_Surface</c> 하나만 바꿔서는 안 됩니다 — 실제 합성은
    /// <c>_SrcBlend</c>/<c>_DstBlend</c>/<c>_ZWrite</c> 와 렌더 큐가 정하고, 이것들은
    /// 머티리얼 인스펙터가 대신 써 주는 값이라 코드로 만들면 직접 넣어야 합니다.
    /// 빠뜨리면 불투명한 노란 기둥이 서서 그림을 가립니다.
    /// </remarks>
    private static Material BuildBeamMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material material = new Material(shader);

        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.SetColor("_BaseColor", BeamColor);

        return material;
    }
}
