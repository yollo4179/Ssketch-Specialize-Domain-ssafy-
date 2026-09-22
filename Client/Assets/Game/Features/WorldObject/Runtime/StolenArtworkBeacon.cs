using UnityEngine;

/// <summary>
/// 밖에 떨어져 있는 그림 위에 서는 빛기둥입니다.
/// </summary>
/// <remarks>
/// <b>에셋 없이 만듭니다.</b> 쓸 만한 빛기둥 프리팹이 서드파티 팩에 없고, 있다 해도
/// 팩 하나를 이것 하나 때문에 반출해야 합니다(<c>Docs/THIRD_PARTY_ASSETS.md</c>).
/// <c>House.BuildFlag</c> 가 깃발을 프리미티브로 세우는 것과 같은 판단입니다.
///
/// <b>콜라이더를 한 번도 만들지 않습니다.</b> 예전에는 <c>CreatePrimitive</c>로 만든 뒤
/// <c>Destroy(collider)</c>로 지웠는데, <c>Destroy</c>는 <b>프레임 끝에야</b> 실행됩니다.
/// 그 사이에 14m 짜리 캡슐이 그림 <see cref="Rigidbody"/>의 자식으로 붙어 <b>복합
/// 콜라이더</b>가 되고, 땅과 집을 관통한 채로 물리가 풀리면서 그림이 통째로 튕겨
/// 날아갔습니다. 그래서 지금은 메시만 빌려 오고 콜라이더가 달린 오브젝트는 그림
/// 계층에 <b>들어가지조차 않습니다</b>.
///
/// <b>한 번 만들고 켜고 끄기만 합니다.</b> 매번 만들고 부수면 위 문제가 매번 재발합니다.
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

    /// <summary>기둥 색입니다. 알파가 낮을수록 연합니다.</summary>
    /// <remarks>
    /// 처음 값(a=0.42)은 너무 진해서 기둥이 그림과 주변을 가렸습니다. 찾는 표시이지
    /// 화면을 채우는 연출이 아니므로 옅게 둡니다.
    /// </remarks>
    private static readonly Color BeamColor = new Color(1f, 0.88f, 0.45f, 0.18f);

    /// <summary>스스로 내는 빛입니다. 1을 넘겨야 HDR 로 번져 "빛나는" 느낌이 납니다.</summary>
    private static readonly Color GlowColor = new Color(1f, 0.78f, 0.25f) * 2.2f;

    /// <summary>실린더 메시입니다. 모든 빛기둥이 같은 것을 함께 씁니다.</summary>
    private static Mesh _cylinderMesh;

    /// <summary>
    /// 기본 실린더 메시를 한 번만 빌려 옵니다.
    /// </summary>
    /// <remarks>
    /// <c>CreatePrimitive</c> 는 콜라이더를 달고 나옵니다. 그래서 만들자마자
    /// <b>바로 비활성화</b>해 물리에 등록될 틈을 주지 않고, 메시만 챙긴 뒤 버립니다.
    /// 이 임시 오브젝트는 그림 계층에 붙지 않으므로 복합 콜라이더가 되지 않습니다.
    /// </remarks>
    private static Mesh CylinderMesh()
    {
        if (_cylinderMesh != null) return _cylinderMesh;

        GameObject temporary = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        temporary.SetActive(false);
        _cylinderMesh = temporary.GetComponent<MeshFilter>().sharedMesh;
        Destroy(temporary);
        return _cylinderMesh;
    }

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
        // 발광도 같이 흔듭니다. 이것만 고정하면 깜빡임이 거의 안 보입니다.
        _material.SetColor("_EmissionColor", GlowColor * Mathf.Lerp(0.55f, 1f, pulse));

        // 자리와 각도를 <b>월드 기준으로</b> 다시 잡습니다.
        //
        // 로컬 오프셋만 주면 그림이 누웠거나 구르는 동안 밑동이 부모 회전에 휘둘려
        // 기둥이 그림에서 떨어져 나가 날아다니는 것처럼 보입니다. 떨어뜨린 그림은
        // 물리로 구르므로 이 경우가 기본값에 가깝습니다.
        _beam.SetPositionAndRotation(
            transform.position + Vector3.up * (BaseOffset + Height * 0.5f),
            Quaternion.identity);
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

        // 콜라이더 없는 순수 렌더 오브젝트입니다. CreatePrimitive 를 쓰지 않는 이유는
        // 클래스 주석 참고 — 한 프레임짜리 콜라이더가 그림을 날려 버립니다.
        GameObject beam = new GameObject(ChildName);
        beam.AddComponent<MeshFilter>().sharedMesh = CylinderMesh();
        beam.AddComponent<MeshRenderer>();

        _beam = beam.transform;
        _beam.SetParent(transform, worldPositionStays: false);

        // Cylinder 는 높이 2 짜리라 절반을 씁니다. 자리와 각도는 Update 가 월드 기준으로
        // 잡으므로 여기서는 크기만 정합니다.
        _beam.localScale = new Vector3(Radius * 2f, Height * 0.5f, Radius * 2f);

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
        // <b>Unlit 을 쓰면 빌드에서 보라색이 됩니다.</b> 그 셰이더는 Always Included 에도
        // 없고 씬 재질도 쓰지 않아 빌드에서 스트립됩니다. 그러면 Shader.Find 가 null 을
        // 돌려주고 new Material(null) 이 Unity 의 마젠타 대체 재질이 됩니다 — 에디터에서는
        // 멀쩡하고 빌드에서만 보라색으로 나오는 이유입니다.
        //
        // Lit 은 씬 재질이 쓰고 있어 항상 빌드에 들어갑니다(House.BuildFlag 도 이것을 씁니다).
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            LogPrinter.LogWarning("[빛기둥] URP/Lit 셰이더를 찾지 못했습니다 — 기둥이 보라색으로 나옵니다.");
            shader = Shader.Find("Sprites/Default");
        }

        Material material = new Material(shader);

        material.SetFloat("_Surface", 1f);   // Transparent
        material.SetFloat("_Blend", 2f);     // Additive — 겹칠수록 밝아집니다
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.SetColor("_BaseColor", BeamColor);

        // Lit 은 빛을 받아야 보이므로, 밤에 어두워지지 않도록 스스로 빛나게 합니다.
        // "연하지만 빛나는" 느낌은 알파를 낮게 두고 발광을 올려서 만듭니다.
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        material.SetColor("_EmissionColor", GlowColor);

        return material;
    }
}
