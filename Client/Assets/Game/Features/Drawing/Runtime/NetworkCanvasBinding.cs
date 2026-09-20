using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>씬이 들고 있는 입력·미리보기 어댑터입니다. 확정된 붓질 장부는 DrawingService 에 있습니다.</summary>
/// <remarks>
/// <para>
/// 서버 패킷(2100)에는 <b>팔레트 인덱스·브러시 종류·스프레이 시드 자리가 없습니다.</b>
/// 그래서 색은 팔레트에서 풀어 RGBA 로 보내고, 받는 쪽에서 같은 팔레트로 되맞춥니다.
/// 팔레트가 양쪽 같은 설정 에셋에서 오므로 되맞춤은 정확히 떨어집니다.
/// </para>
/// <para>
/// <b>지우개는 바탕색 붓질로 보냅니다.</b> 로컬 렌더러도 지우개를 <c>CanvasBaseColor</c> 로
/// 칠하므로(<c>PaintingSurface.RenderStroke</c>) 결과가 같습니다.
/// </para>
/// <para>
/// <b>스프레이는 와이어를 건너지 못합니다</b> — 남의 화면에는 같은 색·같은 굵기의 실선으로
/// 보입니다. 서버 구조체에 브러시 종류와 시드를 담을 자리가 없고, 남는 플래그 비트도
/// 서버가 거부합니다. 고치려면 <c>DrawPacket</c> 에 필드를 늘려야 합니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class NetworkCanvasBinding : MonoBehaviour
{
    private DrawingService _service;
    private PaintingSurface _surface;
    private CancellationTokenSource _lifetime;
    private readonly List<Vector2> _points = new List<Vector2>();
    private PaintStroke _preview;
    private bool _released, _busy, _dirty;
    private ulong _ownerPlayerId, _strokeId;
    private uint _chunkSequence;
    private uint _color;
    private ushort _brushSize;
    private CanvasEditMode _mode;

    public string Status { get; private set; } = "그리기 서버 준비 중";

    /// <summary>서버 <c>Room::CanDraw</c>와 같은 규칙입니다: 낮에는 자기 그림만,
    /// 밤에는 어느 참가자의 그림이든 그릴 수 있습니다.</summary>
    public bool CanDraw => _service != null && _service.CanEdit && _ownerPlayerId != 0 &&
        (_service.Phase == DrawingSessionPhase.Chaos ||
            (_service.Phase == DrawingSessionPhase.Drawing && _ownerPlayerId == _service.LocalPlayerId));

    public bool IsBusy => _busy;

    /// <summary>서버 규칙상 이 플레이어가 되돌릴 수 있는 확정 스트로크가 있는지 반환합니다.</summary>
    public bool CanUndo
    {
        get
        {
            if (!CanDraw || _busy || _service == null) return false;

            DrawingCanvasSnapshot canvas = _service.GetCanvas(_ownerPlayerId);
            if (canvas == null) return false;

            for (int i = canvas.Strokes.Count - 1; i >= 0; i--)
            {
                DrawingStrokeSnapshot stroke = canvas.Strokes[i];
                if (!stroke.Undone && stroke.Ended && stroke.Drawer == _service.LocalPlayerId)
                    return true;
            }

            return false;
        }
    }

    /// <summary>이 그림의 주인입니다. 서버 <c>TargetPlayerIdentifier</c> 입니다.</summary>
    public ulong OwnerPlayerId => _ownerPlayerId;

    /// <summary>캔버스가 이젤에서 Painting으로 이동할 때 같은 연결을 넘기기 위한 값입니다.</summary>
    internal DrawingService Service => _service;

    public void Configure(DrawingService service, PaintingSurface surface, ulong ownerPlayerId)
    {
        _service = service; _surface = surface; _ownerPlayerId = ownerPlayerId;
        _lifetime = new CancellationTokenSource();
        if (ownerPlayerId != 0) _service.RegisterCanvas(ownerPlayerId);
        _service.CanvasChanged += OnCanvasChanged; _service.StateChanged += OnStateChanged;
        OnStateChanged();
    }

    /// <summary>
    /// 예전에는 여기서 편집 리스를 받아 왔습니다. 서버 권위로 옮기면서 리스가 사라져,
    /// 이제는 그릴 수 있는 상태인지 확인하는 것이 전부입니다 — 왕복이 없습니다.
    /// </summary>
    public Task<bool> OpenAsync(CanvasEditMode mode)
    {
        if (_service == null) return Task.FromResult(false);
        _mode = mode;
        Status = CanDraw ? "그리기 연결됨" : "지금은 그릴 수 없습니다";
        return Task.FromResult(CanDraw);
    }

    public bool Begin(eBrushType brush, int palette, float width, bool eraser, Vector2 uv)
    {
        if (!CanDraw || _busy || (_mode == CanvasEditMode.Sabotage && eraser)) return false;
        _strokeId = _service.NextStrokeId();
        _chunkSequence = 0;
        _points.Clear(); _points.Add(uv);

        width = _surface.Config.ClampWidth(width) * (eraser ? _surface.Config.EraserWidthMultiplier : 1f);
        _color = PackColor(eraser ? _surface.Config.CanvasBaseColor : _surface.Config.GetPaletteColor(palette));
        _brushSize = QuantizeWidth(width);

        uint seed = unchecked((uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue));
        _preview = new PaintStroke { OwnerLabel = MatchDirector.LocalPlayerLabel, IsSabotage = _mode == CanvasEditMode.Sabotage,
            Brush = brush, IsEraser = eraser, ColorIndex = palette, Width = width, RandomSeed = unchecked((int)seed),
            Points = new List<Vector2> { uv } };
        _busy = true; _released = false; _dirty = true;
        _ = SendStrokeAsync(); return true;
    }

    public void Append(Vector2 uv)
    {
        if (!_busy || _released || _preview == null || _points.Count >= 4096) return;
        if (Vector2.Distance(_preview.Points[_preview.Points.Count - 1], uv) < _surface.Config.MinPointSpacing) return;
        _points.Add(uv); _preview.Points.Add(uv); _dirty = true;
    }

    public void End() { _released = true; }

    /// <remarks>
    /// <b>마지막 점 하나는 손을 뗄 때까지 남겨 둡니다.</b> 서버가 점 0개인 조각을 거부하므로
    /// (<c>DrawHandler</c>), 다 보낸 뒤에 끝 표시만 따로 보낼 수 없습니다. 남겨 두면 마지막
    /// 조각이 점과 End 플래그를 함께 실어 갑니다.
    /// </remarks>
    private async Task SendStrokeAsync()
    {
        try
        {
            int sent = 0;
            while (!_lifetime.IsCancellationRequested)
            {
                int sendable = _released ? _points.Count : _points.Count - 1;
                if (sendable > sent)
                {
                    int count = Math.Min(DrawStrokeChunkRequest.MaximumPointCount, sendable - sent);
                    bool isLast = _released && sent + count == _points.Count;
                    DrawStrokeFlags flags =
                        (_chunkSequence == 0 ? DrawStrokeFlags.Begin : DrawStrokeFlags.None) |
                        (isLast ? DrawStrokeFlags.End : DrawStrokeFlags.None);

                    var chunk = new DrawWirePoint[count];
                    for (int index = 0; index < count; index++)
                    {
                        Vector2 point = _points[sent + index];
                        chunk[index] = DrawWirePoint.FromUv(point.x, point.y);
                    }

                    DrawingError result = await _service.SendStrokeChunkAsync(
                        _ownerPlayerId, _strokeId, _chunkSequence, flags, _color, _brushSize, chunk, _lifetime.Token);
                    if (result != DrawingError.None) { Status = "그리기 중단: " + result; return; }

                    _chunkSequence++;
                    sent += count;
                    if (isLast) { RecordSentStroke(sent); return; }
                }
                else if (_released) { RecordSentStroke(sent); return; }
                else await Task.Delay(33, _lifetime.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { LogPrinter.LogException(ex); Status = "그리기 전송 실패"; }
        finally { _busy = false; _preview = null; _dirty = true; }
    }

    /// <summary>
    /// 보낸 만큼을 내 장부에 남깁니다. 서버가 중계에서 그린 사람을 빼기 때문에, 이것이
    /// 없으면 미리보기가 걷히는 순간 <b>내 붓질만 화면에서 사라집니다</b>.
    /// </summary>
    /// <remarks>
    /// 보낸 점까지만 남깁니다. 도중에 끊겼다면 남의 화면에 도착한 것도 거기까지라,
    /// 보내지 못한 꼬리를 내 화면에만 남기면 그림이 사람마다 달라집니다.
    /// </remarks>
    private void RecordSentStroke(int sentPointCount)
    {
        if (sentPointCount <= 0) return;
        var points = new CanvasPoint[sentPointCount];
        for (int index = 0; index < sentPointCount; index++)
            points[index] = new CanvasPoint(_points[index].x, _points[index].y);
        _service.RecordLocalStroke(_ownerPlayerId, _strokeId, _color, _brushSize, points);
    }

    /// <remarks>
    /// 어느 붓질을 되돌릴지 지목하지 않습니다 — 서버가 자기 장부에서 고릅니다. 아직
    /// 도착하지 않은 붓질을 지목해 엇갈릴 일이 없어집니다.
    /// </remarks>
    public async void Undo()
    {
        if (!CanDraw || _busy) return;
        _busy = true;
        try { await _service.SendUndoAsync(_ownerPlayerId, _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { LogPrinter.LogException(ex); }
        finally { _busy = false; }
    }

    public async void Close()
    {
        End();
        try { while (_busy && !_lifetime.IsCancellationRequested) await Task.Delay(16, _lifetime.Token); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { LogPrinter.LogException(ex); }
    }

    private void OnCanvasChanged(ulong ownerPlayerId) { if (ownerPlayerId == _ownerPlayerId) _dirty = true; }

    private void OnStateChanged()
    {
        if (!CanDraw)
        {
            End();
        }
        _dirty = true;
    }

    private void LateUpdate()
    {
        if (!_dirty || _surface == null) return; _dirty = false;
        List<PaintStroke> display = CaptureConfirmedStrokes();
        if (_preview != null) display.Add(_preview.Clone());
        _surface.ApplyStrokes(display);
    }

    /// <summary>완성 Painting을 만들 때 사용할 현재 네트워크 원장 사본입니다.</summary>
    public List<PaintStroke> CaptureConfirmedStrokes()
    {
        var display = new List<PaintStroke>();
        DrawingCanvasSnapshot canvas = _service.GetCanvas(_ownerPlayerId);
        if (canvas != null) foreach (DrawingStrokeSnapshot stroke in canvas.Strokes)
        {
            if (stroke.Undone) continue;
            bool eraser = IsBaseColor(stroke.Color);
            display.Add(new PaintStroke
            {
                OwnerLabel = "Player:" + stroke.Drawer,
                IsSabotage = stroke.Drawer != _ownerPlayerId,
                // 브러시 종류는 와이어를 건너지 못합니다. 남의 스프레이는 실선으로 보입니다.
                Brush = eBrushType.Normal,
                IsEraser = eraser,
                ColorIndex = eraser ? 0 : NearestPaletteIndex(stroke.Color),
                Width = stroke.BrushSize / 65535f,
                RandomSeed = unchecked((int)stroke.Id),
                Points = stroke.Points.Select(p => new Vector2(p.U, p.V)).ToList(),
            });
        }
        return display;
    }

    private void OnDestroy()
    {
        if (_service == null) return;
        _service.CanvasChanged -= OnCanvasChanged; _service.StateChanged -= OnStateChanged;
        _lifetime.Cancel(); _lifetime.Dispose();
    }

    // ------------------------------------------------------------------ 색·굵기 변환

    /// <summary>서버 <c>Color</c> 는 RGBA8888(0xRRGGBBAA) 입니다.</summary>
    private static uint PackColor(Color color)
    {
        Color32 value = color;
        return ((uint)value.r << 24) | ((uint)value.g << 16) | ((uint)value.b << 8) | value.a;
    }

    private static Color32 UnpackColor(uint packed) => new Color32(
        (byte)(packed >> 24), (byte)(packed >> 16), (byte)(packed >> 8), (byte)packed);

    /// <summary>0은 서버가 거부하므로 아무리 가는 붓도 최소 1눈금입니다.</summary>
    private static ushort QuantizeWidth(float widthUv)
    {
        if (float.IsNaN(widthUv) || widthUv <= 0f) return 1;
        if (widthUv >= 1f) return ushort.MaxValue;
        return (ushort)Math.Max(1, (int)(widthUv * 65535f + 0.5f));
    }

    private bool IsBaseColor(uint packed) => Distance(UnpackColor(packed), _surface.Config.CanvasBaseColor) == 0;

    /// <remarks>
    /// 팔레트가 양쪽 같은 에셋에서 오므로 보통 정확히 일치합니다. 그래도 가장 가까운
    /// 색으로 떨어뜨리는 이유는, 설정이 어긋난 클라이언트가 섞였을 때 그림이 사라지는 대신
    /// 살짝 다른 색으로라도 보이게 하려는 것입니다.
    /// </remarks>
    private int NearestPaletteIndex(uint packed)
    {
        Color32 target = UnpackColor(packed);
        int best = 0, bestDistance = int.MaxValue;
        for (int index = 0; index < _surface.Config.PaletteCount; index++)
        {
            int distance = Distance(target, _surface.Config.GetPaletteColor(index));
            if (distance >= bestDistance) continue;
            best = index; bestDistance = distance;
        }
        return best;
    }

    private static int Distance(Color32 left, Color32 right)
    {
        Color32 other = right;
        return Math.Abs(left.r - other.r) + Math.Abs(left.g - other.g) + Math.Abs(left.b - other.b);
    }
}
