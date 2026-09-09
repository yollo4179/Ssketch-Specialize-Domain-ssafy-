using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>Scene-owned input/preview adapter. The confirmed vector ledger lives in DrawingService.</summary>
[DisallowMultipleComponent]
public sealed class NetworkCanvasBinding : MonoBehaviour
{
    private DrawingService _service;
    private PaintingSurface _surface;
    private CancellationTokenSource _lifetime;
    private readonly List<CanvasPoint> _points = new List<CanvasPoint>();
    private CanvasOperationData _begin;
    private PaintStroke _preview;
    private bool _released, _busy, _dirty, _opening;
    private uint _canvasId, _paintingId, _strokeId;
    private CanvasEditMode _mode;
    public string Status { get; private set; } = "그리기 서버 준비 중";
    public bool CanDraw => _service != null && _service.CanEdit && _service.GetLease(_canvasId) != null &&
        (_service.GetLease(_canvasId).ExpiresAtTick == 0 || _service.HostTick < _service.GetLease(_canvasId).ExpiresAtTick) &&
        _service.GetCanvas(_canvasId)?.NeedsResync == false;
    public bool IsBusy => _busy || _opening;
    public uint PaintingId => _paintingId;
    public uint CanvasId => _canvasId;

    public void Configure(DrawingService service, PaintingSurface surface, uint paintingId, uint canvasId)
    {
        _service = service; _surface = surface; _paintingId = paintingId; _canvasId = canvasId;
        _lifetime = new CancellationTokenSource();
        _service.RegisterCanvas(canvasId);
        _service.CanvasChanged += OnCanvasChanged; _service.StateChanged += OnStateChanged;
        _service.ResyncRequired += OnResync;
        OnStateChanged();
    }
    public async Task<bool> OpenAsync(CanvasEditMode mode)
    {
        if (_opening || _service == null) return false;
        if (CanDraw) return true;
        _opening = true; _mode = mode; Status = "편집 허가 요청 중";
        try
        {
            DrawingError result = await _service.BeginEditingAsync(_paintingId, mode, TimeSpan.FromSeconds(5), _lifetime.Token);
            if (this == null || _lifetime.IsCancellationRequested) return false;
            Status = result == DrawingError.None && CanDraw ? "그리기 연결됨" : "편집 불가: " + result;
            return result == DrawingError.None && CanDraw;
        }
        finally { _opening = false; }
    }
    public bool Begin(eBrushType brush, int palette, float width, bool eraser, Vector2 uv)
    {
        if (!CanDraw || _busy || (_mode == CanvasEditMode.Sabotage && eraser)) return false;
        var canvas = _service.GetCanvas(_canvasId);
        _strokeId = canvas.Strokes.Count == 0 ? 1 : checked(canvas.Strokes.Max(s => s.Id) + 1);
        _points.Clear(); _points.Add(new CanvasPoint(uv.x, uv.y));
        uint seed = unchecked((uint)UnityEngine.Random.Range(int.MinValue, int.MaxValue));
        width = _surface.Config.ClampWidth(width) * (eraser ? _surface.Config.EraserWidthMultiplier : 1f);
        _begin = new CanvasOperationData { Kind = CanvasOperation.Begin, StrokeId = _strokeId,
            Brush = eraser ? (byte)3 : (byte)brush, Palette = checked((byte)palette), Width = width,
            SpraySeed = seed, Points = new[] { _points[0] } };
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
        _points.Add(new CanvasPoint(uv.x, uv.y)); _preview.Points.Add(uv); _dirty = true;
    }
    public void End() { _released = true; }
    private async Task SendStrokeAsync()
    {
        try
        {
            if (!await Send(_begin)) return;
            int sent = 1;
            while (!_lifetime.IsCancellationRequested)
            {
                if (sent < _points.Count)
                {
                    int count = Math.Min(64, _points.Count - sent);
                    if (!await Send(new CanvasOperationData { Kind = CanvasOperation.Points, StrokeId = _strokeId,
                        PointIndex = (uint)sent, Points = _points.GetRange(sent, count).ToArray() })) return;
                    sent += count;
                }
                else if (_released)
                {
                    await Send(new CanvasOperationData { Kind = CanvasOperation.End, StrokeId = _strokeId, FinalPointCount = (uint)sent }); return;
                }
                else await Task.Delay(33, _lifetime.Token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Debug.LogException(ex); Status = "그리기 전송 실패"; }
        finally { _busy = false; _preview = null; _dirty = true; }
    }
    private async Task<bool> Send(CanvasOperationData operation)
    {
        var timeout = TimeSpan.FromSeconds(5); var token = _lifetime.Token;
        DrawingError result;
        switch (operation.Kind)
        {
            case CanvasOperation.Begin:
                result = await _service.BeginStrokeAsync(_canvasId, operation.StrokeId, operation.Brush, operation.Palette,
                    operation.Width, operation.SpraySeed, operation.Points[0], timeout, token); break;
            case CanvasOperation.Points:
                result = await _service.AppendStrokePointsAsync(_canvasId, operation.StrokeId, operation.PointIndex, operation.Points, timeout, token); break;
            case CanvasOperation.End:
                result = await _service.EndStrokeAsync(_canvasId, operation.StrokeId, operation.FinalPointCount, timeout, token); break;
            default:
                result = await _service.UndoStrokeAsync(_canvasId, operation.StrokeId, timeout, token); break;
        }
        if (result != DrawingError.None) Status = "그리기 중단: " + result;
        return result == DrawingError.None;
    }
    public async void Undo()
    {
        if (!CanDraw || _busy || _mode == CanvasEditMode.Sabotage) return;
        var stroke = _service.GetCanvas(_canvasId).Strokes.LastOrDefault(s => s.Ended && !s.Undone &&
            s.Author == _service.SelfEntityId && s.Mode != CanvasEditMode.Sabotage);
        if (stroke == null) return;
        _busy = true;
        try { await Send(new CanvasOperationData { Kind = CanvasOperation.Undo, StrokeId = stroke.Id }); }
        catch (Exception ex) { Debug.LogException(ex); }
        finally { _busy = false; }
    }
    public async void Close()
    {
        End();
        try
        {
            while (_busy && !_lifetime.IsCancellationRequested) await Task.Delay(16, _lifetime.Token);
            var lease = _service.GetLease(_canvasId);
            if (lease != null) await _service.EndEditingAsync(lease.Id, TimeSpan.FromSeconds(5), _lifetime.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Debug.LogException(ex); }
    }
    private void OnCanvasChanged(uint id) { if (id == _canvasId) _dirty = true; }
    private void OnResync(uint id) { if (id == _canvasId) { Status = "그림 동기화 필요 — 편집 중단"; End(); } }
    private void OnStateChanged()
    {
        var lease = _service.GetLease(_canvasId);
        if (lease != null) _mode = lease.Mode;
        if (!CanDraw) End();
        _dirty = true;
    }
    private void LateUpdate()
    {
        if (!_dirty || _surface == null) return; _dirty = false;
        var display = new List<PaintStroke>(); var canvas = _service.GetCanvas(_canvasId);
        if (canvas != null) foreach (var stroke in canvas.Strokes)
        {
            if (stroke.Undone || (_preview != null && stroke.Id == _strokeId)) continue;
            display.Add(new PaintStroke { OwnerLabel = "Player:" + stroke.Author, IsSabotage = stroke.Mode == CanvasEditMode.Sabotage,
                Brush = stroke.Brush == 3 ? eBrushType.Normal : (eBrushType)stroke.Brush,
                IsEraser = stroke.Brush == 3, ColorIndex = stroke.Palette, Width = stroke.Width,
                RandomSeed = unchecked((int)stroke.SpraySeed), Points = stroke.Points.Select(p => new Vector2(p.U, p.V)).ToList() });
        }
        if (_preview != null) display.Add(_preview.Clone());
        _surface.ApplyStrokes(display);
    }
    private void OnDestroy()
    {
        if (_service == null) return;
        _service.CanvasChanged -= OnCanvasChanged; _service.StateChanged -= OnStateChanged; _service.ResyncRequired -= OnResync;
        _lifetime.Cancel(); _lifetime.Dispose();
    }
}
