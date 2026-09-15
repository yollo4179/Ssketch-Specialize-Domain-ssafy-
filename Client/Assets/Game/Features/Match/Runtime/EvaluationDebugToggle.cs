#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>F3으로 현재 라운드의 평가 테스트 화면을 여닫는 개발 전용 진입점입니다.</summary>
[DisallowMultipleComponent]
public sealed class EvaluationDebugToggle : MonoBehaviour
{
    public static void Ensure()
    {
        if (FindAnyObjectByType<EvaluationDebugToggle>() != null) return;
        new GameObject(nameof(EvaluationDebugToggle)).AddComponent<EvaluationDebugToggle>();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.f3Key.wasPressedThisFrame) return;

        PhaseController phase = PhaseController.Current;
        if (phase == null)
        {
            Debug.LogWarning("[EvaluationDebug] PhaseController가 없어 평가 UI를 열 수 없습니다.");
            return;
        }

        if (phase.IsEvaluationOpenForTesting)
        {
            phase.ForceCloseEvaluationForTesting();
            return;
        }

        if (!phase.CanOpenEvaluationForTesting)
        {
            Debug.LogWarning("[EvaluationDebug] 평가 UI는 Dawn 페이즈에서만 열 수 있습니다.");
            return;
        }

        if (!phase.ForceOpenEvaluationForTesting())
        {
            Debug.LogWarning(
                "[EvaluationDebug] 현재 평가 목록에 그림이 없어 UI를 열지 못했습니다.");
        }
    }
}
#endif
