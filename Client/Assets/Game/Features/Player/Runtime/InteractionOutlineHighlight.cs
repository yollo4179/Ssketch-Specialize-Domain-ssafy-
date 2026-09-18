using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 선택한 상호작용 대상의 원본 머티리얼 배열을 보존한 채 흰색 외곽선 패스를 덧붙입니다.
/// 대상이 바뀌거나 플레이어가 비활성화되면 원래 배열로 복구합니다.
/// </summary>
internal sealed class InteractionOutlineHighlight : IDisposable
{
    private sealed class RendererState
    {
        public Renderer Renderer;
        public Material[] OriginalMaterials;
    }

    private readonly List<RendererState> _states = new List<RendererState>();
    private Transform _target;
    private Material _outlineMaterial;
    private bool _loadFailed;

    public void SetTarget(Transform target)
    {
        if (_target == target) return;
        Restore();
        _target = target;
        if (_target == null || !EnsureMaterial()) return;

        Renderer[] renderers = _target.GetComponentsInChildren<Renderer>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (!ShouldOutline(renderer)) continue;

            Material[] original = renderer.sharedMaterials;
            Material[] highlighted = new Material[original.Length + 1];
            Array.Copy(original, highlighted, original.Length);
            highlighted[highlighted.Length - 1] = _outlineMaterial;
            renderer.sharedMaterials = highlighted;
            _states.Add(new RendererState
            {
                Renderer = renderer,
                OriginalMaterials = original
            });
        }
    }

    public void Dispose()
    {
        Restore();
        if (_outlineMaterial != null)
        {
            UnityEngine.Object.Destroy(_outlineMaterial);
            _outlineMaterial = null;
        }
    }

    private bool EnsureMaterial()
    {
        if (_outlineMaterial != null) return true;
        if (_loadFailed) return false;

        Shader shader = Resources.Load<Shader>("Shaders/InteractionOutline");
        if (shader == null)
        {
            _loadFailed = true;
            LogPrinter.LogWarning(
                "[InteractionOutline] Shaders/InteractionOutline 리소스를 찾지 못했습니다.");
            return false;
        }

        _outlineMaterial = new Material(shader)
        {
            name = "InteractionOutline (Runtime)",
            hideFlags = HideFlags.HideAndDontSave
        };
        return true;
    }

    private void Restore()
    {
        for (int i = 0; i < _states.Count; i++)
        {
            RendererState state = _states[i];
            if (state.Renderer != null)
            {
                state.Renderer.sharedMaterials = state.OriginalMaterials;
            }
        }

        _states.Clear();
        _target = null;
    }

    private static bool ShouldOutline(Renderer renderer)
    {
        if (renderer == null || !renderer.enabled || !(renderer is MeshRenderer)) return false;
        return !renderer.name.StartsWith("PaintDab_", StringComparison.Ordinal) &&
               !string.Equals(renderer.name, "Palette", StringComparison.Ordinal);
    }
}
