/// <summary>
/// F 키(설정의 "그리기·보강")로 다루는 "그리는 면"입니다 — 낮의 이젤(<c>PaintingEasel</c>)과 밤의 보강 대상
/// 그림(<c>PaintingTouchUp</c>)이 구현합니다.
///
/// PlayerInteractor가 어떤 키로 잡을지와 실제 편집 UI 진입 여부를 구분합니다.
/// F는 시작·종료, 편집 중 ESC는 종료로 동작합니다. E(상호작용·집기)와 키를 나눈 것은
/// 이젤 옆의 무기, 밤에 걸린 그림처럼 둘 다 되는 자리에서 E가 모호해지지 않게 하려는 것입니다.
/// </summary>
public interface IDrawInteractable : IInteractable
{
    /// <summary>캔버스 편집 UI와 자유 커서가 실제로 활성화된 동안 true입니다.</summary>
    bool IsEditing { get; }
}
