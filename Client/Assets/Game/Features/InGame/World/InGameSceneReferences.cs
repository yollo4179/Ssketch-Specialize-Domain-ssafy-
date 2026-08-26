using UnityEngine;

public sealed class InGameSceneReferences : MonoBehaviour
{
    [SerializeField] private Transform _worldRoot;

    public Transform WorldRoot => _worldRoot;
}
