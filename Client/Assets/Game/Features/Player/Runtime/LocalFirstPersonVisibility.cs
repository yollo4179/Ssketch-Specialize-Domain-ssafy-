using System;
using UnityEngine;

public sealed class LocalFirstPersonVisibility : MonoBehaviour
{
    [SerializeField] private Transform _visualRoot;

    private Renderer[] _renderers;

    private void Awake()
    {
        if (_visualRoot != null)
        {
            CacheRenderers();
        }
    }

    private void Start()
    {
        EnsureInitialized();
    }

    public void Configure(Transform visualRoot)
    {
        _visualRoot = visualRoot != null
            ? visualRoot
            : throw new ArgumentNullException(
                nameof(visualRoot), "플레이어 모델 루트가 전달되지 않았습니다.");
        CacheRenderers();
    }

    private void CacheRenderers()
    {
        _renderers = _visualRoot.GetComponentsInChildren<Renderer>(true);
    }

    public void SetFirstPerson(bool isFirstPerson)
    {
        EnsureInitialized();

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
            {
                _renderers[i].forceRenderingOff = isFirstPerson;
            }
        }
    }

    private void OnDisable()
    {
        if (_renderers != null)
        {
            SetFirstPerson(false);
        }
    }

    private void EnsureInitialized()
    {
        if (_renderers != null)
        {
            return;
        }

        if (_visualRoot == null)
        {
            throw new InvalidOperationException("플레이어 모델 루트가 연결되지 않았습니다.");
        }

        CacheRenderers();
    }
}

/// <summary>
/// 로컬·원격 구분 없이 캐릭터 외형 하나에 디더 머티리얼을 적용하는 런타임 핸들입니다.
/// MonoBehaviour가 아니므로 원격 프리팹에 로컬 전용 컴포넌트를 다시 붙이지 않습니다.
/// </summary>
internal sealed class CharacterDitherFade : IDisposable
{
    private const string ShaderResource = "Shaders/DrawingDitherFade";
    private const float VisibleRatio = 0.22f;
    private const float FadeSeconds = 0.14f;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int CullId = Shader.PropertyToID("_Cull");
    private static readonly int FadeId = Shader.PropertyToID("_Fade");

    private static Shader _shader;
    private static bool _reportedMissingShader;

    private readonly Renderer[] _renderers;
    private Material[][] _originalMaterials;
    private Material[][] _fadeMaterials;
    private bool _fadeRequested;
    private bool _materialsApplied;
    private float _visibility = 1f;

    public CharacterDitherFade(Transform visualRoot)
    {
        VisualRoot = visualRoot != null
            ? visualRoot
            : throw new ArgumentNullException(nameof(visualRoot));
        _renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
    }

    public Transform VisualRoot { get; }

    public void SetFaded(bool enabled, bool immediate = false)
    {
        _fadeRequested = enabled;

        if (enabled && !_materialsApplied && !ApplyMaterials())
        {
            return;
        }

        if (!_materialsApplied || !immediate)
        {
            return;
        }

        _visibility = enabled ? VisibleRatio : 1f;
        ApplyVisibility();
        if (!enabled) RestoreMaterials();
    }

    public void Tick(float unscaledDeltaTime)
    {
        if (!_materialsApplied)
        {
            return;
        }

        float target = _fadeRequested ? VisibleRatio : 1f;
        _visibility = Mathf.MoveTowards(
            _visibility,
            target,
            Mathf.Max(0f, unscaledDeltaTime) / FadeSeconds);
        ApplyVisibility();

        if (!_fadeRequested && Mathf.Approximately(_visibility, 1f))
        {
            RestoreMaterials();
        }
    }

    /// <summary>현재 활성 외형 Renderer를 합친 월드 경계를 구합니다.</summary>
    public bool TryGetWorldBounds(out Bounds combined)
    {
        combined = default;
        if (VisualRoot == null)
        {
            return false;
        }

        bool hasBounds = false;
        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer renderer = _renderers[i];
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy
                || renderer.forceRenderingOff)
            {
                continue;
            }

            if (!hasBounds)
            {
                combined = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                combined.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    /// <summary>현재 외형 Renderer를 합친 화면 사각형과 가장 가까운 깊이를 구합니다.</summary>
    public bool TryGetScreenBounds(Camera camera, out Rect screenRect, out float minimumDepth)
    {
        screenRect = default;
        minimumDepth = float.MaxValue;
        if (camera == null || !TryGetWorldBounds(out Bounds combined))
        {
            return false;
        }

        Vector3 center = combined.center;
        Vector3 extents = combined.extents;
        float minX = float.MaxValue;
        float minY = float.MaxValue;
        float maxX = float.MinValue;
        float maxY = float.MinValue;
        bool hasVisibleCorner = false;

        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 worldCorner = center + Vector3.Scale(extents, new Vector3(x, y, z));
            Vector3 screenPoint = camera.WorldToScreenPoint(worldCorner);
            if (screenPoint.z <= camera.nearClipPlane)
            {
                continue;
            }

            hasVisibleCorner = true;
            minimumDepth = Mathf.Min(minimumDepth, screenPoint.z);
            minX = Mathf.Min(minX, screenPoint.x);
            minY = Mathf.Min(minY, screenPoint.y);
            maxX = Mathf.Max(maxX, screenPoint.x);
            maxY = Mathf.Max(maxY, screenPoint.y);
        }

        if (!hasVisibleCorner || maxX <= minX || maxY <= minY)
        {
            return false;
        }

        screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return true;
    }

    public void Dispose()
    {
        _fadeRequested = false;
        RestoreMaterials();
    }

    private bool ApplyMaterials()
    {
        if (_shader == null) _shader = Resources.Load<Shader>(ShaderResource);
        if (_shader == null)
        {
            if (!_reportedMissingShader)
            {
                _reportedMissingShader = true;
                LogPrinter.LogError("그림 편집용 캐릭터 디더 셰이더를 불러오지 못했습니다.");
            }
            return false;
        }

        _originalMaterials = new Material[_renderers.Length][];
        _fadeMaterials = new Material[_renderers.Length][];

        for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
        {
            Renderer renderer = _renderers[rendererIndex];
            if (renderer == null) continue;

            Material[] originals = renderer.sharedMaterials;
            Material[] replacements = new Material[originals.Length];
            _originalMaterials[rendererIndex] = originals;
            _fadeMaterials[rendererIndex] = replacements;

            for (int materialIndex = 0; materialIndex < originals.Length; materialIndex++)
            {
                Material original = originals[materialIndex];
                if (original == null) continue;

                var replacement = new Material(_shader)
                {
                    name = original.name + " (Drawing Dither)",
                    hideFlags = HideFlags.DontSave,
                };
                CopyAppearance(original, replacement);
                replacement.SetFloat(FadeId, _visibility);
                replacements[materialIndex] = replacement;
            }

            renderer.sharedMaterials = replacements;
        }

        _materialsApplied = true;
        return true;
    }

    private static void CopyAppearance(Material source, Material destination)
    {
        Texture texture = source.HasProperty(BaseMapId)
            ? source.GetTexture(BaseMapId)
            : source.HasProperty(MainTexId) ? source.GetTexture(MainTexId) : null;
        if (texture != null)
        {
            destination.SetTexture(BaseMapId, texture);
            int textureProperty = source.HasProperty(BaseMapId) ? BaseMapId : MainTexId;
            destination.SetTextureScale(BaseMapId, source.GetTextureScale(textureProperty));
            destination.SetTextureOffset(BaseMapId, source.GetTextureOffset(textureProperty));
        }

        Color color = source.HasProperty(BaseColorId)
            ? source.GetColor(BaseColorId)
            : source.HasProperty(ColorId) ? source.GetColor(ColorId) : Color.white;
        destination.SetColor(BaseColorId, color);
        if (source.HasProperty(CullId)) destination.SetFloat(CullId, source.GetFloat(CullId));
    }

    private void ApplyVisibility()
    {
        if (_fadeMaterials == null) return;

        for (int rendererIndex = 0; rendererIndex < _fadeMaterials.Length; rendererIndex++)
        {
            Material[] materials = _fadeMaterials[rendererIndex];
            if (materials == null) continue;

            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                if (materials[materialIndex] != null)
                    materials[materialIndex].SetFloat(FadeId, _visibility);
            }
        }
    }

    private void RestoreMaterials()
    {
        if (!_materialsApplied)
        {
            return;
        }

        for (int rendererIndex = 0; rendererIndex < _renderers.Length; rendererIndex++)
        {
            Renderer renderer = _renderers[rendererIndex];
            if (renderer != null && _originalMaterials[rendererIndex] != null)
                renderer.sharedMaterials = _originalMaterials[rendererIndex];

            Material[] materials = _fadeMaterials[rendererIndex];
            if (materials == null) continue;
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                if (materials[materialIndex] != null)
                    UnityEngine.Object.Destroy(materials[materialIndex]);
            }
        }

        _originalMaterials = null;
        _fadeMaterials = null;
        _materialsApplied = false;
        _visibility = 1f;
    }
}
