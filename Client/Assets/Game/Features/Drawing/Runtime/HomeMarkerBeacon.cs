using UnityEngine;

/// <summary>
/// 밤 동안 <b>내 집</b> 지붕 위에 떠 있는 삼각뿔 표식입니다.
/// </summary>
/// <remarks>
/// <para>
/// 집은 넷 다 같은 모양이고, 주인을 알려 주는 것은 지붕 위 깃발 하나뿐입니다. 그 깃발은
/// 런타임에 만들어지는 가로 0.36m 짜리 상자라(<see cref="House"/>의 <c>BuildFlag</c>),
/// 집 폭(5.4m)의 7% 도 되지 않습니다. 몇 걸음만 떨어져도 한 픽셀 밑으로 사라지고 밤에는
/// 광원까지 부족해 색조차 읽히지 않습니다 — 구분 규칙이 없는 것이 아니라 신호가 약합니다.
/// </para>
/// <para>
/// <b>Unlit 으로 칠합니다.</b> 밤에 안 보이는 것이 애초 문제라, 조명을 받는 재질로 두면
/// 같은 문제를 반복합니다. Unlit 은 주변 광량과 무관하게 지정한 색 그대로 나옵니다.
/// </para>
/// <para>
/// <b>빌보드를 쓰지 않습니다.</b> 납작한 삼각형을 카메라 쪽으로 돌리는 방법도 있지만, 매
/// 프레임 회전을 다시 잡아야 하고 옆에서 보면 종이처럼 얇아집니다. 사각뿔은 옆에서 보면
/// 언제나 삼각형이고, 아래를 향한 꼭짓점이 집을 그대로 가리킵니다.
/// </para>
/// <para>
/// <b>천천히 돌고, 위아래로 흔들리고, 밝기가 오르내립니다.</b> 멈춰 있는 배경에서 눈이
/// 가장 먼저 잡는 것은 색이 아니라 움직임입니다. 깃발이 안 보였던 이유의 절반이 여기
/// 있습니다.
/// </para>
/// <para>
/// <b>거리에 따라 커집니다.</b> 크기를 고정해 두면 원근 때문에 어느 거리에선가는 반드시
/// 사라집니다 — 깃발이 안 보이던 것과 같은 이유입니다. 자세한 근거는
/// <see cref="ResolveDistanceScale"/> 에 적어 두었습니다.
/// </para>
/// <para>
/// 이 컴포넌트는 <b>내 집만</b> 찾습니다. 넷 다 띄우면 어느 것이 내 것인지 다시 헷갈립니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class HomeMarkerBeacon : MonoBehaviour
{
    [Tooltip("밤에만 띄웁니다. 끄면 페이즈와 무관하게 항상 떠 있습니다.")]
    [SerializeField] private bool _nightOnly = true;

    [Tooltip("지붕 꼭대기에서 얼마나 더 띄울지입니다(미터).")]
    [SerializeField] private float _heightOffset = 1.0f;

    [Tooltip("뿔의 밑면 반지름(미터). 집 폭이 5.4m 이므로 0.85m 면 집의 약 31% 입니다.")]
    [SerializeField] private float _radius = 0.85f;

    [Tooltip("삼각뿔의 높이(미터).")]
    [SerializeField] private float _height = 1.7f;

    [Tooltip("표식 색입니다. House의 내 깃발 색과 같은 초록입니다.")]
    [SerializeField] private Color _color = new Color(0.32f, 0.75f, 0.36f);

    [Tooltip("뿔의 옆면 수. 4면 사각뿔입니다.")]
    [SerializeField] private int _sides = 4;

    [Tooltip("초당 회전 각도. 사각뿔은 돌면 실루엣이 바뀌어 눈에 잘 띕니다.")]
    [SerializeField] private float _spinDegreesPerSecond = 40f;

    [Tooltip("밝기 맥동의 바닥과 천장(기준 색에 곱하는 배율)과 주기(초). "
        + "천장을 1보다 크게 두면 기준 색보다 밝아집니다.")]
    [SerializeField] private float _pulseMinimum = 0.7f;
    [SerializeField] private float _pulseMaximum = 1.4f;
    [SerializeField] private float _pulsePeriod = 2.6f;

    [Tooltip("위아래로 흔들리는 폭(미터)과 주기(초).")]
    [SerializeField] private float _bobAmplitude = 0.25f;
    [SerializeField] private float _bobPeriod = 2.4f;

    [Tooltip("이 거리(미터)까지는 위에서 정한 크기 그대로입니다. 더 멀어지면 화면에서 "
        + "차지하는 크기가 유지되도록 키웁니다.")]
    [SerializeField] private float _referenceDistance = 25f;

    [Tooltip("거리 보정으로 커질 수 있는 최대 배율입니다. 없으면 맵 끝에서 하늘을 "
        + "가릴 만큼 커집니다.")]
    [SerializeField] private float _maximumScale = 4f;

    [Tooltip("내 집을 다시 찾아보는 간격(초). 집 주인은 방 입장 뒤에 정해지므로 "
        + "한 번 실패해도 포기하지 않습니다.")]
    [SerializeField] private float _resolveInterval = 1f;

    private House _house;
    private Transform _marker;
    private Material _material;
    private Vector3 _basePosition;
    private bool _hasBase;
    private float _nextResolveAt;

    /// <summary>씬에 하나만 두면 되므로 진입점이 이걸로 만듭니다.</summary>
    public static HomeMarkerBeacon Create()
    {
        GameObject host = new GameObject(nameof(HomeMarkerBeacon));
        return host.AddComponent<HomeMarkerBeacon>();
    }

    private void LateUpdate()
    {
        if (!TryResolveHouse())
        {
            SetVisible(false);
            return;
        }

        if (_nightOnly && !IsNight())
        {
            SetVisible(false);
            return;
        }

        SetVisible(true);

        float scale = ResolveDistanceScale();
        _marker.localScale = Vector3.one * scale;

        float t = Time.time;
        float bob = Mathf.Sin(t * Mathf.PI * 2f / Mathf.Max(0.01f, _bobPeriod))
            * _bobAmplitude * scale;
        _marker.position = _basePosition + Vector3.up * bob;

        // 세로축으로만 돕니다. 다른 축을 섞으면 꼭짓점이 집을 벗어나 가리켜, 무엇을
        // 가리키는 표식인지가 흐려집니다.
        _marker.rotation = Quaternion.Euler(0f, t * _spinDegreesPerSecond, 0f);

        ApplyPulse(t);
    }

    /// <summary>
    /// 밝기를 천천히 오르내려 등대처럼 보이게 합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>크기가 아니라 밝기를 움직입니다.</b> 크기를 키우면 화면에서 차지하는 자리가
    /// 그만큼 늘어 눈에 거슬리는데, 밝기는 자리를 늘리지 않고 시선만 끕니다. "잘 보이되
    /// 튀지 않아야 한다"는 요구가 정확히 이 지점입니다.
    /// </para>
    /// <para>
    /// 흔들림과 <b>주기를 일부러 다르게</b> 두었습니다(2.6초 대 2.4초). 같은 주기로 맞추면
    /// 둘이 한 박자로 움직여 기계처럼 보이고, 어긋나 있으면 천천히 위상이 밀리면서
    /// 살아 있는 것처럼 읽힙니다.
    /// </para>
    /// </remarks>
    private void ApplyPulse(float time)
    {
        if (_material == null) return;

        float wave = 0.5f + 0.5f * Mathf.Sin(time * Mathf.PI * 2f / Mathf.Max(0.01f, _pulsePeriod));
        float gain = Mathf.Lerp(_pulseMinimum, _pulseMaximum, wave);

        Color pulsed = new Color(_color.r * gain, _color.g * gain, _color.b * gain, _color.a);
        _material.SetColor("_BaseColor", pulsed);
        _material.color = pulsed;
    }

    /// <summary>
    /// 거리에 따라 표식을 키웁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 원근 카메라에서 화면에 보이는 크기는 <c>실제 크기 ÷ 거리</c> 에 비례합니다. 크기를
    /// 고정해 두면 <b>어느 거리에선가는 반드시 한 픽셀 밑으로 사라집니다</b> — 지붕 위
    /// 깃발이 안 보이던 것과 같은 이유입니다. 거리에 비례해 키우면 그 비가 상수로 남아,
    /// 맵 어디에서 봐도 화면에서 차지하는 크기가 같습니다.
    /// </para>
    /// <para>
    /// <see cref="_referenceDistance"/> 안쪽에서는 배율을 1로 <b>묶습니다.</b> 그대로 두면
    /// 가까이 갈수록 작아져서, 집 앞에 서면 표식이 점이 됩니다. 바깥쪽은
    /// <see cref="_maximumScale"/> 에서 자릅니다 — 맵 끝에서 하늘을 가리지 않도록 합니다.
    /// </para>
    /// <para>
    /// 거리는 흔들린 위치가 아니라 <see cref="_basePosition"/> 에서 잽니다. 흔들리는 자리를
    /// 기준으로 재면 배율이 흔들림을 따라 진동하고, 그 배율이 다시 흔들림 폭에 곱해져
    /// 눈에 띄게 출렁입니다.
    /// </para>
    /// </remarks>
    private float ResolveDistanceScale()
    {
        Camera camera = Camera.main;
        if (camera == null || _referenceDistance <= 0.01f) return 1f;

        float distance = Vector3.Distance(camera.transform.position, _basePosition);
        return Mathf.Clamp(distance / _referenceDistance, 1f, Mathf.Max(1f, _maximumScale));
    }

    /// <summary>지금이 밤입니까.</summary>
    /// <remarks>
    /// 페이즈가 없는 씬(무기 샌드박스 등)에서는 띄우지 않습니다 —
    /// <see cref="PlayerActionGate.IsCombatPhase"/>가 그런 씬에서 true를 돌려주는 것과
    /// 반대입니다. 저쪽은 "막지 않는다"가 안전한 쪽이고, 이쪽은 "그리지 않는다"가
    /// 안전한 쪽입니다. 결투장은 밤이 아니므로 따로 걸러냅니다.
    /// </remarks>
    private static bool IsNight()
    {
        PhaseController phase = PhaseController.Current;
        if (phase == null || phase.IsDeathmatchRunning) return false;

        // 밤이 끝나고 전환이 도는 동안에는 NetworkPhase 가 아직 Chaos 입니다. 그것만 보면
        // 컷신이 시작되기 전까지 몇 초 동안 표식이 남습니다.
        if (phase.IsPhaseEnded) return false;

        return phase.HasNetworkPhase
            ? phase.NetworkPhase == DrawingSessionPhase.Chaos
            : phase.CurrentPhase == GamePhase.Night;
    }

    /// <summary>
    /// 내 집을 찾고 표식을 걸 자리를 정합니다.
    /// </summary>
    /// <remarks>
    /// 높이를 숫자로 박지 않고 <b>렌더러 경계의 꼭대기</b>에서 잽니다. 집 크기는 프리팹마다
    /// 다르고 앞으로도 바뀔 수 있는데, 숫자로 박아 두면 큰 집에서는 표식이 지붕에 묻히고
    /// 작은 집에서는 하늘에 뜹니다 — <see cref="House"/>의 깃대 위치가 같은 이유로 이미
    /// 한 번 어긋났던 자리입니다.
    ///
    /// 경계를 잴 때 표식 자신은 빼야 합니다. 자기 자신을 포함해서 재면 매 프레임 조금씩
    /// 위로 올라갑니다 — 그래서 표식을 집 <b>바깥</b>에 두고 위치만 따라가게 합니다.
    /// </remarks>
    private bool TryResolveHouse()
    {
        if (_house == null && Time.unscaledTime >= _nextResolveAt)
        {
            _nextResolveAt = Time.unscaledTime + _resolveInterval;
            _house = House.FindByOwner(MatchIdentity.LocalLabel);
            _hasBase = false;
        }

        if (_house == null) return false;
        if (_marker == null) BuildMarker();

        if (!_hasBase)
        {
            Bounds bounds = default;
            bool any = false;
            foreach (Renderer renderer in _house.GetComponentsInChildren<Renderer>())
            {
                if (IsFlagPart(renderer.transform)) continue;
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
            }

            _basePosition = any
                ? new Vector3(bounds.center.x, bounds.max.y + _heightOffset, bounds.center.z)
                : _house.transform.position + Vector3.up * (5.4f + _heightOffset);
            _hasBase = true;
        }

        return true;
    }

    /// <summary>
    /// 깃발과 깃대입니까.
    /// </summary>
    /// <remarks>
    /// 집 높이를 잴 때 빼야 합니다. <see cref="House"/>가 지붕보다 한참 위에 깃대를
    /// 세우기 때문에(PF_MainHouse 는 로컬 y=6.7, 깃대 끝은 7.6), 그대로 재면 경계의
    /// 꼭대기가 <b>지붕이 아니라 깃대 끝</b>이 됩니다. 표식이 지붕에서 한참 떨어져
    /// 허공에 뜬 것처럼 보이던 원인입니다.
    /// </remarks>
    private static bool IsFlagPart(Transform target) =>
        target.name == House.FlagObjectName || target.name == House.FlagPoleObjectName;

    private void SetVisible(bool visible)
    {
        if (_marker != null && _marker.gameObject.activeSelf != visible)
            _marker.gameObject.SetActive(visible);
    }

    private void BuildMarker()
    {
        GameObject markerObject = new GameObject("HomeMarker");
        markerObject.transform.SetParent(transform, false);
        _marker = markerObject.transform;

        MeshFilter filter = markerObject.AddComponent<MeshFilter>();
        filter.sharedMesh = BuildInvertedPyramid(_radius, _height, _sides);

        MeshRenderer renderer = markerObject.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Lit");
        // 이 표식 전용으로 새로 만든 머티리얼이라 공유해도 번지지 않습니다. 맥동은
        // 여기에 매 프레임 색을 다시 넣어 만듭니다.
        _material = new Material(shader);
        _material.SetColor("_BaseColor", _color);
        _material.color = _color;
        renderer.sharedMaterial = _material;
    }

    /// <summary>
    /// 꼭짓점이 아래를 보는 뿔입니다. 옆에서 보면 아래를 가리키는 삼각형입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>감는 방향(winding)을 반드시 확인하십시오.</b> 처음 판에서 옆면과 윗면을 모두
    /// 반대로 감아 두었습니다. 그러면 옆면은 바깥에서 뒷면이 되어 걸러지고, 윗면은
    /// <b>앞면이 아래를 향해</b> 남습니다. 땅에서 올려다보면 평평한 면이 정면으로 보이고,
    /// 그 면이 원근에 따라 찌그러져서 <b>표식이 기울어 떠 있는 것처럼</b> 읽혔습니다.
    /// </para>
    /// <para>
    /// Unity 는 앞에서 봤을 때 <b>시계 방향</b>으로 감긴 면을 앞면으로 봅니다. 삼각형
    /// (v0, v1, v2) 의 바깥 법선은 <c>Cross(v1 - v0, v2 - v0)</c> 입니다. 아래 감기가
    /// 맞는지는 이 식으로 확인할 수 있습니다 — 옆면은 바깥·아래를(깔때기 바깥면), 윗면은
    /// 위를 가리켜야 합니다.
    /// </para>
    /// <para>
    /// 옆면과 윗면이 정점을 공유하지 않습니다. 공유하면 법선이 섞여 윗면 가장자리가
    /// 둥글게 뭉갭니다.
    /// </para>
    /// <para>
    /// 면을 시작 각도만큼 돌려 둡니다. 사각뿔에서 면이 축 방향(앞·뒤·좌·우)을 보게 해,
    /// 어느 쪽에서 다가와도 모서리가 아니라 면이 정면에 오게 합니다.
    /// </para>
    /// </remarks>
    private static Mesh BuildInvertedPyramid(float radius, float height, int sides)
    {
        sides = Mathf.Max(3, sides);

        Vector3 apex = Vector3.zero;                       // 아래 꼭짓점 — 집을 가리킵니다
        Vector3 top = new Vector3(0f, height, 0f);
        Vector3[] rim = new Vector3[sides];
        float startAngle = Mathf.PI / sides;
        for (int i = 0; i < sides; i++)
        {
            float angle = startAngle + Mathf.PI * 2f * i / sides;
            rim[i] = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
        }

        var vertices = new Vector3[sides * 6];
        var triangles = new int[sides * 6];
        int vertex = 0;

        for (int i = 0; i < sides; i++)
        {
            Vector3 current = rim[i];
            Vector3 next = rim[(i + 1) % sides];

            // 옆면 — 법선이 바깥·아래를 봅니다.
            vertices[vertex] = apex;
            vertices[vertex + 1] = current;
            vertices[vertex + 2] = next;
            triangles[vertex] = vertex;
            triangles[vertex + 1] = vertex + 1;
            triangles[vertex + 2] = vertex + 2;
            vertex += 3;

            // 윗면 — 법선이 위를 봅니다. 아래에서는 보이지 않아야 합니다.
            vertices[vertex] = top;
            vertices[vertex + 1] = next;
            vertices[vertex + 2] = current;
            triangles[vertex] = vertex;
            triangles[vertex + 1] = vertex + 1;
            triangles[vertex + 2] = vertex + 2;
            vertex += 3;
        }

        Mesh mesh = new Mesh { name = "HomeMarkerPyramid" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
