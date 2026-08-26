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
