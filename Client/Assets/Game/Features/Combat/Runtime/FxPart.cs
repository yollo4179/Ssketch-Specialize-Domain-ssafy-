using UnityEngine;

/// <summary>
/// 이펙트를 구성하는 짧게 사는 시각 조각 하나(불꽃 뭉치, 연기, 충격파 링, 잔불, 파편 등).
/// 스스로 스케일/색/탄도 운동을 애니메이션하고 파괴됩니다. 색은
/// MaterialPropertyBlock으로 써서 공유 머티리얼 에셋을 인스턴스화/수정하지 않습니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class FxPart : MonoBehaviour
{
    [Header("Timing")]
    public float delay;
    public float duration = 1f;

    [Header("Scale")]
    public Vector3 startScale = Vector3.one;
    public Vector3 endScale = Vector3.one;
    public float scaleEase = 3f;

    [Header("Tint")]
    public Color startColor = Color.white;
    public Color endColor = new Color(1f, 1f, 1f, 0f);
    public float colorEase = 1f;

    [Header("Motion")]
    public Vector3 velocity;
    public float gravity;
    public float drag;
    public Vector3 spin;

    [Header("Ground")]
    public float groundY = float.NegativeInfinity;
    public float bounce = 0.35f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float _elapsed;
    private bool _begun;
    private Renderer _partRenderer;
    private MaterialPropertyBlock _block;
    private Vector3 _currentVelocity;
    private PoolScope _poolScope;
    private PoolableObject _poolable;

    /// <summary>Pool에서 대여해 쓰는 경우 호출 — 수명이 끝나면 Destroy 대신 Return합니다.
    /// 호출하지 않으면(직접 Instantiate된 경우) 기존처럼 Destroy됩니다.</summary>
    public void ConfigurePool(PoolScope poolScope)
    {
        _poolScope = poolScope;
        if (_poolable == null)
        {
            _poolable = GetComponent<PoolableObject>();
        }
    }

    /// <summary>Pool에서 재대여한 인스턴스를 새 이펙트로 다시 쓰기 전에 호출합니다.
    /// Begin()의 완료 가드(_begun)와 경과 시간을 초기화합니다.</summary>
    public void ResetForReuse()
    {
        _begun = false;
        _elapsed = 0f;
        _currentVelocity = Vector3.zero;
    }

    /// <summary>필드를 설정한 뒤 호출해야 하는 시작 상태 적용입니다. AddComponent는
    /// Awake를 즉시 실행하므로(설정 전), Start까지 기다리면 기본 스케일/색으로 한 프레임
    /// 렌더링됩니다. 두 번 호출해도 안전합니다.</summary>
    public void Begin()
    {
        if (_begun)
        {
            return;
        }

        _begun = true;

        _partRenderer = GetComponent<Renderer>();
        _block = new MaterialPropertyBlock();
        _currentVelocity = velocity;

        transform.localScale = startScale;
        ApplyColor(startColor);

        if (delay > 0f && _partRenderer != null)
        {
            _partRenderer.enabled = false;
        }
    }

    private void Update()
    {
        if (!_begun)
        {
            Begin();
        }

        _elapsed += Time.deltaTime;

        if (_elapsed < delay)
        {
            return;
        }

        if (_partRenderer != null && !_partRenderer.enabled)
        {
            _partRenderer.enabled = true;
        }

        float life = Mathf.Max(0.01f, duration);
        float progress = Mathf.Clamp01((_elapsed - delay) / life);

        float scaleProgress = 1f - Mathf.Pow(1f - progress, Mathf.Max(1f, scaleEase));
        transform.localScale = Vector3.Lerp(startScale, endScale, scaleProgress);

        float colorProgress = Mathf.Pow(progress, Mathf.Max(0.01f, colorEase));
        ApplyColor(Color.Lerp(startColor, endColor, colorProgress));

        Integrate(Time.deltaTime);

        if (progress >= 1f)
        {
            Release();
        }
    }

    /// <summary>Pool.md 5절: 대여한 오브젝트는 직접 파괴하지 않는다 — Pool 소속이면
    /// Return, 아니면(직접 Instantiate된 경우) Destroy.</summary>
    private void Release()
    {
        if (_poolScope != null && _poolable != null)
        {
            _poolScope.Return(_poolable);
            return;
        }

        Destroy(gameObject);
    }

    private void Integrate(float deltaTime)
    {
        if (_currentVelocity == Vector3.zero && gravity == 0f && spin == Vector3.zero)
        {
            return;
        }

        _currentVelocity += Vector3.down * gravity * deltaTime;

        if (drag > 0f)
        {
            _currentVelocity *= Mathf.Clamp01(1f - drag * deltaTime);
        }

        Vector3 next = transform.position + _currentVelocity * deltaTime;

        if (next.y < groundY)
        {
            next.y = groundY;
            _currentVelocity = new Vector3(
                _currentVelocity.x * 0.6f,
                -_currentVelocity.y * bounce,
                _currentVelocity.z * 0.6f);
            spin *= 0.5f;
        }

        transform.position = next;
        transform.Rotate(spin * deltaTime, Space.Self);
    }

    private void ApplyColor(Color color)
    {
        if (_partRenderer == null)
        {
            return;
        }

        if (_block == null)
        {
            _block = new MaterialPropertyBlock();
        }

        _partRenderer.GetPropertyBlock(_block);
        _block.SetColor(BaseColorId, color);
        _block.SetColor(ColorId, color);
        _partRenderer.SetPropertyBlock(_block);
    }
}
