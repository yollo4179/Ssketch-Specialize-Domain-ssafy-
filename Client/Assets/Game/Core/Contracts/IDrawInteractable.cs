/// <summary>
/// F 키로 다루는 "그리는 면"입니다 — 낮의 이젤(<c>PaintingEasel</c>)과 밤의 보강 대상
/// 그림(<c>PaintingTouchUp</c>)이 구현합니다.
///
/// 계약 자체는 <see cref="IInteractable"/>과 같고, PlayerInteractor가 어떤 키로 잡을지만
/// 구분합니다. E는 줍기·놓기·일반 상호작용, F는 그리기·보강입니다.
/// </summary>
public interface IDrawInteractable : IInteractable
{
}
