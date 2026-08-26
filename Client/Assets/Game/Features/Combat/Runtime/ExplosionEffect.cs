using UnityEngine;

/// <summary>
/// 프리미티브로 조립하는 다층 폭발 이펙트입니다 (코어 플래시, 불덩이, 잔불, 연기, 지면
/// 충격파 링, 파편, 그을음, 감쇠하는 라이트). 전부 순수 시각 효과로 콜라이더/Rigidbody가
/// 없어 물리 쿼리에 영향을 주지 않습니다.
///
/// Pool.md: "이펙트"는 반복 생성-제거 대상이라 하위 파츠(FxPart)는 PoolScope로 대여합니다.
/// 조율자인 이 루트 오브젝트 자체는 폭발마다 한 번만 생기는 저빈도 오브젝트라 그대로
/// 절차적으로 만들고 지연 파괴합니다 — 단, 하위 파츠는 이 루트의 자식으로 두지 않고
/// 월드 좌표로 독립시킵니다. 루트가 먼저 파괴돼도(Destroy(gameObject, delay)) 아직
/// 반환되지 않은 대여 중인 파츠가 함께 파괴되지 않게 하기 위함입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class ExplosionEffect : MonoBehaviour
{
    [Header("Layer counts")]
    [SerializeField] private int _fireballCount = 10;
    [SerializeField] private int _smokePuffCount = 8;
    [SerializeField] private int _emberCount = 16;
    [SerializeField] private int _debrisCount = 10;

    [Header("Timing")]
    [SerializeField] private float _flashDuration = 0.09f;
    [SerializeField] private Vector2 _fireDuration = new Vector2(0.32f, 0.5f);
    [SerializeField] private Vector2 _smokeDuration = new Vector2(1.1f, 1.8f);
    [SerializeField] private float _shockwaveDuration = 0.38f;
    [SerializeField] private float _scorchDuration = 8f;
    [SerializeField] private Vector2 _debrisLifetime = new Vector2(1.4f, 2.4f);

    [Header("Light")]
    [SerializeField] private float _lightIntensity = 9f;
    [SerializeField] private float _lightDuration = 0.26f;
    [SerializeField] private Color _lightColor = new Color(1f, 0.55f, 0.18f);

    [Header("Audio and shake")]
    [SerializeField] private bool _playAudio = true;
    [SerializeField] private float _audioVolume = 0.85f;
    [SerializeField] private float _cameraShakeStrength = 0.85f;

    private static Material _sharedFxMaterial;

    private PoolScope _poolScope;
    private Light _blastLight;
    private float _lightElapsed;

    /// <summary>중심점에 새 폭발 이펙트 GameObject를 만들고 재생합니다. poolScope를
    /// 넘기면 하위 파츠(FxPart)를 Pool에서 대여합니다 — 없으면 절차적 생성으로 대체.</summary>
    public static ExplosionEffect Spawn(Vector3 center, float radius, PoolScope poolScope = null)
    {
        GameObject go = new GameObject("ExplosionEffect");
        go.transform.position = center;

        ExplosionEffect instance = go.AddComponent<ExplosionEffect>();
        instance._poolScope = poolScope;
        instance.Play(radius);
        return instance;
    }

    public void Play(float radius)
    {
        float groundY = FindGroundHeight(transform.position);

        BuildFlash(radius);
        BuildFireball(radius);
        BuildEmbers(radius, groundY);
        BuildSmoke(radius);
        BuildShockwave(radius, groundY);
        BuildScorch(radius, groundY);
        BuildDebris(radius, groundY);
        BuildLight(radius);

        if (_playAudio)
        {
            ExplosionAudio.Play(transform.position, _audioVolume);
        }

        CameraShake.ShakeAt(transform.position, _cameraShakeStrength);

        float longest = Mathf.Max(
            _scorchDuration,
            Mathf.Max(_smokeDuration.y, _debrisLifetime.y) + 0.3f);
        Destroy(gameObject, longest + 0.3f);
    }

    private void Update()
    {
        if (_blastLight == null)
        {
            return;
        }

        _lightElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(_lightElapsed / Mathf.Max(0.01f, _lightDuration));

        float falloff = Mathf.Pow(1f - progress, 2.6f);
        float flicker = 1f + (Mathf.PerlinNoise(Time.time * 45f, 0f) - 0.5f) * 0.35f;
        _blastLight.intensity = _lightIntensity * falloff * flicker;

        if (progress >= 1f)
        {
            _blastLight.enabled = false;
            _blastLight = null;
        }
    }

    private void BuildFlash(float radius)
    {
        FxPart flash = CreatePart(ePrefabId.FX_SPARK, PrimitiveType.Sphere, Vector3.zero, "Flash");
        flash.duration = _flashDuration;
        flash.startScale = Vector3.one * (radius * 0.3f);
        flash.endScale = Vector3.one * (radius * 1.1f);
        flash.scaleEase = 4f;
        flash.startColor = new Color(1f, 0.97f, 0.82f, 1f);
        flash.endColor = new Color(1f, 0.8f, 0.45f, 0f);
        flash.colorEase = 0.6f;
        flash.velocity = Vector3.zero;
        flash.gravity = 0f;
        flash.spin = Vector3.zero;
        flash.Begin();
    }

    private void BuildFireball(float radius)
    {
        for (int i = 0; i < _fireballCount; i++)
        {
            Vector3 offset = Random.insideUnitSphere.normalized * (radius * Random.Range(0.15f, 0.5f));
            offset.y = Mathf.Abs(offset.y) * 0.7f;

            FxPart puff = CreatePart(ePrefabId.FX_SPARK, PrimitiveType.Sphere, offset, "Fire_" + i);
            puff.delay = Random.Range(0f, 0.07f);
            puff.duration = Random.Range(_fireDuration.x, _fireDuration.y);
            puff.startScale = Vector3.one * (radius * 0.12f);
            puff.endScale = Vector3.one * (radius * Random.Range(0.3f, 0.58f));
            puff.scaleEase = Random.Range(2.6f, 4f);
            puff.startColor = new Color(1f, Random.Range(0.7f, 0.9f), 0.24f, 1f);
            puff.endColor = new Color(0.5f, 0.09f, 0.03f, 0f);
            puff.colorEase = 1.5f;
            puff.velocity = offset.normalized * Random.Range(2f, 5f) + Vector3.up * 1.8f;
            puff.gravity = 0f;
            puff.drag = 2.4f;
            puff.spin = Random.insideUnitSphere * 40f;
            puff.groundY = float.NegativeInfinity;
            puff.Begin();
        }
    }

    private void BuildEmbers(float radius, float groundY)
    {
        for (int i = 0; i < _emberCount; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y) * 0.9f + 0.25f;

            float size = radius * Random.Range(0.025f, 0.06f);
            FxPart ember = CreatePart(ePrefabId.FX_SPARK, PrimitiveType.Sphere, direction * (radius * 0.2f), "Ember_" + i);
            ember.duration = Random.Range(0.5f, 1.1f);
            ember.startScale = Vector3.one * size;
            ember.endScale = Vector3.one * (size * 0.3f);
            ember.scaleEase = 1f;
            ember.startColor = new Color(1f, Random.Range(0.6f, 0.9f), 0.25f, 1f);
            ember.endColor = new Color(0.9f, 0.25f, 0.05f, 0f);
            ember.colorEase = 1.6f;
            ember.velocity = direction * Random.Range(6f, 15f);
            ember.gravity = 14f;
            ember.drag = 0.5f;
            ember.spin = Vector3.zero;
            ember.groundY = groundY + size * 0.5f;
            ember.bounce = 0.3f;
            ember.Begin();
        }
    }

    private void BuildSmoke(float radius)
    {
        for (int i = 0; i < _smokePuffCount; i++)
        {
            Vector3 offset = Random.insideUnitSphere.normalized * (radius * Random.Range(0.2f, 0.55f));
            offset.y = Mathf.Abs(offset.y) * 0.5f;

            float grey = Random.Range(0.22f, 0.45f);
            FxPart smoke = CreatePart(ePrefabId.FX_SPARK, PrimitiveType.Sphere, offset, "Smoke_" + i);
            smoke.delay = Random.Range(0.05f, 0.28f);
            smoke.duration = Random.Range(_smokeDuration.x, _smokeDuration.y);
            smoke.startScale = Vector3.one * (radius * 0.18f);
            smoke.endScale = Vector3.one * (radius * Random.Range(0.45f, 0.8f));
            smoke.scaleEase = 1.8f;
            smoke.startColor = new Color(grey, grey * 0.94f, grey * 0.9f, 0.75f);
            smoke.endColor = new Color(0.62f, 0.62f, 0.64f, 0f);
            smoke.colorEase = 1.5f;
            smoke.velocity = offset.normalized * Random.Range(0.5f, 1.4f) + Vector3.up * Random.Range(1.6f, 3f);
            smoke.gravity = 0f;
            smoke.drag = 1.1f;
            smoke.spin = Random.insideUnitSphere * 25f;
            smoke.groundY = float.NegativeInfinity;
            smoke.Begin();
        }
    }

    private void BuildShockwave(float radius, float groundY)
    {
        Vector3 position = new Vector3(transform.position.x, groundY + 0.06f, transform.position.z);
        FxPart part = CreatePartAt(ePrefabId.FX_RING, position, Quaternion.identity, "Shockwave", BuildRingVisualIfNeeded);

        part.duration = _shockwaveDuration;
        part.startScale = new Vector3(radius * 0.4f, 1f, radius * 0.4f);
        part.endScale = new Vector3(radius * 2.8f, 1f, radius * 2.8f);
        part.scaleEase = 3.4f;
        part.startColor = new Color(1f, 0.92f, 0.72f, 0.85f);
        part.endColor = new Color(1f, 0.85f, 0.6f, 0f);
        part.colorEase = 0.8f;
        part.velocity = Vector3.zero;
        part.gravity = 0f;
        part.spin = Vector3.zero;
        part.Begin();
    }

    private void BuildScorch(float radius, float groundY)
    {
        Vector3 position = new Vector3(transform.position.x, groundY + 0.03f, transform.position.z);
        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        FxPart scorch = CreatePartAt(ePrefabId.FX_TRACER, position, rotation, "Scorch",
            () => BuildFallbackPrimitive(PrimitiveType.Cylinder, "Scorch"));
        scorch.duration = _scorchDuration;

        float size = radius * Random.Range(0.9f, 1.15f);
        scorch.startScale = new Vector3(size, 0.005f, size);
        scorch.endScale = new Vector3(size * 1.05f, 0.005f, size * 1.05f);
        scorch.scaleEase = 1f;
        scorch.startColor = new Color(0.09f, 0.07f, 0.06f, 0.7f);
        scorch.endColor = new Color(0.12f, 0.1f, 0.08f, 0f);
        scorch.colorEase = 3.5f;
        scorch.velocity = Vector3.zero;
        scorch.gravity = 0f;
        scorch.spin = Vector3.zero;
        scorch.Begin();
    }

    private void BuildDebris(float radius, float groundY)
    {
        for (int i = 0; i < _debrisCount; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y) * 0.8f + 0.4f;

            float size = radius * Random.Range(0.05f, 0.11f);
            bool isCube = Random.value < 0.6f;
            ePrefabId id = isCube ? ePrefabId.FX_CUBE : ePrefabId.FX_SPARK;
            PrimitiveType fallbackShape = isCube ? PrimitiveType.Cube : PrimitiveType.Sphere;

            FxPart chunk = CreatePart(id, fallbackShape, direction * (radius * 0.25f), "Debris_" + i);
            chunk.duration = Random.Range(_debrisLifetime.x, _debrisLifetime.y);
            chunk.startScale = new Vector3(size, size * Random.Range(0.5f, 1f), size * Random.Range(0.6f, 1f));
            chunk.endScale = chunk.startScale * 0.85f;
            chunk.scaleEase = 1f;
            chunk.startColor = new Color(0.28f, 0.24f, 0.22f, 1f);
            chunk.endColor = new Color(0.28f, 0.24f, 0.22f, 0f);
            chunk.colorEase = 4.5f;
            chunk.velocity = direction * Random.Range(5f, 12f);
            chunk.gravity = 18f;
            chunk.spin = Random.insideUnitSphere * 720f;
            chunk.groundY = groundY + size * 0.4f;
            chunk.bounce = Random.Range(0.2f, 0.45f);
            chunk.Begin();
        }
    }

    private void BuildLight(float radius)
    {
        _blastLight = gameObject.AddComponent<Light>();
        _blastLight.type = LightType.Point;
        _blastLight.color = _lightColor;
        _blastLight.range = radius * 3.2f;
        _blastLight.intensity = _lightIntensity;
        _blastLight.shadows = LightShadows.None;
    }

    /// <summary>Pool 대여(있으면) 또는 절차적 생성(없으면)으로 파츠를 만들고, 이 루트가
    /// 아니라 월드 좌표(부모 없음)에 독립적으로 배치합니다 — 루트가 먼저 지연 파괴돼도
    /// 아직 반환 전인 파츠가 함께 파괴되지 않도록.</summary>
    private FxPart CreatePart(ePrefabId id, PrimitiveType fallbackShape, Vector3 localOffset, string name)
    {
        Vector3 worldPosition = transform.position + localOffset;
        return CreatePartAt(id, worldPosition, Random.rotation, name,
            fallbackShape == PrimitiveType.Cube || fallbackShape == PrimitiveType.Sphere
                ? (System.Func<GameObject>)(() => BuildFallbackPrimitive(fallbackShape, name))
                : null);
    }

    private FxPart CreatePartAt(
        ePrefabId id, Vector3 worldPosition, Quaternion worldRotation, string name,
        System.Func<GameObject> buildFallback)
    {
        FxPart part;

        if (_poolScope != null)
        {
            PoolableObject pooled = _poolScope.Rent(id);
            part = pooled.GetComponent<FxPart>();
            part.ConfigurePool(_poolScope);
        }
        else
        {
            GameObject go = buildFallback != null ? buildFallback() : BuildFallbackPrimitive(PrimitiveType.Sphere, name);
            go.name = name;
            part = go.GetComponent<FxPart>();
            if (part == null)
            {
                part = go.AddComponent<FxPart>();
            }
        }

        part.transform.SetParent(null, true);
        part.transform.SetPositionAndRotation(worldPosition, worldRotation);
        part.ResetForReuse();
        return part;
    }

    private static GameObject BuildFallbackPrimitive(PrimitiveType type, string name)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;

        Collider partCollider = part.GetComponent<Collider>();
        if (partCollider != null)
        {
            Object.Destroy(partCollider);
        }

        Renderer partRenderer = part.GetComponent<Renderer>();
        if (partRenderer != null)
        {
            partRenderer.sharedMaterial = GetSharedFxMaterial();
            partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            partRenderer.receiveShadows = false;
        }

        return part;
    }

    /// <summary>FX_RING 풀이 없을 때(테스트 등)의 대체 경로 — 링 메쉬를 직접 만듭니다.</summary>
    private GameObject BuildRingVisualIfNeeded()
    {
        GameObject ring = new GameObject("Shockwave");
        ring.AddComponent<MeshFilter>().sharedMesh = GetRingMesh();
        MeshRenderer renderer = ring.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = GetSharedFxMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ring;
    }

    private static Material GetSharedFxMaterial()
    {
        if (_sharedFxMaterial != null)
        {
            return _sharedFxMaterial;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        _sharedFxMaterial = new Material(shader) { name = "Combat_FxShared" };
        return _sharedFxMaterial;
    }

    private static float FindGroundHeight(Vector3 center)
    {
        if (Physics.Raycast(center + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit,
                30f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }

        return center.y;
    }

    private static Mesh _cachedRingMesh;

    private static Mesh GetRingMesh()
    {
        if (_cachedRingMesh != null)
        {
            return _cachedRingMesh;
        }

        const int segments = 48;
        const float outerRadius = 0.5f;
        const float innerRadius = 0.38f;

        Vector3[] vertices = new Vector3[segments * 2];
        int[] triangles = new int[segments * 6];

        for (int i = 0; i < segments; i++)
        {
            float angle = (float)i / segments * Mathf.PI * 2f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            vertices[i * 2] = direction * innerRadius;
            vertices[i * 2 + 1] = direction * outerRadius;

            int next = (i + 1) % segments;
            int t = i * 6;
            triangles[t] = i * 2;
            triangles[t + 1] = next * 2;
            triangles[t + 2] = i * 2 + 1;
            triangles[t + 3] = i * 2 + 1;
            triangles[t + 4] = next * 2;
            triangles[t + 5] = next * 2 + 1;
        }

        _cachedRingMesh = new Mesh { name = "ShockwaveRing" };
        _cachedRingMesh.vertices = vertices;
        _cachedRingMesh.triangles = triangles;
        _cachedRingMesh.RecalculateNormals();
        _cachedRingMesh.RecalculateBounds();
        return _cachedRingMesh;
    }
}
