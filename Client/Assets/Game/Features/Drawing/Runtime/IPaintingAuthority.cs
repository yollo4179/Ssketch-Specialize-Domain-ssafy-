using System;

/// <summary>
/// 그림 명령의 <b>요청 → 확정</b> 경계입니다.
///
/// 이 인터페이스가 있는 이유는 하나입니다 — 호출부가 <b>스스로 상태를 바꾸지 않게</b>
/// 만들기 위해서입니다(ITM-019). 지금까지는 <c>PlayerInteractor</c>가 F를 1초 누르면
/// 그 자리에서 그림을 손에 붙였습니다. 그러면 나중에 호스트가 "그 그림은 이미 남이
/// 들었다"고 답해도 화면에는 이미 들려 있습니다.
///
/// 그래서 모든 명령은 요청이고, 실제 반영은 <paramref name="onResult"/> 안에서만
/// 일어납니다. 확정 주체가 로컬이든 호스트든 호출부 코드는 같습니다.
///
/// 와이어가 붙으면 <see cref="LocalPaintingAuthority"/> 자리에 WorldCommand를 보내고
/// <c>PaintingChange</c>를 기다리는 구현을 끼웁니다.
/// </summary>
public interface IPaintingAuthority
{
    /// <summary>CHS-006 — 남의 그림 앞에서 홀드를 시작합니다.</summary>
    void RequestBeginTheft(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult);

    /// <summary>홀드를 도중에 놓았습니다.</summary>
    void RequestCancelTheft(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult);

    /// <summary>그림을 듭니다.</summary>
    void RequestCarry(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult);

    /// <summary>들고 있던 그림을 놓습니다. 기절 강제 드롭도 이 경로입니다.</summary>
    void RequestDrop(uint paintingId, uint actorId, Action<PaintingCommandResult> onResult);

    /// <summary>집에 배치합니다.</summary>
    void RequestPlace(
        uint paintingId,
        uint actorId,
        uint houseId,
        uint slotId,
        uint houseOwnerActorId,
        Action<PaintingCommandResult> onResult);
}

/// <summary>명령 하나의 결과입니다.</summary>
public readonly struct PaintingCommandResult
{
    public PaintingCommandResult(ePaintingCommitResult code, PaintingRecord record)
    {
        Code = code;
        Record = record;
    }

    public ePaintingCommitResult Code { get; }

    /// <summary>확정된 이후의 원장 상태입니다. 실패했으면 변경 전 상태이거나 null입니다.</summary>
    public PaintingRecord Record { get; }

    public bool IsSuccess => Code == ePaintingCommitResult.Success;
}
