using System;
using System.Collections.Generic;

/// <summary>
/// 그림의 운반·드롭·배치·귀속을 확정하는 <b>단일 writer</b>입니다 (CHS-028).
///
/// <b>UnityEngine에 의존하지 않습니다.</b> 시간은 호출자가 넘기고 씬 오브젝트를 모르므로,
/// EditMode 테스트에서 프레임 없이 규칙을 그대로 검증할 수 있습니다. 씬에 반영하는 일은
/// <see cref="Painting"/>이 <see cref="Changed"/>를 구독해 처리합니다.
///
/// 지금은 로컬에서 이 클래스가 확정하지만, 와이어가 붙으면 확정 주체가 호스트로 넘어가고
/// 이 클래스는 <c>PaintingChange</c>를 받아 적용하는 쪽이 됩니다. 그래서 모든 변경이
/// <see cref="Commit"/> 하나를 지나가게 두었습니다 — 그 자리가 수신부가 됩니다.
///
/// 한 번에 한 사람만 들 수 있고, 이미 남이 들고 있는 그림을 가로채지 못합니다. 두 사람이
/// 동시에 요청하면 먼저 커밋된 쪽만 성공합니다.
/// </summary>
public sealed class PaintingLedger
{
    private readonly Dictionary<uint, PaintingRecord> _records =
        new Dictionary<uint, PaintingRecord>();

    private uint _nextPaintingId = 1;

    /// <summary>
    /// 운반 중 이동속도 배율입니다(10000 = 100%). 현재 50% 감소입니다.
    ///
    /// 기획서 §7.3과 요구사항 CHS-008에는 10%로 적혀 있지만 <b>50%가 의도된 현재
    /// 값입니다</b> — 10%는 물론 30%로도 감속이 체감되지 않아 두 번 상향한 것이고, 문서 갱신이 아직
    /// 안 된 상태입니다. <b>운반 감속의 정의는 이 상수 하나</b>이고,
    /// <see cref="PlayerMovementConfig.CarrySpeedMultiplier"/>가 이 값을 나눠 씁니다.
    ///
    /// <b>확정값은 아닙니다.</b> 기획서가 "감소율은 집과 집 사이의 거리를 기준으로
    /// 결정한다"고 적었으므로 맵이 확정되면 다시 조정됩니다. 그때 이 상수만 고치면
    /// 모터와 와이어가 함께 따라옵니다.
    /// </summary>
    public const ushort CarryMoveSpeedRateBp = 5000;

    /// <summary>확정이 반영될 때마다 발생합니다. 표현 계층이 이걸 보고 씬을 맞춥니다.</summary>
    public event Action<PaintingRecord> Changed;

    public int Count => _records.Count;

    /// <summary>그림을 원장에 등록하고 새 ID를 발급합니다.</summary>
    public PaintingRecord Register(uint creatorActorId)
    {
        uint id = _nextPaintingId++;

        // 지금은 논리 그림과 Canvas가 1:1이라 같은 값을 씁니다. 계약상 별개 필드이므로
        // 나중에 한 그림에 여러 Canvas가 붙어도 이 자리만 바꾸면 됩니다.
        PaintingRecord record = new PaintingRecord(id, id, creatorActorId);
        _records[id] = record;
        return record;
    }

    public PaintingRecord Find(uint paintingId) =>
        _records.TryGetValue(paintingId, out PaintingRecord record) ? record : null;

    public IEnumerable<PaintingRecord> All => _records.Values;

    public void Clear()
    {
        _records.Clear();
        _nextPaintingId = 1;
    }

    // ------------------------------------------------------------ 명령

    /// <summary>CHS-006 — 남의 그림 앞에서 홀드를 시작합니다.</summary>
    public ePaintingCommitResult BeginTheft(uint paintingId, uint actorId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State == ePaintingState.EvaluationLocked) return ePaintingCommitResult.DeniedByState;
        if (record.State == ePaintingState.Carried) return ePaintingCommitResult.DeniedByState;

        // 이미 다른 사람이 홀드 중이면 끼어들 수 없습니다. 먼저 시작한 쪽이 임자입니다.
        if (record.State == ePaintingState.TheftInProgress && record.CarrierActorId != actorId)
        {
            return ePaintingCommitResult.DeniedByState;
        }

        return Commit(record, ePaintingState.TheftInProgress, actorId,
            record.LastSecuredHouseId, record.PlacementSlotId, record.MoveSpeedRateBp);
    }

    /// <summary>홀드를 중간에 놓았습니다. 원래 상태로 되돌립니다.</summary>
    public ePaintingCommitResult CancelTheft(uint paintingId, uint actorId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State != ePaintingState.TheftInProgress) return ePaintingCommitResult.DeniedByState;
        if (record.CarrierActorId != actorId) return ePaintingCommitResult.NotOwner;

        // 마지막 유효 배치가 있으면 집으로, 없으면 바닥에 있던 것으로 돌립니다.
        ePaintingState restored = record.LastSecuredHouseId != 0
            ? ePaintingState.InHome
            : ePaintingState.Dropped;

        return Commit(record, restored, 0,
            record.LastSecuredHouseId, record.PlacementSlotId, 10000);
    }

    /// <summary>
    /// 그림을 듭니다. 소유권은 집기 허용 조건이 아니라 창작자·점수 귀속 정보이므로,
    /// 현재 다른 사람이 들고 있지 않다면 누구나 즉시 들 수 있습니다.
    /// </summary>
    public ePaintingCommitResult Carry(uint paintingId, uint actorId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State == ePaintingState.EvaluationLocked) return ePaintingCommitResult.DeniedByState;

        // 남이 들고 있으면 뺏을 수 없습니다. 경쟁 요청은 여기서 걸러집니다.
        if (record.State == ePaintingState.Carried && record.CarrierActorId != actorId)
        {
            return ePaintingCommitResult.DeniedByState;
        }

        // 이전 홀드 요청이 남아 있더라도 그 시도를 시작한 사람 외에는 가져갈 수 없습니다.
        // 새 UI에서는 홀드를 만들지 않지만 구버전 호출과의 호환을 위해 상태 자체는 유지합니다.
        if (record.State == ePaintingState.TheftInProgress
            && record.CarrierActorId != actorId)
        {
            return ePaintingCommitResult.NotOwner;
        }

        // 집에서 들어 올리는 순간 배치는 풀리지만 lastSecuredHouseId는 남깁니다.
        return Commit(record, ePaintingState.Carried, actorId,
            record.LastSecuredHouseId, 0, CarryMoveSpeedRateBp);
    }

    /// <summary>들고 있던 그림을 놓습니다. 기절로 강제 드롭될 때도 같은 경로입니다.</summary>
    public ePaintingCommitResult Drop(uint paintingId, uint actorId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State != ePaintingState.Carried) return ePaintingCommitResult.DeniedByState;
        if (record.CarrierActorId != actorId) return ePaintingCommitResult.NotOwner;

        return Commit(record, ePaintingState.Dropped, 0,
            record.LastSecuredHouseId, 0, 10000);
    }

    /// <summary>집에 배치합니다. 여기서만 <c>lastSecuredHouseId</c>가 갱신됩니다.</summary>
    public ePaintingCommitResult Place(
        uint paintingId, uint actorId, uint houseId, uint slotId, uint houseOwnerActorId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State == ePaintingState.EvaluationLocked) return ePaintingCommitResult.DeniedByState;
        if (houseId == 0) return ePaintingCommitResult.NotAvailable;

        // 들고 있는 사람만 놓을 수 있습니다. 단 actorId 0은 자동 배치(낮 종료 회수 등)입니다.
        if (actorId != 0 && record.State == ePaintingState.Carried && record.CarrierActorId != actorId)
        {
            return ePaintingCommitResult.NotOwner;
        }

        ePaintingCommitResult result = Commit(record, ePaintingState.InHome, 0,
            houseId, slotId, 10000);

        // 창작자 집에 안전하게 돌아왔으면 도둑질 누적을 지웁니다 — 되찾아 온 그림으로
        // 검거되면 안 되기 때문입니다.
        if (result == ePaintingCommitResult.Success && houseOwnerActorId == record.CreatorActorId)
        {
            record.ClearStolenHold();
        }

        return result;
    }

    /// <summary>
    /// 창작자를 확정 지정합니다.
    ///
    /// <c>Painting.CreateFromCanvas</c>는 <c>AddComponent</c>(= Awake, 여기서 등록)를
    /// 먼저 하고 그다음에 소유자를 지정합니다. 그래서 등록 시점의 창작자는 프리팹
    /// 기본값이며, 뒤늦게 <b>덮어써야</b> 합니다. 채우기만 하는 <see cref="ResolveCreator"/>로는
    /// 라이벌 그림이 로컬 플레이어 것으로 남습니다.
    /// </summary>
    public void AssignCreator(uint paintingId, uint actorId)
    {
        Find(paintingId)?.AssignCreator(actorId);
    }

    /// <summary>
    /// 참가자 목록이 늦게 만들어져 0으로 등록된 창작자를 맞춥니다.
    /// revision을 올리지 않습니다 — 사실이 바뀐 게 아니라 처음부터의 값을 채우는 것입니다.
    /// </summary>
    public void ResolveCreator(uint paintingId, uint actorId)
    {
        Find(paintingId)?.ResolveCreator(actorId);
    }

    /// <summary>
    /// 폭발·총격 같은 외력에 집에서 튕겨 나갔습니다.
    ///
    /// 플레이어 명령이 아니라 <b>물리 결과</b>이므로 요청 경로를 타지 않습니다.
    /// 와이어가 붙으면 호스트가 판정해 <c>PaintingChange</c>로 내려보내는 값이 됩니다.
    /// </summary>
    public ePaintingCommitResult KnockLoose(uint paintingId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State != ePaintingState.InHome) return ePaintingCommitResult.DeniedByState;

        return Commit(record, ePaintingState.Dropped, 0,
            record.LastSecuredHouseId, 0, 10000);
    }

    /// <summary>아침 평가를 위해 동결합니다. 이후 운반 명령은 전부 거부됩니다.</summary>
    public ePaintingCommitResult LockForEvaluation(uint paintingId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;

        return Commit(record, ePaintingState.EvaluationLocked, record.CarrierActorId,
            record.LastSecuredHouseId, record.PlacementSlotId, 10000);
    }

    /// <summary>
    /// 서버가 확정해 내려보낸 상태로 로컬 원장을 맞춥니다.
    /// 요청 검증을 다시 수행하지 않습니다. 서버 확정 뒤에 로컬 규칙으로 재검증하면,
    /// 클라이언트가 보지 못한 중간 상태 때문에 정당한 확정을 거부할 수 있기 때문입니다.
    /// </summary>
    public ePaintingCommitResult ApplyAuthoritativeState(
        uint paintingId,
        ePaintingState state,
        uint carrierActorId,
        uint lastSecuredHouseId,
        uint placementSlotId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;

        ushort moveSpeedRateBp = state == ePaintingState.Carried
            ? CarryMoveSpeedRateBp
            : (ushort)10000;

        ePaintingCommitResult result = Commit(
            record,
            state,
            carrierActorId,
            lastSecuredHouseId,
            placementSlotId,
            moveSpeedRateBp);

        if (result == ePaintingCommitResult.Success
            && state == ePaintingState.InHome
            && lastSecuredHouseId == record.CreatorActorId)
        {
            record.ClearStolenHold();
        }

        return result;
    }

    /// <summary>
    /// 훔친 상태로 들고 있는 시간을 누적합니다 (CHS-021).
    /// 창작자 본인이 들고 있으면 누적하지 않습니다.
    /// </summary>
    public void AccumulateStolenHold(uint paintingId, float deltaSeconds)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null || deltaSeconds <= 0f) return;
        if (record.State != ePaintingState.Carried) return;
        if (record.CarrierActorId == 0 || record.CarrierActorId == record.CreatorActorId) return;

        record.AddStolenHold(deltaSeconds);
    }

    /// <summary>
    /// <b>귀속 집만</b> 바꿉니다. 전시 상태(<see cref="ePaintingState.InHome"/>)와 슬롯은
    /// 건드리지 않습니다.
    /// </summary>
    /// <remarks>
    /// <b>왜 <see cref="Place"/> 와 따로 두는가.</b> 예전에는 소유권 이전과 이젤에 거는
    /// 것이 한 동작이었습니다 — 집 배달 존에 들어온 그림을 <c>House</c> 가 곧바로 이젤로
    /// 빨아들이면서 <c>Place</c> 가 불렸고, 그때 <c>LastSecuredHouseId</c> 가 함께
    /// 바뀌었습니다. 그래서 <b>남의 집 안에 그림을 내려놓기만 해도 이젤로 순간이동</b>했고,
    /// 훔친 그림을 현관에 버려 둘 수도 없었습니다.
    ///
    /// 둘은 다른 사건입니다.
    /// <list type="bullet">
    ///   <item><b>귀속</b>은 그림이 집 구역에 <b>들어오는 순간</b> 정해집니다. 바닥에
    ///         있든 이젤에 걸렸든 상관없습니다.</item>
    ///   <item><b>전시</b>는 사람이 화판 앞에서 <b>직접</b> 거는 동작입니다.</item>
    /// </list>
    ///
    /// 평가 중에는 받지 않습니다 — 그때의 귀속은 이미 굳은 값입니다.
    /// </remarks>
    public ePaintingCommitResult Secure(uint paintingId, uint houseId)
    {
        PaintingRecord record = Find(paintingId);
        if (record == null) return ePaintingCommitResult.UnknownPainting;
        if (record.State == ePaintingState.EvaluationLocked) return ePaintingCommitResult.DeniedByState;
        if (houseId == 0) return ePaintingCommitResult.NotAvailable;
        if (record.LastSecuredHouseId == houseId) return ePaintingCommitResult.Success;

        ePaintingCommitResult result = Commit(
            record, record.State, record.CarrierActorId, houseId,
            record.PlacementSlotId, record.MoveSpeedRateBp);

        // 창작자 집에 돌아왔으면 도둑질 누적을 지웁니다 — Place 와 같은 이유입니다.
        if (result == ePaintingCommitResult.Success && houseId == record.CreatorActorId)
        {
            record.ClearStolenHold();
        }

        return result;
    }

    /// <summary>
    /// 밤이 끝난 시점의 점수 귀속 대상입니다. 현재 위치가 아니라 <b>마지막 유효 집</b>이
    /// 기준입니다 (CHS-007, EXC-004).
    /// </summary>
    public uint ResolveScoringHouseId(uint paintingId)
    {
        PaintingRecord record = Find(paintingId);
        return record != null ? record.LastSecuredHouseId : 0;
    }

    /// <summary>
    /// 상태 변경이 지나가는 <b>유일한 통로</b>입니다. 와이어가 붙으면 여기가
    /// <c>PaintingChange</c> 수신부가 됩니다.
    /// </summary>
    private ePaintingCommitResult Commit(
        PaintingRecord record,
        ePaintingState state,
        uint carrierActorId,
        uint lastSecuredHouseId,
        uint placementSlotId,
        ushort moveSpeedRateBp)
    {
        record.Apply(state, carrierActorId, lastSecuredHouseId, placementSlotId, moveSpeedRateBp);
        Changed?.Invoke(record);
        return ePaintingCommitResult.Success;
    }
}
