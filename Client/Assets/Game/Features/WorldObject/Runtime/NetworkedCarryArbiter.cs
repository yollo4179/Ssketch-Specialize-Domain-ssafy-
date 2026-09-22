using System;
using UnityEngine;

/// <summary>
/// 집기·놓기를 서버 확정 경로로 돌리는 중재자입니다.
/// </summary>
/// <remarks>
/// 흐름은 이렇습니다.
/// <code>
/// E 누름 → PlayerInteractor.TryGrab
///        → CarryArbiter.HandleGrab  (여기)
///        → WorldObjectService.PickUpAsync   ← 로컬에서는 아직 아무 일도 없다
///        → 서버가 판정
///        → 2406 확정 알림
///        → OnObjectChanged → 그때 손에 붙는다
/// </code>
///
/// 요청 시점에 미리 붙이지 않는 것이 핵심입니다. 미리 붙이면 거절당했을 때 되돌려야 하고,
/// 두 사람이 동시에 집으려 한 순간 <b>둘 다 자기 화면에서는 집은 것으로</b> 보입니다.
/// 왕복 지연만큼 손에 늦게 들어오는 대신, 내 화면과 남의 화면이 어긋나지 않습니다.
///
/// <see cref="PlayerInteractor"/>를 직접 참조하지 않고 콜백으로 받습니다 — 그래야
/// Unity 없이 이 판정 로직만 떼어 검증할 수 있습니다.
/// </remarks>
public sealed class NetworkedCarryArbiter : ICarryArbiter, IDisposable
{
    private readonly IWorldObjectService _objects;
    private readonly Func<CarryableObject, ushort> _resolveEntityIdentifier;
    private readonly Action<ushort> _grantToLocal;
    private readonly Action _revokeFromLocal;
    private readonly Func<TimeSpan> _timeout;

    private ushort _heldByLocal;
    private bool _disposed;

    /// <summary>보낸 명령 수입니다. 진단용입니다.</summary>
    public int CommandsSent { get; private set; }

    /// <summary>서버가 거절했거나 네트워크 대상이 없어 차단한 명령 수입니다.</summary>
    public int CommandsRejected { get; private set; }

    /// <param name="resolveEntityIdentifier">
    /// 눈앞의 물건이 어떤 오브젝트인지 알려줍니다. 네트워크가 모르는 물건이면 0을
    /// 돌려줍니다. 중재자가 바인딩된 네트워크 모드에서는 해당 요청을 차단하며,
    /// 로컬 즉시 처리는 중재자가 없는 샌드박스에서만 사용합니다.
    /// </param>
    /// <param name="grantToLocal">서버가 "네가 들었다"고 확정했을 때 부릅니다.</param>
    /// <param name="revokeFromLocal">내 손에서 떠났다고 확정됐을 때 부릅니다.</param>
    public NetworkedCarryArbiter(
        IWorldObjectService objects,
        Func<CarryableObject, ushort> resolveEntityIdentifier,
        Action<ushort> grantToLocal,
        Action revokeFromLocal,
        Func<TimeSpan> timeout = null)
    {
        _objects = objects ?? throw new ArgumentNullException(nameof(objects));
        _resolveEntityIdentifier = resolveEntityIdentifier
            ?? throw new ArgumentNullException(nameof(resolveEntityIdentifier));
        _grantToLocal = grantToLocal ?? throw new ArgumentNullException(nameof(grantToLocal));
        _revokeFromLocal = revokeFromLocal ?? throw new ArgumentNullException(nameof(revokeFromLocal));
        _timeout = timeout ?? (() => TimeSpan.FromSeconds(3));

        _objects.Changed += OnObjectChanged;
        _objects.Resynchronized += OnResynchronized;
    }

    public bool HandleGrabRequest(CarryableObject candidate)
    {
        if (_disposed) return false;

        ushort entityIdentifier = _resolveEntityIdentifier(candidate);
        if (entityIdentifier == 0)
        {
            // 중재자가 바인딩된 실제 방에서는 로컬 확정으로 우회하지 않습니다.
            // 네트워크 Entity가 없는 물건은 샌드박스에서만 들 수 있습니다.
            //
            // 여기를 조용히 지나가면 "E를 눌렀는데 아무 일도 없다"로만 보입니다. 그림이
            // 아직 EntityId 에 안 붙은 것인지(2401 미도착), 서버가 거절한 것인지,
            // 애초에 입력이 안 들어온 것인지 화면으로는 갈릴 수가 없습니다.
            CommandsRejected++;
            LogPrinter.LogWarning(
                $"[Carry] 네트워크 Entity 가 없어 집기를 보내지 않았습니다 — " +
                $"object={(candidate != null ? candidate.name : "(없음)")}. " +
                "그림이면 2401 로 EntityId 가 붙기 전입니다.");
            return true;
        }

        // 이미 누가 들고 있으면 보내지 않습니다. 서버도 거절할 요청이라 왕복만 낭비입니다.
        if (_objects.TryGet(entityIdentifier, out WorldObjectState state) && state.IsHeld)
        {
            LogPrinter.Log(LogTag.HostObject,
                $"[Carry] 이미 누가 들고 있어 집기를 보내지 않았습니다 — " +
                $"entity={entityIdentifier} holder={state.HolderEntityIdentifier}");
            return true;
        }

        CommandsSent++;
        Observe(_objects.PickUpAsync(entityIdentifier, _timeout()));
        return true;
    }

    public bool HandleReleaseRequest(CarryableObject held)
    {
        if (_disposed) return false;

        ushort entityIdentifier = _resolveEntityIdentifier(held);
        if (entityIdentifier == 0)
        {
            // 집기 쪽과 같은 이유로 경고를 남깁니다. 여기서 조용히 true 를 돌려주면
            // 호출자는 "중재자가 처리했다"고 믿고 로컬 처리도 건너뛰어, 화면에는
            // <b>R 을 눌렀는데 그림이 손에 그대로 붙어 있는 것</b>만 보입니다 —
            // 입력이 안 들어온 것인지, EntityId 가 아직 없는 것인지, 서버가 거절한
            // 것인지 갈릴 방법이 없었습니다.
            CommandsRejected++;
            LogPrinter.LogWarning(
                "[Carry] 네트워크 Entity 가 없어 놓기를 보내지 않았습니다 — " +
                $"object={(held != null ? held.name : "(없음)")}. " +
                "그림이면 2401 로 EntityId 가 붙기 전입니다.");
            return true;
        }

        CommandsSent++;
        Observe(_objects.DropAsync(entityIdentifier, _timeout()));
        return true;
    }

    /// <summary>지정한 자리(그림이면 집)에 겁니다.</summary>
    public void RequestPlace(ushort entityIdentifier, byte locationSlot)
    {
        if (_disposed) return;
        CommandsSent++;
        Observe(_objects.PlaceAsync(entityIdentifier, locationSlot, _timeout()));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _objects.Changed -= OnObjectChanged;
        _objects.Resynchronized -= OnResynchronized;
    }

    // ------------------------------------------------------------------ 확정

    private void OnObjectChanged(WorldObjectChange change) => ApplyLocalHolding(change.Current);

    /// <summary>
    /// 전체 목록을 다시 받으면 내가 든 것도 다시 판단합니다. 재접속이나 씬 진입 뒤
    /// 손에 든 상태가 어긋나지 않게 하기 위한 것입니다.
    /// </summary>
    private void OnResynchronized()
    {
        WorldObjectState mine = _objects.HeldByLocalPlayer;
        if (mine != null)
        {
            ApplyLocalHolding(mine);
            return;
        }

        if (_heldByLocal != 0)
        {
            _heldByLocal = 0;
            _revokeFromLocal();
        }
    }

    private void ApplyLocalHolding(WorldObjectState state)
    {
        ushort local = _objects.LocalEntityIdentifier;
        if (local == 0)
        {
            // 내 EntityId 를 모르면 확정이 와도 손에 붙지도, 손에서 떨어지지도 않습니다.
            // 조용히 지나가면 "서버는 확정했는데 화면만 안 바뀐다"가 되어, 입력 문제와
            // 구분되지 않습니다.
            LogPrinter.LogWarning(
                "[Carry] 내 EntityId 를 아직 몰라 확정을 적용하지 못했습니다 — " +
                $"object={state.EntityIdentifier} holder={state.HolderEntityIdentifier}");
            return;
        }

        bool nowMine = state.HolderEntityIdentifier == local;

        if (nowMine)
        {
            if (_heldByLocal == state.EntityIdentifier) return;
            _heldByLocal = state.EntityIdentifier;
            _grantToLocal(state.EntityIdentifier);
            return;
        }

        // 내가 들고 있던 것이 떠났습니다 — 내려놨거나 남이 훔쳐 갔거나.
        if (_heldByLocal != state.EntityIdentifier) return;
        _heldByLocal = 0;
        _revokeFromLocal();
    }

    private async void Observe(System.Threading.Tasks.Task<WorldObjectCommandResult> command)
    {
        try
        {
            WorldObjectCommandResult result = await command;
            if (!result.IsSuccess)
            {
                CommandsRejected++;

                // 경고로 냅니다. 예전에는 LogTag.WorldObject 였는데 그 태그는 <b>기본이
                // 꺼짐</b>이라(LogPrinter.TagEnabled), 서버가 집기·놓기를 거절해도 화면에도
                // 로그에도 아무것도 남지 않았습니다 — "R 을 눌렀는데 그림이 그대로"의
                // 원인을 가리는 자리였습니다.
                LogPrinter.LogWarning($"[Carry] 서버가 명령을 거절했습니다: {result.Result}");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception exception)
        {
            CommandsRejected++;
            LogPrinter.LogWarning($"[WorldObject] 명령 전송 실패: {exception.Message}");
        }
    }
}
