using UnityEngine;

/// <summary>
/// 밖에 떨어져 있는 그림 위에 서는 빛기둥입니다.
/// </summary>
/// <remarks>
/// <b>메시는 에셋에서, 재질은 코드에서 만듭니다.</b> Synty PolygonParticleFX 의
/// <c>FX_LightRayRound_01</c>(<see cref="ePrefabId.FX_STOLEN_ARTWORK_BEAM"/>) 메시를
/// 빌려 오되 <b>팩의 머티리얼은 쓰지 않습니다</b> — 빌트인 레거시 셰이더라 URP 에서
/// 분홍으로 보입니다. 카탈로그에 없으면 <b>실린더로 물러납니다</b>: 팩은 .gitignore
/// 대상이라, 반출되지 않은 저장소에서도 기둥은 서야 합니다(<c>Docs/THIRD_PARTY_ASSETS.md</c>).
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

    /// <summary>카탈로그에서 받은 기둥 프리팹입니다. 없으면 실린더를 씁니다.</summary>
    private GameObject _beamPrefab;

    /// <summary>그림 중심에서 기둥 <b>피벗</b>까지의 높이입니다.</summary>
    /// <remarks>
    /// 메시마다 피벗이 다릅니다 — 실린더는 한가운데지만 라이트레이는 꼭대기입니다.
    /// 그래서 상수로 두지 않고 <see cref="Fit"/> 가 실제 bounds 로 계산합니다.
    /// </remarks>
    private float _pivotOffset = BaseOffset + Height * 0.5f;

    /// <summary>쓸 기둥 프리팹을 알려 줍니다. 기둥을 세우기 전에 불러야 합니다.</summary>
    /// <remarks>
    /// <c>null</c> 이면 실린더로 물러납니다 — 팩이 반출되지 않은 저장소 대비입니다
    /// (<c>CatBootstrap</c> 이 기절 별을 못 찾아도 기절 판정은 돌게 두는 것과 같습니다).
    ///
    /// <b>메시만 떼어 오지 않고 프리팹째 세웁니다.</b> 라이트레이는
    /// <see cref="SkinnedMeshRenderer"/> 이고 뼈 세 개(<c>Light_Shaft_Base</c> →
    /// <c>Manip</c> → <c>Null</c>)에 각각 오프셋이 들어 있어, 메시만 떼어
    /// <see cref="MeshFilter"/> 에 물리면 바인드 포즈만큼 어긋납니다.
    ///
    /// 이미 서 있는 기둥은 바꾸지 않습니다. 세울 때 한 번 정해지고, 중간에 프리팹이
    /// 바뀔 일도 없습니다.
    /// </remarks>
    public void UsePrefab(GameObject prefab)
    {
        if (_beam == null) _beamPrefab = prefab;
    }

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
            transform.position + Vector3.up * _pivotOffset,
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
            Renderer existingRenderer = _beam.GetComponentInChildren<Renderer>(true);
            if (existingRenderer != null) _material = existingRenderer.material;
            Fit(existingRenderer);
            return;
        }

        GameObject beam = _beamPrefab != null ? Instantiate(_beamPrefab) : BuildCylinder();

        // <b>그림 계층에 넣기 전에 끕니다.</b> 켜진 채로 Rigidbody 밑에 들어가면, 프리팹에
        // 콜라이더가 하나라도 있을 때 클래스 주석의 그 사고(복합 콜라이더)가 납니다.
        // 지금 프리팹에는 없지만 팩을 바꾸면 생길 수 있어 가드를 둡니다.
        beam.SetActive(false);
        DisableColliders(beam);

        beam.name = ChildName;
        _beam = beam.transform;
        _beam.SetParent(transform, worldPositionStays: false);
        _beam.localPosition = Vector3.zero;
        _beam.localRotation = Quaternion.identity;
        _beam.localScale = Vector3.one;

        _material = BuildBeamMaterial();

        Renderer renderer = beam.GetComponentInChildren<Renderer>(true);
        if (renderer != null)
        {
            // 팩 머티리얼(Legacy Shaders/Particles/Additive)을 그대로 두면 URP 에서
            // 분홍입니다. 여기서 URP/Lit 가산 합성으로 갈아 끼웁니다.
            renderer.material = _material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        Fit(renderer);
    }

    /// <summary>카탈로그에 프리팹이 없을 때 쓰는 실린더입니다.</summary>
    private static GameObject BuildCylinder()
    {
        GameObject beam = new GameObject(ChildName);
        beam.AddComponent<MeshFilter>().sharedMesh = CylinderMesh();
        beam.AddComponent<MeshRenderer>();
        return beam;
    }

    /// <summary>콜라이더가 딸려 와도 물리에 끼지 못하게 막습니다.</summary>
    /// <remarks>
    /// <b>지우지 않고 끕니다.</b> <c>Destroy</c> 는 프레임 끝에야 돌아서 그 사이에 그림
    /// <see cref="Rigidbody"/> 밑으로 들어가면 늦습니다 — <c>enabled = false</c> 는 즉시입니다.
    /// </remarks>
    private static void DisableColliders(GameObject root)
    {
        Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
        for (int index = 0; index < colliders.Length; index++)
        {
            colliders[index].enabled = false;
        }
    }

    /// <summary>기둥 굵기·높이와 피벗 자리를 실제 bounds 로 맞춥니다.</summary>
    /// <remarks>
    /// <b>피벗이 메시마다 다릅니다.</b> 실린더는 한가운데지만 Synty 라이트레이는
    /// <b>꼭대기</b>라 피벗에서 아래로 1.83m 늘어집니다(하늘에서 내려오는 빛줄기용으로
    /// 만든 것입니다). 그래서 자리를 상수로 박지 않고 "밑면이 <see cref="BaseOffset"/>
    /// 에 온다"는 규칙만 지켜 bounds 에서 되풉니다 — 메시를 뒤집을 필요가 없습니다.
    ///
    /// 실린더를 넣으면 예전과 같은 값이 나옵니다(높이 2 → 7배, 피벗 = BaseOffset + 7).
    /// </remarks>
    private void Fit(Renderer renderer)
    {
        if (_beam == null) return;

        Bounds local = LocalBounds(renderer);
        if (local.size.y <= 0.0001f) return;

        float heightScale = Height / local.size.y;
        float width = Mathf.Max(local.size.x, local.size.z);
        float widthScale = width > 0.0001f ? Radius * 2f / width : 1f;

        _beam.localScale = new Vector3(widthScale, heightScale, widthScale);

        // 밑면을 BaseOffset 에 앉힙니다. min 이 음수면 피벗이 그만큼 올라갑니다.
        _pivotOffset = BaseOffset - local.min.y * heightScale;
    }

    /// <summary>렌더러의 bounds 를 <b>기둥 루트 기준</b>으로 옮겨 옵니다.</summary>
    /// <remarks>
    /// 메시가 기둥 루트 바로 밑에 있으리라는 보장이 없어(라이트레이는 뼈 세 개를 거칩니다)
    /// 루트까지의 변환을 태웁니다. 지금 프리팹에서는 그 변환이 항등이라 값이 그대로
    /// 나오지만, 다른 프리팹으로 갈아 끼우면 여기가 받아 냅니다.
    /// 켜지지 않은 오브젝트에서도 쓸 수 있도록 <c>Renderer.bounds</c>(월드 AABB) 대신
    /// 메시 bounds 에서 시작합니다.
    /// </remarks>
    private Bounds LocalBounds(Renderer renderer)
    {
        if (renderer == null) return new Bounds(Vector3.zero, Vector3.zero);

        Bounds source;
        if (renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
        {
            // <b>localBounds 를 쓰면 안 됩니다.</b> 그 값은 렌더러 트랜스폼이 아니라
            // <b>루트 본 기준</b>이라, 라이트레이처럼 루트 본(<c>Light_Shaft_Base</c>)이
            // z축으로 90도 돌아 있으면 높이 축이 x 로 넘어갑니다 — 실측:
            // localBounds size=(1.83, 2.00, 2.00), sharedMesh.bounds size=(2.00, 1.83, 2.00).
            // 그대로 읽으면 세로 배율이 7.65 가 아니라 7.00 이 나와 기둥이 짧아집니다.
            source = skinned.sharedMesh.bounds;
        }
        else
        {
            MeshFilter filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
            {
                return new Bounds(Vector3.zero, Vector3.zero);
            }

            source = filter.sharedMesh.bounds;
        }

        Matrix4x4 toBeam = _beam.worldToLocalMatrix * renderer.transform.localToWorldMatrix;

        Vector3 center = source.center;
        Vector3 extents = source.extents;
        var result = new Bounds(toBeam.MultiplyPoint3x4(center), Vector3.zero);

        for (int corner = 0; corner < 8; corner++)
        {
            var offset = new Vector3(
                (corner & 1) == 0 ? -extents.x : extents.x,
                (corner & 2) == 0 ? -extents.y : extents.y,
                (corner & 4) == 0 ? -extents.z : extents.z);
            result.Encapsulate(toBeam.MultiplyPoint3x4(center + offset));
        }

        return result;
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
