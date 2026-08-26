using UnityEngine;

/// <summary>
/// PlayerInteractor가 상호작용 대상의 구체 타입(어떤 Feature가 구현했는지)을 모르는 채로
/// 거리 판정, 프롬프트, 실행을 처리할 수 있게 하는 계약입니다.
/// Player Feature는 이 인터페이스만 참조하며, 구현체(PaintingEasel 등)가 속한 상위 Feature를
/// 직접 참조하지 않습니다.
/// </summary>
public interface IInteractable
{
    float InteractionRange { get; }
    string InteractPromptText { get; }

    /// <summary>
    /// 실행 중인 상호작용이 상호작용자를 제자리에 묶어 두는 동안(예: 그림 그리기) true입니다.
    /// PlayerInteractor는 이 값이 true인 동안 이동을 잠그고, false로 바뀌면 다시 풀어줍니다.
    /// </summary>
    bool HoldsInteractorInPlace { get; }

    bool CanInteract(Vector3 interactorPosition);
    void Interact();
}
