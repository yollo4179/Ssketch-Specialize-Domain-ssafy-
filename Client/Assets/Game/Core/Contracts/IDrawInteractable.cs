/// <summary>
/// F 키로 다루는 "그리는 면"입니다 — 낮의 이젤(<c>PaintingEasel</c>)과 밤의 보강 대상
/// 그림(<c>PaintingTouchUp</c>)이 구현합니다.
///
/// PlayerInteractor가 어떤 키로 잡을지와 실제 편집 UI 진입 여부를 구분합니다.
/// E는 줍기·놓기·일반 상호작용, F는 그리기·보강입니다.
/// </summary>
public interface IDrawInteractable : IInteractable
{
    /// <summary>캔버스 편집 UI와 자유 커서가 실제로 활성화된 동안 true입니다.</summary>
    bool IsEditing { get; }
}
