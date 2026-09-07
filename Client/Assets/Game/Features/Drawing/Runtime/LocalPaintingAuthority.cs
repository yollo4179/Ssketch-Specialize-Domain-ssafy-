using System;

/// <summary>
/// <b>임시 구현입니다.</b> 네트워크 경로가 붙기 전까지 로컬 원장에 바로 커밋합니다.
///
/// 이것이 보안 경계가 아니라는 점을 분명히 해 둡니다 — 클라이언트가 스스로 확정하므로
/// 아무것도 막지 못합니다. 이 클래스의 목적은 <b>호출부를 요청/확정 구조로 강제하는
/// 것</b>이고, 그래야 나중에 호스트 확정으로 갈아탈 때 호출부를 고치지 않습니다.
///
/// 콜백을 즉시 호출하지만, 호출부는 <b>즉시성에 기대면 안 됩니다.</b> 와이어 구현은
/// 왕복 뒤에 부르게 됩니다.
/// </summary>
public sealed class LocalPaintingAuthority : IPaintingAuthority
{
    private readonly PaintingLedger _ledger;

    public LocalPaintingAuthority(PaintingLedger ledger)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
    }

    public PaintingLedger Ledger => _ledger;

    public void RequestBeginTheft(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult) =>
        Complete(paintingId, _ledger.BeginTheft(paintingId, actorId), onResult);

    public void RequestCancelTheft(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult) =>
        Complete(paintingId, _ledger.CancelTheft(paintingId, actorId), onResult);

    public void RequestCarry(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult) =>
        Complete(paintingId, _ledger.Carry(paintingId, actorId), onResult);

    public void RequestDrop(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult) =>
        Complete(paintingId, _ledger.Drop(paintingId, actorId), onResult);

    public void RequestPlace(
        uint paintingId,
        uint actorId,
        uint houseId,
        uint slotId,
        uint houseOwnerActorId,
        Action<PaintingCommandResult> onResult) =>
        Complete(
            paintingId,
            _ledger.Place(paintingId, actorId, houseId, slotId, houseOwnerActorId),
            onResult);

    private void Complete(
        uint paintingId, ePaintingCommitResult code, Action<PaintingCommandResult> onResult)
    {
        onResult?.Invoke(new PaintingCommandResult(code, _ledger.Find(paintingId)));
    }
}
