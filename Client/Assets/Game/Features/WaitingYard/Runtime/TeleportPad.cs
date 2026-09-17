using UnityEngine;

/// <summary>
/// 승강장입니다. 위에서 E를 누르면 정해진 좌표로 로컬 플레이어를 옮깁니다.
///
/// <b>임시 · 테스트용입니다.</b> 정식 흐름에서 대기 마당은 로비 → 방 → 대기실 씬으로
/// 들어가는 곳이고, 마을에서 걸어 내려가는 곳이 아닙니다. 이 승강장은 마당을 혼자
/// 빠르게 확인하려고 둔 것입니다 — 정식 대기실 흐름이 붙으면 이 컴포넌트와
/// <see cref="WaitingYardBootstrap"/>의 승강장 생성 부분을 지우면 됩니다.
///
/// <see cref="CharacterController"/>는 자기 위치를 스스로 관리하므로 <c>transform.position</c>
/// 을 그냥 바꾸면 다음 <c>Move</c>에서 원래 자리로 되돌아옵니다. 반드시 껐다가 옮기고 다시
/// 켜야 합니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class TeleportPad : MonoBehaviour, IInteractable
{
    [SerializeField] private Vector3 _destination;
    [SerializeField] private string _destinationName = "";
    [SerializeField, Min(0.5f)] private float _interactionRange = 3f;

    public float InteractionRange => _interactionRange;

    public string InteractPromptText =>
        string.IsNullOrEmpty(_destinationName) ? "E : 이동" : $"E : {_destinationName}(으)로 이동";

    public bool HoldsInteractorInPlace => false;

    public void Configure(Vector3 destination, string destinationName)
    {
        _destination = destination;
        _destinationName = destinationName;
    }

    public bool CanInteract(Vector3 interactorPosition) =>
        Vector3.Distance(interactorPosition, transform.position) <= _interactionRange;

    public void Interact()
    {
        var interactor = FindFirstObjectByType<PlayerInteractor>();
        if (interactor == null)
        {
            LogPrinter.LogWarning("[TeleportPad] 로컬 플레이어를 찾지 못했습니다.", this);
            return;
        }

        Transform player = interactor.transform;
        var controller = player.GetComponent<CharacterController>();

        if (controller != null) controller.enabled = false;
        player.position = _destination;
        if (controller != null) controller.enabled = true;

        LogPrinter.Log(LogTag.TeleportPad, $"[TeleportPad] {_destinationName} 으로 이동했습니다 — {_destination:F1}");
    }
}
