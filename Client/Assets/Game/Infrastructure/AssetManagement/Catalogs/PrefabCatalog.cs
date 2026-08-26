using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "PrefabCatalog",
    menuName = "Game/Asset Management/Prefab Catalog")]
public sealed class PrefabCatalog : ScriptableObject
{
    [SerializeField] private List<PrefabCatalogEntry> _entries = new();

    private Dictionary<ePrefabId, GameObject> _prefabs;

    public GameObject Get(ePrefabId id)
    {
        if (id == ePrefabId.NONE)
        {
            throw new ArgumentException(
                "ePrefabId.NONE은 프리팹 조회에 사용할 수 없습니다.",
                nameof(id));
        }

        Initialize();

        if (_prefabs.TryGetValue(id, out GameObject prefab))
        {
            return prefab;
        }

        throw new KeyNotFoundException(
            $"PrefabCatalog에 {id}가 등록되지 않았습니다.");
    }

    public bool TryGet(ePrefabId id, out GameObject prefab)
    {
        if (id == ePrefabId.NONE)
        {
            prefab = null;
            return false;
        }

        Initialize();
        return _prefabs.TryGetValue(id, out prefab);
    }

    private void OnEnable()
    {
        _prefabs = null;
    }

    private void OnValidate()
    {
        _prefabs = null;
    }

    public void Initialize()
    {
        if (_prefabs != null)
        {
            return;
        }

        var prefabs = new Dictionary<ePrefabId, GameObject>(_entries.Count);

        for (int index = 0; index < _entries.Count; index++)
        {
            PrefabCatalogEntry entry = _entries[index];
            if (entry == null)
            {
                throw new InvalidOperationException(
                    $"PrefabCatalog의 {index}번 Entry가 비어 있습니다.");
            }

            if (entry.Id == ePrefabId.NONE)
            {
                throw new InvalidOperationException(
                    $"PrefabCatalog의 {index}번 Entry에 ID가 지정되지 않았습니다.");
            }

            if (entry.Prefab == null)
            {
                throw new InvalidOperationException(
                    $"PrefabCatalog의 {entry.Id} 프리팹이 비어 있습니다.");
            }

            if (prefabs.ContainsKey(entry.Id))
            {
                throw new InvalidOperationException(
                    $"PrefabCatalog에 중복된 ID가 있습니다: {entry.Id}");
            }

            prefabs.Add(entry.Id, entry.Prefab);
        }

        _prefabs = prefabs;
    }
}
