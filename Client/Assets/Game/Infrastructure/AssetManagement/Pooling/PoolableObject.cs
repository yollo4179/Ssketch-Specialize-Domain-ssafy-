using UnityEngine;

[DisallowMultipleComponent]
public class PoolableObject : MonoBehaviour
{
    internal ObjectPool Owner { get; private set; }

    public ePrefabId ePrefabId { get; private set; } = ePrefabId.NONE;
    public bool IsRented { get; private set; }

    internal void Bind(ObjectPool owner, ePrefabId prefabId)
    {
        if (Owner != null && !ReferenceEquals(Owner, owner))
        {
            throw new System.InvalidOperationException(
                $"{name} 인스턴스는 이미 다른 Pool에 등록되어 있습니다.");
        }

        Owner = owner;
        ePrefabId = prefabId;
    }

    internal void NotifyRent()
    {
        IsRented = true;
        OnRent();
    }

    internal void NotifyReturn()
    {
        OnReturn();
        IsRented = false;
    }

    protected virtual void OnRent()
    {
    }

    protected virtual void OnReturn()
    {
    }
}
