using System;
using UnityEngine;

[Serializable]
public sealed class PrefabCatalogEntry
{
    [SerializeField] private ePrefabId _id = ePrefabId.NONE;
    [SerializeField] private GameObject _prefab;
    [SerializeField] private string _resourcesPath;

    public ePrefabId Id => _id;

    public GameObject Prefab
    {
        get
        {
            if (_prefab != null)
            {
                return _prefab;
            }

            return string.IsNullOrWhiteSpace(_resourcesPath)
                ? null
                : Resources.Load<GameObject>(_resourcesPath);
        }
    }
}
