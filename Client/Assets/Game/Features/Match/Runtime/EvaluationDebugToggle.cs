#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

/// <summary>추후 평가 디버그 진입점 재사용을 위해 보존합니다. 자동 생성과 키 입력은 연결하지 않습니다.</summary>
[DisallowMultipleComponent]
public sealed class EvaluationDebugToggle : MonoBehaviour
{
    public static void Ensure()
    {
        if (FindAnyObjectByType<EvaluationDebugToggle>() != null) return;
        new GameObject(nameof(EvaluationDebugToggle)).AddComponent<EvaluationDebugToggle>();
    }

}
#endif
