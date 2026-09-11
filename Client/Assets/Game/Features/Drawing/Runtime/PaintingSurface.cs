using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 캔버스 한 장의 <b>그림 원본</b>입니다. 완전판 §2.1이 정한 대로 스트로크 리스트(벡터)를
/// 들고 있고, 화면에 보이는 텍스처는 그 리스트를 다시 그린 결과물일 뿐입니다.
///
/// 이전 구현은 붓질 한 점마다 구체 GameObject("PaintStamp")를 캔버스에 붙이는 방식이라
/// 완전판이 못박은 네 가지 — 동기화 · Undo 필터링 · 사보타주 판정 · 재접속 복구 — 가
/// 전부 불가능했습니다. 오브젝트는 네트워크로 보낼 수도, 소유자별로 골라 지울 수도 없기
/// 때문입니다. 이 컴포넌트가 그 자리를 대신합니다.
///
/// 캔버스 판(큐브) 앞면에 자체 생성한 쿼드를 한 장 붙이고 거기에 텍스처를 올립니다.
/// 큐브의 기본 UV를 쓰지 않는 이유는 면마다 방향이 달라 좌우가 뒤집힐 수 있기 때문입니다 —
/// 직접 만든 메시는 uv (0,0)이 <b>정면 기준 좌하단</b>임이 보장되고, 그래야 아침 평가
/// 화면이 이 텍스처를 그대로 띄워도 그린 그대로 보입니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class PaintingSurface : MonoBehaviour
{
    public const string SurfaceObjectName = "PaintSurface";

    private DrawingConfig _config;
    private Texture2D _texture;
    private Material _material;
    private Color32[] _pixels;
    private int _width;
    private int _height;

    private readonly List<PaintStroke> _strokes = new List<PaintStroke>();
    private PaintStroke _activeStroke;
    private System.Random _activeRandom;

    private StrokeRasterizer.PixelBounds _dirty;

    /// <summary>다시 그린 결과 텍스처입니다. 아침 평가 화면이 이걸 그대로 띄웁니다.</summary>
    public Texture2D Texture => _texture;

    /// <summary>이 면이 쓰는 드로잉 설정입니다. 밤 보강처럼 부트스트랩을 거치지 않고
    /// 붙는 <see cref="CanvasPainter"/>가 여기서 설정을 받아갑니다.</summary>
    public DrawingConfig Config => _config;

    /// <summary>그림 원본. 네트워크 전송·저장·재접속 복구는 전부 이 리스트를 씁니다.</summary>
    public IReadOnlyList<PaintStroke> Strokes => _strokes;

    public bool HasActiveStroke => _activeStroke != null;

    /// <summary>임시 자동 채점이 만점으로 치는 칠한 넓이 비율입니다. 채점하는 쪽
    /// (<see cref="MatchDirector"/>)이 설정 에셋을 따로 들고 있지 않아 여기서 넘겨줍니다.</summary>
    public float CoverageForFullScore => _config != null ? _config.CoverageForFullScore : 0.22f;

    /// <summary>캔버스에 붓이 닿은 픽셀 비율(0~1)입니다. 임시 자동 채점이 씁니다 —
    /// 예전의 "PaintStamp 오브젝트 개수 세기"를 대신합니다.</summary>
    public float CoverageRatio
    {
        get
        {
            if (_pixels == null || _pixels.Length == 0 || _config == null)
            {
                return 0f;
            }

            Color32 baseColor = _config.CanvasBaseColor;
            int painted = 0;

            for (int i = 0; i < _pixels.Length; i++)
            {
                Color32 pixel = _pixels[i];
                int difference = Mathf.Abs(pixel.r - baseColor.r)
                    + Mathf.Abs(pixel.g - baseColor.g)
                    + Mathf.Abs(pixel.b - baseColor.b);

                if (difference > 12)
                {
                    painted++;
                }
            }

            return painted / (float)_pixels.Length;
        }
    }

    /// <summary>캔버스 판에 그리기 면이 없으면 만들어 붙입니다. 캔버스는 이젤 프리팹에서
    /// 오기도 하고(PF_PaintingStation) 런타임에 새로 세워지기도 해서
    /// (<see cref="CanvasPainter"/>가 그림을 떼어낸 뒤), 어느 쪽이든 같은 경로로
    /// 준비되도록 여기서 처리합니다.</summary>
    public static PaintingSurface Ensure(Transform canvas, DrawingConfig config)
    {
        if (canvas == null || config == null)
        {
            return null;
        }

        Transform existing = canvas.Find(SurfaceObjectName);
        if (existing != null)
        {
            // 이름만 같고 컴포넌트가 없다면 우리 것이 아니다 — 건드리지 않는다.
            return existing.GetComponent<PaintingSurface>();
        }

        GameObject surfaceObject = new GameObject(SurfaceObjectName);
        surfaceObject.transform.SetParent(canvas, false);

        // 캔버스 판 앞면에서 1mm 앞. 판의 두께 스케일이 얼마든 같은 간격이 나오도록
        // lossyScale로 환산한다(로컬 0.5가 앞면).
        float localOffset = 0.001f / Mathf.Max(0.0001f, canvas.lossyScale.z);
        surfaceObject.transform.localPosition = new Vector3(0f, 0f, 0.5f + localOffset);
        surfaceObject.transform.localRotation = Quaternion.identity;
        surfaceObject.transform.localScale = Vector3.one;

        PaintingSurface created = surfaceObject.AddComponent<PaintingSurface>();
        created.Initialize(config, canvas);
        return created;
    }

    private void Initialize(DrawingConfig config, Transform canvas)
    {
        _config = config;

        // 세로 해상도만 설정값이고 가로는 캔버스 실제 비율에서 계산한다 —
        // BALANCE_TUNING.md §2(파생 수치는 노출하지 않는다). 픽셀이 정사각에 가까워야
        // 붓이 타원으로 찌그러지지 않는다.
        float aspect = canvas.lossyScale.y > 0.0001f
            ? canvas.lossyScale.x / canvas.lossyScale.y
            : 1f;

        _height = Mathf.Max(64, config.TextureHeight);
        _width = Mathf.Clamp(Mathf.RoundToInt(_height * aspect), 64, 4096);

        _texture = new Texture2D(_width, _height, TextureFormat.RGBA32, false)
        {
            name = "PaintingCanvas",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        _pixels = new Color32[_width * _height];
        StrokeRasterizer.Fill(_pixels, _config.CanvasBaseColor);
        _texture.SetPixels32(_pixels);
        _texture.Apply(false);

        BuildMesh();
        BuildMaterial();
    }

    /// <summary>정면(로컬 +Z)에서 봤을 때 uv (0,0)이 좌하단이 되도록 직접 만든 쿼드입니다.
    /// 정면에서는 로컬 +X가 <b>왼쪽</b>에 보이므로(보는 쪽이 -Z를 바라보는 방향) uv.x는
    /// 로컬 x의 반대로 매핑해야 좌우가 맞습니다.</summary>
    private void BuildMesh()
    {
        Mesh mesh = new Mesh { name = "PaintSurfaceQuad" };

        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
        };

        mesh.uv = new[]
        {
            new Vector2(1f, 0f),
            new Vector2(0f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f),
        };

        mesh.normals = new[]
        {
            Vector3.forward,
            Vector3.forward,
            Vector3.forward,
            Vector3.forward,
        };

        // 정면(+Z 쪽)에서 봤을 때 시계 방향 = 앞면(Unity 규약).
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3 };
        mesh.RecalculateBounds();

        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
    }

    private void BuildMaterial()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        _material = new Material(shader) { name = "Env_PaintSurface_Runtime" };
        _material.SetColor("_BaseColor", Color.white);
        _material.SetTexture("_BaseMap", _texture);
        _material.mainTexture = _texture;
        _material.SetFloat("_Smoothness", 0.05f);

        MeshRenderer meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = _material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    // -- 좌표 변환 --------------------------------------------------------

    /// <summary>월드 좌표를 캔버스 UV로 바꿉니다. 그리기 면 밖이면 false입니다.</summary>
    public bool TryGetUv(Vector3 worldPoint, out Vector2 uv)
    {
        Vector3 local = transform.InverseTransformPoint(worldPoint);

        // 메시 uv 매핑과 같은 식이어야 커서 아래에 그대로 칠해진다.
        uv = new Vector2(0.5f - local.x, local.y + 0.5f);

        return uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1f;
    }

    // -- 붓질 -------------------------------------------------------------

    /// <summary>새 붓질을 시작합니다. 굵기는 완전판 §2.1대로 여기서 고정되고, 그리는
    /// 도중 휠을 돌려도 이미 시작한 선에는 반영되지 않습니다.</summary>
    public bool BeginStroke(
        string ownerLabel,
        eBrushType brush,
        int colorIndex,
        float widthUv,
        bool isEraser,
        bool isSabotage)
    {
        if (_texture == null)
        {
            return false;
        }

        EndStroke();

        _activeStroke = new PaintStroke
        {
            OwnerLabel = ownerLabel,
            IsSabotage = isSabotage,
            Brush = brush,
            ColorIndex = colorIndex,
            Width = _config.ClampWidth(widthUv) * (isEraser ? _config.EraserWidthMultiplier : 1f),
            IsEraser = isEraser,
            RandomSeed = UnityEngine.Random.Range(int.MinValue, int.MaxValue),
        };

        _activeRandom = new System.Random(_activeStroke.RandomSeed);
        return true;
    }

    /// <summary>진행 중인 붓질에 점을 하나 잇습니다. 너무 촘촘한 점은 버려
    /// 스트로크 데이터(= 나중의 네트워크 전송량)를 줄입니다.</summary>
    public void AppendPoint(Vector2 uv)
    {
        if (_activeStroke == null)
        {
            return;
        }

        uv = new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));

        if (_activeStroke.Points.Count == 0)
        {
            _activeStroke.Points.Add(uv);
            DrawSegment(_activeStroke, uv, uv, _activeRandom);
            return;
        }

        Vector2 last = _activeStroke.Points[_activeStroke.Points.Count - 1];
        if (Vector2.Distance(last, uv) < _config.MinPointSpacing)
        {
            return;
        }

        _activeStroke.Points.Add(uv);
        DrawSegment(_activeStroke, last, uv, _activeRandom);
    }

    /// <summary>붓질을 확정해 그림 원본에 넣습니다. 점이 하나도 없으면 버립니다.</summary>
    public void EndStroke()
    {
        if (_activeStroke == null)
        {
            return;
        }

        if (!_activeStroke.IsEmpty)
        {
            _strokes.Add(_activeStroke);
        }

        _activeStroke = null;
        _activeRandom = null;
    }

    /// <summary>완전판 §2.1의 "스트로크 소유권 분리형 제한 Undo" — 그 사람이 그린
    /// 마지막 붓질만 취소합니다. 남이 그린 붓질과 사보타주 붓질은 대상이 아닙니다.</summary>
    public bool UndoLastStrokeBy(string ownerLabel)
    {
        EndStroke();

        for (int i = _strokes.Count - 1; i >= 0; i--)
        {
            if (!_strokes[i].CanBeUndoneBy(ownerLabel))
            {
                continue;
            }

            _strokes.RemoveAt(i);
            Rebuild();
            return true;
        }

        return false;
    }

    /// <summary>
    /// 그 사람이 그린 마지막 붓질을 <b>사보타주 여부와 무관하게</b> 지웁니다.
    /// 서버가 확정한 무르기(2105)를 반영하는 경로 전용입니다.
    /// </summary>
    /// <remarks>
    /// <see cref="UndoLastStrokeBy"/>와 규칙이 다른 것은 의도한 것입니다. 그쪽은
    /// "내가 무엇을 무를 수 있는가"라는 <b>권한</b> 규칙이고(완전판 §2.1: 사보타주 제외),
    /// 이쪽은 "서버가 무엇을 지웠는가"를 <b>따라 적는</b> 일입니다.
    ///
    /// 두 규칙이 실제로 다릅니다. 서버 <c>Room::CanUndo</c>는 저녁(Phase2)에 남의
    /// 캔버스에 한 사보타주 붓질도 무를 수 있게 허용하고, <c>UndoLastDrawStroke</c>는
    /// 사보타주인지 보지 않고 그 사람의 마지막 붓질을 지웁니다. 여기서 권한 규칙을
    /// 그대로 쓰면 클라이언트는 <b>다른 붓질</b>을 지워 서버·다른 참가자와 그림이
    /// 어긋납니다.
    /// </remarks>
    public bool UndoLastStrokeByAuthor(string ownerLabel)
    {
        if (string.IsNullOrEmpty(ownerLabel)) return false;

        EndStroke();

        for (int i = _strokes.Count - 1; i >= 0; i--)
        {
            if (_strokes[i].OwnerLabel != ownerLabel) continue;

            _strokes.RemoveAt(i);
            Rebuild();
            return true;
        }

        return false;
    }

    /// <summary>그림 원본을 통째로 갈아끼웁니다. 네트워크 동기화와 재접속 복구가
    /// 들어올 자리입니다 — 스트로크 리스트만 받으면 어느 클라이언트에서든 같은 그림이
    /// 다시 그려집니다.</summary>
    public void ApplyStrokes(IEnumerable<PaintStroke> strokes)
    {
        EndStroke();
        _strokes.Clear();

        if (strokes != null)
        {
            foreach (PaintStroke stroke in strokes)
            {
                if (stroke != null && !stroke.IsEmpty)
                {
                    _strokes.Add(stroke.Clone());
                }
            }
        }

        Rebuild();
    }

    /// <summary>지금까지의 그림 원본을 복사해 돌려줍니다(전송·저장용).</summary>
    public List<PaintStroke> CaptureStrokes()
    {
        List<PaintStroke> copy = new List<PaintStroke>(_strokes.Count);
        foreach (PaintStroke stroke in _strokes)
        {
            copy.Add(stroke.Clone());
        }

        return copy;
    }

    private void Rebuild()
    {
        StrokeRasterizer.Fill(_pixels, _config.CanvasBaseColor);

        foreach (PaintStroke stroke in _strokes)
        {
            System.Random random = new System.Random(stroke.RandomSeed);

            // Match incremental drawing's initial dab, including its spray RNG consumption.
            DrawSegment(stroke, stroke.Points[0], stroke.Points[0], random);

            for (int i = 1; i < stroke.Points.Count; i++)
            {
                DrawSegment(stroke, stroke.Points[i - 1], stroke.Points[i], random);
            }
        }

        _dirty.Include(0, 0, _width - 1, _height - 1);
    }

    private void DrawSegment(PaintStroke stroke, Vector2 fromUv, Vector2 toUv, System.Random random)
    {
        Color32 color = stroke.IsEraser
            ? _config.CanvasBaseColor
            : (Color32)_config.GetPaletteColor(stroke.ColorIndex);

        StrokeRasterizer.PixelBounds bounds;

        // 지우개는 스프레이여도 알갱이가 아니라 면으로 지워야 쓸모가 있다.
        if (stroke.Brush == eBrushType.Spray && !stroke.IsEraser)
        {
            bounds = StrokeRasterizer.DrawSpraySegment(
                _pixels, _width, _height, fromUv, toUv, stroke.Width, color,
                _config.SprayDotsPerSegment,
                _config.SprayScatterMultiplier,
                _config.SprayDotWidthRatio,
                random);
        }
        else
        {
            bounds = StrokeRasterizer.DrawSegment(
                _pixels, _width, _height, fromUv, toUv, stroke.Width, color);
        }

        _dirty.Include(bounds);
    }

    /// <summary>바뀐 픽셀만 GPU로 올립니다. 프레임당 한 번만 <see cref="Texture2D.Apply"/>를
    /// 부르려고 여기서 처리합니다 — 점을 찍을 때마다 부르면 그리는 동안 눈에 띄게 느려집니다.</summary>
    private void LateUpdate()
    {
        if (!_dirty.HasValue || _texture == null)
        {
            return;
        }

        int blockWidth = _dirty.Width;
        int blockHeight = _dirty.Height;
        Color32[] block = new Color32[blockWidth * blockHeight];

        for (int y = 0; y < blockHeight; y++)
        {
            Array.Copy(
                _pixels,
                (_dirty.MinY + y) * _width + _dirty.MinX,
                block,
                y * blockWidth,
                blockWidth);
        }

        _texture.SetPixels32(_dirty.MinX, _dirty.MinY, blockWidth, blockHeight, block);
        _texture.Apply(false);

        _dirty = StrokeRasterizer.PixelBounds.Empty;
    }

    private void OnDestroy()
    {
        if (_material != null)
        {
            Destroy(_material);
        }

        if (_texture != null)
        {
            Destroy(_texture);
        }
    }
}
