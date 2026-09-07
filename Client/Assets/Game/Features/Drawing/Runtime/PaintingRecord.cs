/// <summary>
/// 그림 한 점에 대해 원장이 들고 있는 사실입니다. CHS-028이 요구한 항목
/// (<c>paintingId → worldEntityId · creator · carrier · lastSecuredHouse · revision</c>)을
/// 그대로 담습니다.
///
/// <b>씬 오브젝트 참조가 하나도 없습니다.</b> 이전에는 소유자가 <c>string</c>이고 집이
/// <c>House</c> 컴포넌트 참조라서 네트워크로 내보낼 수가 없었습니다. 여기서는 전부
/// 정수 ID이며, 씬 오브젝트를 찾는 일은 표현 계층(<see cref="Painting"/>)이 합니다.
/// </summary>
public sealed class PaintingRecord
{
    public PaintingRecord(uint paintingId, uint canvasId, uint creatorActorId)
    {
        PaintingId = paintingId;
        CanvasId = canvasId;
        CreatorActorId = creatorActorId;
        State = ePaintingState.InHome;
        Revision = 1;
    }

    /// <summary>논리 그림 ID입니다. 물리 오브젝트 ID와 역할이 다릅니다.</summary>
    public uint PaintingId { get; }

    /// <summary>콘텐츠(스트로크) Canvas ID입니다. 지금은 1:1이지만 계약상 별개 값입니다.</summary>
    public uint CanvasId { get; }

    /// <summary>그린 사람입니다. 소유권과 다릅니다 — 훔쳐 가도 창작자는 바뀌지 않습니다.</summary>
    public uint CreatorActorId { get; private set; }

    public ePaintingState State { get; private set; }

    /// <summary>지금 들고 있는 사람입니다. 없으면 0입니다.</summary>
    public uint CarrierActorId { get; private set; }

    /// <summary>
    /// 마지막으로 유효하게 놓여 있던 집입니다. <b>점수 귀속의 근거</b>입니다.
    ///
    /// 들고 도망치다 떨어뜨려도 이 값은 남습니다 — 기획이 "밤 종료 시 바닥에 떨어진
    /// 그림은 마지막으로 있던 집의 주인에게" 귀속시키기 때문입니다(CHS-007, EXC-004).
    /// "현재 운반자 = 점수 소유자"로 단순화하면 안 되는 이유가 이것입니다.
    /// </summary>
    public uint LastSecuredHouseId { get; private set; }

    /// <summary>집 안의 배치 슬롯입니다. 해당 없으면 0입니다.</summary>
    public uint PlacementSlotId { get; private set; }

    /// <summary>변경할 때마다 오릅니다. 동시 요청 경쟁을 이 값으로 가릅니다.</summary>
    public uint Revision { get; private set; }

    /// <summary>훔친 상태로 들고 있던 누적 시간(초)입니다. 도둑 확정 판정에 씁니다
    /// (CHS-021, 누적 2초). 자기 집에 안전하게 놓이면 0으로 돌아갑니다.</summary>
    public float StolenHoldSeconds { get; private set; }

    /// <summary>운반자에게 걸리는 이동속도 배율입니다(10000 = 100%).</summary>
    public ushort MoveSpeedRateBp { get; private set; } = 10000;

    internal void Apply(
        ePaintingState state,
        uint carrierActorId,
        uint lastSecuredHouseId,
        uint placementSlotId,
        ushort moveSpeedRateBp)
    {
        State = state;
        CarrierActorId = carrierActorId;
        LastSecuredHouseId = lastSecuredHouseId;
        PlacementSlotId = placementSlotId;
        MoveSpeedRateBp = moveSpeedRateBp;
        Revision++;
    }

    /// <summary>참가자 목록이 아직 없어 0으로 등록된 창작자를 뒤늦게 맞춥니다.
    /// 한 번 정해진 뒤에는 바뀌지 않습니다 — 창작자는 훔쳐 가도 그대로입니다.</summary>
    internal void ResolveCreator(uint actorId)
    {
        if (CreatorActorId == 0 && actorId != 0)
        {
            CreatorActorId = actorId;
        }
    }

    /// <summary>창작자를 확정 지정합니다. 생성 직후 소유자를 정할 때 씁니다 —
    /// <c>Awake</c>가 <c>SetOwnerLabel</c>보다 먼저 도는 생성 경로가 있기 때문입니다.</summary>
    internal void AssignCreator(uint actorId)
    {
        CreatorActorId = actorId;
    }

    internal void AddStolenHold(float seconds)
    {
        StolenHoldSeconds += seconds;
    }

    internal void ClearStolenHold()
    {
        StolenHoldSeconds = 0f;
    }
}
