using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 서버가 확정한 그림 소유권 한 벌입니다.
/// </summary>
/// <remarks>
/// 2415는 변화분이 아니라 <b>매번 전체</b>가 오므로 이것도 통째로 갈아 끼웁니다.
///
/// <b>찾을 때는 <see cref="ArtworkOwnershipRecord.OriginalOwnerPlayerIdentifier"/>로
/// 찾습니다.</b> 서버는 그림을 <c>ArtworkIdentifier</c>(u64)로 부르는데 클라이언트에는
/// 그 번호와 씬의 그림 오브젝트를 잇는 표가 없습니다. 반면 "그린 사람"은 훔쳐 가도
/// 바뀌지 않고, 이 게임은 라운드마다 사람당 한 점이라 <b>창작자가 곧 그림의 이름</b>이
/// 됩니다. 소유자로 찾으면 안 됩니다 — 그 값이 바로 훔쳐 갈 때 바뀌는 값입니다.
/// </remarks>
public sealed class ArtworkOwnershipSnapshot
{
    public static readonly ArtworkOwnershipSnapshot Empty =
        new ArtworkOwnershipSnapshot(0u, 0, Array.Empty<ArtworkOwnershipRecord>());

    public ArtworkOwnershipSnapshot(
        uint gameLoopIdentifier, byte round, IReadOnlyList<ArtworkOwnershipRecord> artworks)
    {
        GameLoopIdentifier = gameLoopIdentifier;
        Round = round;
        Artworks = artworks ?? Array.Empty<ArtworkOwnershipRecord>();
    }

    public uint GameLoopIdentifier { get; }

    public byte Round { get; }

    public IReadOnlyList<ArtworkOwnershipRecord> Artworks { get; }

    /// <summary>그린 사람으로 그림을 찾습니다. 없으면 false입니다.</summary>
    public bool TryFindByOriginalOwner(ulong playerIdentifier, out ArtworkOwnershipRecord record)
    {
        record = default;
        if (playerIdentifier == 0UL) return false;

        for (int index = 0; index < Artworks.Count; index++)
        {
            if (Artworks[index].OriginalOwnerPlayerIdentifier != playerIdentifier) continue;

            record = Artworks[index];
            return true;
        }

        return false;
    }

    /// <summary>
    /// 아무도 들지 않고 어느 집에도 들어가 있지 않은, <b>밖에 떨어져 있는</b> 그림인지입니다.
    /// 빛기둥을 켜는 유일한 조건입니다.
    /// </summary>
    /// <remarks>
    /// <b>보는 사람이 누구인지는 묻지 않습니다.</b> "밖에 떨어져 있다"는 그림 자체의
    /// 상태라 방 전원에게 똑같이 보입니다. 주인에게만 보이면 남이 흘린 그림을 주우러
    /// 갈 단서가 사라집니다.
    ///
    /// <b>들려 있는 동안에는 켜지 않습니다.</b> 운반자를 따라다니는 기둥은 "여기 그림이
    /// 떨어져 있다"가 아니라 도둑 추적기가 됩니다. 집 안에 들어간 그림도 마찬가지로
    /// 떨어져 있는 것이 아닙니다.
    /// </remarks>
    public static bool IsLyingOutside(in ArtworkOwnershipRecord record) =>
        record.CarrierPlayerIdentifier == 0UL &&
        record.CurrentHouseOwnerPlayerIdentifier == 0UL;
}

public interface IArtworkOwnershipService : IDisposable
{
    /// <summary>서버가 확정한 소유권이 새로 왔습니다.</summary>
    event Action<ArtworkOwnershipSnapshot> Changed;

    /// <summary>마지막으로 받은 소유권입니다. 아직 못 받았으면 비어 있습니다.</summary>
    ArtworkOwnershipSnapshot Current { get; }

    /// <summary>내가 이 월드의 물리 권위(호스트)면 true입니다.</summary>
    bool IsLocalHost { get; }

    /// <summary>
    /// 그림이 집에 들어갔거나 나갔음을 서버에 알립니다. <b>호스트가 아니면 아무것도
    /// 하지 않습니다.</b>
    /// </summary>
    /// <param name="houseOwnerPlayerIdentifier">들어간 집 주인입니다. 0이면 집 밖입니다.</param>
    /// <returns>실제로 보냈으면 true입니다.</returns>
    ValueTask<bool> ReportHouseEntryAsync(
        ushort objectEntityIdentifier,
        ulong houseOwnerPlayerIdentifier,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// 그림 소유권(2414 / 2415)의 클라이언트 쪽입니다.
/// </summary>
/// <remarks>
/// <b>소유권을 여기서 정하지 않습니다.</b> "남의 집에 들어가면 그 집 주인 것이 된다"는
/// 규칙은 서버 <c>DrawingState::EnterArtworkHouse</c> 에 이미 있습니다. 이 서비스가 하는
/// 일은 둘뿐입니다 — 호스트일 때 출입을 보고하고, 확정된 결과를 받아 두는 것.
///
/// 로컬 원장(<c>PaintingLedger</c>)을 덮어쓰지 않습니다. 그쪽은 운반·배치 같은 화면
/// 상태를 다루고, 여기는 점수가 누구에게 가는지를 다룹니다. 둘을 합치는 것은
/// <c>IPaintingAuthority</c> 를 네트워크 구현으로 갈아 끼우는 별도 작업입니다.
/// </remarks>
public sealed class ArtworkOwnershipService : IArtworkOwnershipService
{
    private readonly INetworkClient _network;
    private readonly IHostAuthoritySession _session;
    private readonly UserSessionManager _userSession;
    private readonly GameLoopClientService _gameLoop;
    private readonly CompositeSubscription _subscriptions = new CompositeSubscription();

    /// <summary>
    /// 그림별 출입 순번입니다.
    /// </summary>
    /// <remarks>
    /// <b>전역 하나로 두면 안 됩니다.</b> 서버가 <c>sequence &lt;= 그 오브젝트의 직전 값</c>
    /// 으로 거르므로, A그림이 5를 쓴 뒤 B그림이 3을 보내면 B가 통째로 버려집니다.
    /// </remarks>
    private readonly Dictionary<ushort, uint> _sequenceByObject = new Dictionary<ushort, uint>();

    private bool _disposed;

    public ArtworkOwnershipService(
        INetworkClient network,
        IHostAuthoritySession session,
        UserSessionManager userSession,
        GameLoopClientService gameLoop)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _userSession = userSession ?? throw new ArgumentNullException(nameof(userSession));
        _gameLoop = gameLoop ?? throw new ArgumentNullException(nameof(gameLoop));

        Current = ArtworkOwnershipSnapshot.Empty;
        _subscriptions.Add(
            _network.Messages.Subscribe<ArtworkOwnershipNotification>(OnOwnershipChanged));
    }

    public event Action<ArtworkOwnershipSnapshot> Changed;

    public ArtworkOwnershipSnapshot Current { get; private set; }

    public bool IsLocalHost =>
        _session.HostPlayerIdentifier != 0u && _userSession.IsMe(_session.HostPlayerIdentifier);

    public async ValueTask<bool> ReportHouseEntryAsync(
        ushort objectEntityIdentifier,
        ulong houseOwnerPlayerIdentifier,
        CancellationToken cancellationToken = default)
    {
        if (_disposed || objectEntityIdentifier == 0) return false;

        // 서버가 현재 호스트가 보낸 것만 받습니다. 게스트가 보내면 버려지고 우리 쪽엔
        // 로그도 안 남으므로, 아예 보내지 않고 여기서 끝냅니다.
        if (!IsLocalHost || !_session.HasWorld) return false;

        GameLoopSnapshot loop = _gameLoop.Current;
        if (loop == null) return false;

        // 서버는 밤(Night)에만 받습니다. 낮에 보낸 것은 조용히 버려집니다.
        if (loop.Phase != ServerGameLoopPhase.Night) return false;

        uint sequence = NextSequence(objectEntityIdentifier);
        await _network.SendAsync(
            new ArtworkHouseEntryRequest(
                _session.World,
                loop.GameLoopId,
                loop.CurrentRound,
                objectEntityIdentifier,
                houseOwnerPlayerIdentifier,
                sequence),
            cancellationToken);

        LogPrinter.Log(LogTag.HostObject,
            $"[Artwork][2414 전송] object={objectEntityIdentifier} " +
            $"house={houseOwnerPlayerIdentifier} sequence={sequence}");
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _subscriptions.Dispose();
    }

    /// <summary>
    /// 이 그림의 다음 순번입니다. 1부터 시작합니다 — 서버가 0을 거부합니다.
    /// </summary>
    private uint NextSequence(ushort objectEntityIdentifier)
    {
        _sequenceByObject.TryGetValue(objectEntityIdentifier, out uint previous);

        uint next = previous + 1u;
        _sequenceByObject[objectEntityIdentifier] = next;
        return next;
    }

    private void OnOwnershipChanged(ArtworkOwnershipNotification notification)
    {
        if (_disposed || notification == null) return;

        Current = new ArtworkOwnershipSnapshot(
            notification.GameLoopIdentifier, notification.Round, notification.Artworks);

        LogPrinter.Log(LogTag.HostObject,
            $"[Artwork][2415 수신] loop={notification.GameLoopIdentifier} " +
            $"round={notification.Round} count={notification.Artworks.Count}");

        Changed?.Invoke(Current);
    }
}
