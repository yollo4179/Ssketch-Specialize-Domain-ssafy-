using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>호스트 로컬 입력의 권위 tick 준비 결과를 나타내는 상태입니다.</summary>
public enum AuthorityInputPreparationStatus
{
    /// <summary>권위 tick 공급자가 연결되지 않은 상태입니다.</summary>
    NotBound,
    /// <summary>시뮬레이션 또는 최신 입력 샘플이 아직 준비되지 않은 상태입니다.</summary>
    NotReady,
    /// <summary>Runner가 요청한 tick과 입력 공급자가 가리키는 tick이 다른 상태입니다.</summary>
    TickMismatch,
    /// <summary>이미 더 새로운 명령을 기록하여 요청 tick을 새로 만들 수 없는 상태입니다.</summary>
    OutOfOrder,
    /// <summary>요청 tick의 명령을 이번 호출에서 새로 기록한 상태입니다.</summary>
    Prepared,
    /// <summary>요청 tick의 동일한 명령이 이미 기록되어 있는 상태입니다.</summary>
    AlreadyPrepared,
}

/// <summary>호스트 로컬 입력을 권위 tick 직전에 준비한 결과를 나타내는 상태입니다.</summary>
public readonly struct AuthorityInputPreparationResult
{
    public AuthorityInputPreparationResult(
        AuthorityInputPreparationStatus status,
        PlayerInputCommand command = default,
        uint jumpEventIdentifier = 0,
        uint fireEventIdentifier = 0)
    {
        Status = status;
        Command = command;
        JumpEventIdentifier = jumpEventIdentifier;
        FireEventIdentifier = fireEventIdentifier;
    }

    /// <summary>권위 tick 준비 결과를 나타내는 상태입니다.</summary>
    public AuthorityInputPreparationStatus Status { get; }
    /// <summary>요청 tick에 준비됐거나 이미 존재하는 명령을 나타내는 상태입니다.</summary>
    public PlayerInputCommand Command { get; }
    /// <summary>명령에 연결된 점프 진단 이벤트 번호를 나타내는 상태입니다.</summary>
    public uint JumpEventIdentifier { get; }
    /// <summary>명령에 연결된 발사 진단 이벤트 번호를 나타내는 상태입니다.</summary>
    public uint FireEventIdentifier { get; }
    /// <summary>입력 공급 규칙을 검사할 수 있는 실행 tick인지 나타내는 상태입니다.</summary>
    public bool IsEligible => Status != AuthorityInputPreparationStatus.NotBound &&
                              Status != AuthorityInputPreparationStatus.NotReady;
    /// <summary>요청 tick에 사용할 명령이 실제로 준비되어 있는지 나타내는 상태입니다.</summary>
    public bool HasCommand => Status == AuthorityInputPreparationStatus.Prepared ||
                              Status == AuthorityInputPreparationStatus.AlreadyPrepared;
    /// <summary>이번 호출이 해당 tick 명령의 최초 기록인지 나타내는 상태입니다.</summary>
    public bool WasRecordedNow => Status == AuthorityInputPreparationStatus.Prepared;
}

/// <summary>한 번만 처리해야 하는 입력 edge의 종류를 나타내는 상태입니다.</summary>
public enum InputEdgeKind
{
    /// <summary>점프 입력 edge를 나타내는 상태입니다.</summary>
    Jump,
    /// <summary>발사 입력 edge를 나타내는 상태입니다.</summary>
    Fire,
}

/// <summary>입력 edge가 진단 추적에서 도달한 단계를 나타내는 상태입니다.</summary>
public enum InputEdgeTraceStage
{
    /// <summary>입력 장치에서 edge를 수집한 상태입니다.</summary>
    Captured,
    /// <summary>소비 전 같은 종류의 edge가 이미 있어 기존 이벤트로 합친 상태입니다.</summary>
    Coalesced,
    /// <summary>edge를 특정 권위 tick 명령에 연결한 상태입니다.</summary>
    Attached,
    /// <summary>edge가 들어 있는 불변 명령을 첫 송신 batch에 포함하도록 요청한 상태입니다.</summary>
    FirstSendRequested,
    /// <summary>첫 송신 요청 전에 호스트 확정 경계가 명령 tick을 지나 이력에서 제거한 상태입니다.</summary>
    ResolvedBeforeFirstSend,
    /// <summary>edge가 들어 있는 명령을 호스트 입력 버퍼가 실제로 소비한 상태입니다.</summary>
    Consumed,
    /// <summary>입력 잠금이나 포커스 상실로 아직 연결되지 않은 edge를 취소한 상태입니다.</summary>
    Cancelled,
}

/// <summary>게스트 목표 tick이 확정 경계 기반 범위에 맞춰진 이유를 나타내는 상태입니다.</summary>
public enum GuestInputTickClampReason
{
    /// <summary>목표 tick을 바꾸지 않은 상태입니다.</summary>
    None,
    /// <summary>목표 tick이 확정 경계보다 새롭지 않아 첫 미확정 tick으로 올린 상태입니다.</summary>
    NotNewerThanResolved,
    /// <summary>목표 tick이 확정 경계의 최대 선행 상한보다 앞서 상한으로 내린 상태입니다.</summary>
    MaximumResolvedLead,
    /// <summary>긴 렌더 공백의 앞쪽 tick을 직전 held 입력으로 보충한 상태입니다.</summary>
    Backfill,
}

/// <summary>입력 edge의 수집·합침·명령 연결을 추적하는 진단 이벤트를 나타내는 상태입니다.</summary>
public readonly struct InputEdgeTrace
{
    public InputEdgeTrace(
        uint eventIdentifier,
        InputEdgeKind kind,
        InputEdgeTraceStage stage,
        uint relatedEventIdentifier = 0,
        uint inputTick = 0,
        PressedInputButtons pressedButtons = PressedInputButtons.None,
        float commandCreatedAt = -1f,
        float firstSendRequestedAt = -1f,
        uint desiredTickBeforeClamp = 0,
        uint assignedTickAfterClamp = 0,
        uint lastResolvedTickAtCreation = 0,
        uint estimatedHostTickAtCreation = 0,
        GuestInputTickClampReason clampReason = GuestInputTickClampReason.None)
    {
        EventIdentifier = eventIdentifier;
        Kind = kind;
        Stage = stage;
        RelatedEventIdentifier = relatedEventIdentifier;
        InputTick = inputTick;
        PressedButtons = pressedButtons;
        CommandCreatedAt = commandCreatedAt;
        FirstSendRequestedAt = firstSendRequestedAt;
        DesiredTickBeforeClamp = desiredTickBeforeClamp;
        AssignedTickAfterClamp = assignedTickAfterClamp;
        LastResolvedTickAtCreation = lastResolvedTickAtCreation;
        EstimatedHostTickAtCreation = estimatedHostTickAtCreation;
        ClampReason = clampReason;
    }

    /// <summary>수집된 개별 edge를 식별하는 번호를 나타내는 상태입니다.</summary>
    public uint EventIdentifier { get; }
    /// <summary>점프 또는 발사 중 어느 edge인지 나타내는 상태입니다.</summary>
    public InputEdgeKind Kind { get; }
    /// <summary>edge가 현재 도달한 추적 단계를 나타내는 상태입니다.</summary>
    public InputEdgeTraceStage Stage { get; }
    /// <summary>합침 대상이 된 기존 edge 번호를 나타내는 상태입니다.</summary>
    public uint RelatedEventIdentifier { get; }
    /// <summary>edge가 연결된 권위 입력 tick을 나타내는 상태입니다.</summary>
    public uint InputTick { get; }
    /// <summary>실제 불변 명령에 기록된 pressed 비트를 나타내는 상태입니다.</summary>
    public PressedInputButtons PressedButtons { get; }
    /// <summary>게스트 프로세스 내부 시계로 명령을 만든 시각을 나타내는 상태입니다.</summary>
    public float CommandCreatedAt { get; }
    /// <summary>게스트 프로세스 내부 시계로 첫 송신을 요청한 시각을 나타내는 상태입니다.</summary>
    public float FirstSendRequestedAt { get; }
    /// <summary>ACK 상한을 적용하기 전 목표 tick을 나타내는 상태입니다.</summary>
    public uint DesiredTickBeforeClamp { get; }
    /// <summary>ACK 상한을 적용해 실제 명령에 배정한 tick을 나타내는 상태입니다.</summary>
    public uint AssignedTickAfterClamp { get; }
    /// <summary>명령 생성 당시 마지막으로 수신한 확정 tick을 나타내는 상태입니다.</summary>
    public uint LastResolvedTickAtCreation { get; }
    /// <summary>명령 생성 당시 게스트가 추정한 호스트 tick을 나타내는 상태입니다.</summary>
    public uint EstimatedHostTickAtCreation { get; }
    /// <summary>목표 tick을 변경한 이유를 나타내는 상태입니다.</summary>
    public GuestInputTickClampReason ClampReason { get; }
}

/// <summary>
/// 로컬 입력을 tick 단위 명령으로 기록하고 2000로 올리는 앱 수명 서비스입니다.
/// </summary>
/// <remarks>
/// <b>이벤트가 없는 것은 의도입니다.</b> 30Hz로 오가는 값마다 이벤트를 쏘면 초당 수백 번
/// 델리게이트를 타게 되고, 정작 소비자(예측 재실행)는 어차피 필요한 순간 history를 다시
/// 읽습니다 (<c>HowToUseGameEvent.md</c> §5 "고빈도 데이터").
///
/// 표준안이 정한 세 가지를 이 클래스가 책임집니다.
/// <list type="number">
/// <item>같은 tick의 명령은 <b>불변</b>이다. 재전송할 때 다시 만들지 않는다.</item>
/// <item>history는 <b>송신 직후가 아니라</b> 호스트의 lastResolvedInputTick 이후에 지운다.</item>
/// <item>한 batch에는 1~8개만 싣는다.</item>
/// </list>
/// </remarks>
public interface IPlayerInputStream : IDisposable
{
    /// <summary>아직 호스트가 확정하지 않은 명령 수입니다.</summary>
    int UnresolvedCount { get; }

    /// <summary>호스트가 확정했다고 알려 온 마지막 tick입니다.</summary>
    uint LastResolvedInputTick { get; }

    /// <summary>마지막으로 기록한 명령의 tick입니다. 아직 없으면 0입니다.</summary>
    uint LastRecordedTick { get; }

    HostAuthorityDiagnostics Diagnostics { get; }

    /// <summary>
    /// 새 tick 명령이 history에 처음 기록됐습니다. 로컬 물리 호스트의 즉시 제출 경로가
    /// 사용하며, 네트워크 송신 여부와 무관하게 같은 tick에는 한 번만 발생합니다.
    /// </summary>
    event Action<PlayerInputCommand> CommandRecorded;

    /// <summary>Jump/Fire edge가 수집·합침·명령 연결될 때 발생하는 진단 이벤트입니다.</summary>
    event Action<InputEdgeTrace> EdgeTraced;

    /// <summary>
    /// 로컬 권위 Runner가 다음에 실행할 정확한 tick을 입력 기록에 사용합니다. 반환된
    /// 수명을 해제하면 일반 참가자의 네트워크 선행 tick 계산으로 돌아갑니다.
    /// </summary>
    IDisposable BindAuthorityTickSource(Func<uint> nextTick);

    /// <summary>
    /// 바인딩된 호스트 Runner가 실행할 tick의 로컬 명령을 바로 준비합니다.
    /// 이 메서드는 해당 tick을 Resolve하기 직전에 호출해야 합니다.
    /// </summary>
    AuthorityInputPreparationResult PrepareAuthorityTick(uint inputTick);

    /// <summary>
    /// 아직 권위 tick 명령에 연결되지 않은 Jump/Fire edge를 취소하는 상태 변경입니다.
    /// UI 잠금이나 포커스 상실 뒤에 오래된 단발 입력이 실행되는 것을 막을 때 사용합니다.
    /// </summary>
    void CancelPendingEdges();

    /// <summary>
    /// 이번 프레임의 입력을 기록하고, 송신 주기가 되면 batch로 올립니다.
    /// </summary>
    /// <remarks>
    /// 매 프레임 불러도 됩니다 — 안에서 고정 주기로 솎아냅니다. 같은 tick으로 두 번
    /// 부르면 <b>먼저 기록한 것이 남습니다.</b> 한 tick의 명령이 불변이어야 하기
    /// 때문이며, 이것이 렌더 FPS와 네트워크 주기를 분리하는 지점입니다.
    /// </remarks>
    /// <returns>
    /// 이번 호출에서 새로 기록한 연속 tick 명령 수입니다. 렌더 프레임이 밀려 중간
    /// tick을 채운 경우 2 이상일 수 있습니다.
    /// </returns>
    int Publish(in PlayerInputSample sample);

    /// <summary>
    /// 확정 tick 이후의 명령들을 오래된 순서로 돌려줍니다. 재실행(replay)이 씁니다.
    /// </summary>
    IReadOnlyList<PlayerInputCommand> GetUnresolvedCommands();

    /// <summary>특정 tick의 명령을 찾습니다.</summary>
    bool TryGetCommand(uint inputTick, out PlayerInputCommand command);

    /// <summary>
    /// 호스트가 확정한 tick을 알립니다. 그 이하의 명령을 history에서 걷어냅니다.
    /// </summary>
    void MarkResolved(uint lastResolvedInputTick);

    /// <summary>새 월드로 넘어갈 때 history와 발사 번호를 비웁니다.</summary>
    void Reset();

    /// <summary>다음 발사에 쓸 shotId를 발급합니다. actor별로 단조 증가합니다.</summary>
    uint NextShotIdentifier();
}

/// <summary>
/// 게임 코드가 넘기는 <b>가공되지 않은</b> 한 프레임의 조작 의도입니다.
/// </summary>
/// <remarks>
/// wire의 <see cref="PlayerInputCommand"/>와 나눠 둔 이유는 단위가 다르기 때문입니다.
/// 게임은 -1~1의 float과 도(degree)로 생각하고, wire는 -127~127과 0~65535로 압축합니다.
/// 변환을 이 경계에서 한 번만 하면 게임 코드가 압축 규칙을 몰라도 됩니다.
///
/// <b>이동 입력은 월드 기준입니다.</b> 카메라 기준 입력은 넘기기 전에 변환해야 합니다 —
/// 호스트는 이 클라이언트의 카메라가 어디를 보는지 모릅니다.
/// </remarks>
public readonly struct PlayerInputSample
{
    public PlayerInputSample(
        Vector2 worldMove,
        float aimYawDegrees,
        float aimPitchDegrees,
        bool isSprinting,
        bool isInteractHeld,
        bool jumpPressed,
        bool firePressed,
        uint equippedObjectEntityIdentifier = 0,
        uint equipmentRevision = 0,
        bool isAiming = false,
        Vector3 viewOriginOffset = default)
    {
        WorldMove = worldMove;
        AimYawDegrees = aimYawDegrees;
        AimPitchDegrees = aimPitchDegrees;
        IsSprinting = isSprinting;
        IsInteractHeld = isInteractHeld;
        JumpPressed = jumpPressed;
        FirePressed = firePressed;
        EquippedObjectEntityIdentifier = equippedObjectEntityIdentifier;
        EquipmentRevision = equipmentRevision;
        IsAiming = isAiming;
        ViewOriginOffset = viewOriginOffset;
    }

    /// <summary>월드 XZ 이동 입력입니다. 길이가 1을 넘으면 경계에서 잘립니다.</summary>
    public Vector2 WorldMove { get; }

    public float AimYawDegrees { get; }
    public float AimPitchDegrees { get; }
    public bool IsSprinting { get; }
    public bool IsInteractHeld { get; }

    /// <summary>이번 tick에 <b>새로</b> 눌린 점프입니다.</summary>
    public bool JumpPressed { get; }

    /// <summary>이번 tick에 <b>새로</b> 눌린 발사입니다.</summary>
    public bool FirePressed { get; }
    public uint EquippedObjectEntityIdentifier { get; }
    public uint EquipmentRevision { get; }

    /// <summary>이번 tick에 조준 중입니다(1인칭 또는 우클릭 견착).
    /// 호스트가 캐릭터를 조준 방향으로 돌릴지 정하는 근거입니다.</summary>
    public bool IsAiming { get; }

    /// <summary>조준선이 나가는 원점(카메라)의 캐릭터 기준 오프셋입니다.
    ///
    /// 호스트는 방향(aimYaw/aimPitch)만으로는 조준선이 가리키는 지점을 재현할 수 없습니다.
    /// 견착 카메라는 어깨 너머로 비껴 있어서, 원점을 눈높이로 가정하면 두 시선이
    /// 평행해져 탄착이 일정하게 빗나갑니다.</summary>
    public Vector3 ViewOriginOffset { get; }

    public static PlayerInputSample Empty => new PlayerInputSample(
        Vector2.zero, 0f, 0f, false, false, false, false);
}

/// <summary>2000 송신을 담당하는 <see cref="IPlayerInputStream"/> 구현입니다.</summary>
public sealed class PlayerInputStream : IPlayerInputStream
{
    /// <summary>특정 입력 tick에 연결된 edge 이벤트 번호를 나타내는 상태입니다.</summary>
    private readonly struct EdgeAttachment
    {
        public EdgeAttachment(uint jumpEventIdentifier, uint fireEventIdentifier)
        {
            JumpEventIdentifier = jumpEventIdentifier;
            FireEventIdentifier = fireEventIdentifier;
        }

        /// <summary>해당 tick 명령에 연결된 점프 이벤트 번호를 나타내는 상태입니다.</summary>
        public uint JumpEventIdentifier { get; }
        /// <summary>해당 tick 명령에 연결된 발사 이벤트 번호를 나타내는 상태입니다.</summary>
        public uint FireEventIdentifier { get; }
    }

    /// <summary>게스트 명령의 생성부터 첫 송신 요청까지의 진단 상태를 나타내는 상태입니다.</summary>
    private struct CommandTraceState
    {
        public float CreatedAt;
        public float FirstSendRequestedAt;
        public bool HasFirstSendRequest;
        public uint DesiredTickBeforeClamp;
        public uint AssignedTickAfterClamp;
        public uint LastResolvedTickAtCreation;
        public uint EstimatedHostTickAtCreation;
        public GuestInputTickClampReason ClampReason;
    }

    /// <summary>게스트 tick 배정 시점의 확정 경계와 제한 이유를 나타내는 상태입니다.</summary>
    private readonly struct GuestTickAssignment
    {
        public GuestTickAssignment(
            uint desiredTick,
            uint assignedTick,
            uint lastResolvedTick,
            uint estimatedHostTick,
            GuestInputTickClampReason clampReason)
        {
            DesiredTick = desiredTick;
            AssignedTick = assignedTick;
            LastResolvedTick = lastResolvedTick;
            EstimatedHostTick = estimatedHostTick;
            ClampReason = clampReason;
        }

        public uint DesiredTick { get; }
        public uint AssignedTick { get; }
        public uint LastResolvedTick { get; }
        public uint EstimatedHostTick { get; }
        public GuestInputTickClampReason ClampReason { get; }
    }

    /// <summary>
    /// history에 남겨 두는 명령 수의 상한입니다.
    /// </summary>
    /// <remarks>
    /// 30Hz 송신 기준 약 2초입니다. 확정이 이보다 오래 돌아오지 않는다면 재전송으로
    /// 메울 수 있는 범위를 넘어선 것이고, 그때 필요한 것은 더 큰 버퍼가 아니라
    /// resync입니다. 상한이 없으면 호스트가 멈춘 동안 메모리가 계속 늡니다.
    /// </remarks>
    public const int MaximumHistory = 64;

    /// <summary>
    /// 마지막 확정 입력보다 게스트가 미리 기록할 수 있는 최대 tick 수입니다.
    /// </summary>
    /// <remarks>
    /// 60Hz에서 200ms입니다. 시계 응답 유실이나 호스트 프레임 지연으로 추정 tick이
    /// 계속 앞서더라도 호스트의 256칸 미래 입력 버퍼를 채우지 않게 합니다.
    /// </remarks>
    public const uint MaximumResolvedTickLead = 12;

    /// <summary>한 렌더 프레임에서 직전 held 입력으로 메울 수 있는 중간 tick 상한입니다.</summary>
    /// <remarks>
    /// 60Hz에서 3 tick은 50ms입니다. 일반적인 30~60 FPS 흔들림은 복구하되, 씬 로딩이나
    /// 긴 정체 뒤의 오래된 입력을 한 프레임에 대량 재실행하지 않도록 제한합니다.
    /// </remarks>
    public const uint MaximumBackfilledMissingTicks = 3;

    private readonly IUdpNetworkClient _udp;
    private readonly IHostAuthoritySession _session;
    private readonly Func<float> _clock;

    /// <summary>오래된 것이 앞에 오는 명령 history입니다.</summary>
    private readonly List<PlayerInputCommand> _history = new();

    /// <summary>batch를 만들 때 재사용하는 버퍼입니다. 매 30Hz마다 할당하지 않습니다.</summary>
    private readonly List<PlayerInputCommand> _batch =
        new(HostAuthorityProtocol.MaximumCommandsPerBatch);

    /// <summary>입력 tick별로 연결된 edge 진단 번호를 나타내는 상태입니다.</summary>
    private readonly Dictionary<uint, EdgeAttachment> _edgeAttachments = new();
    /// <summary>입력 tick별 생성·첫 송신 시각과 clamp 근거를 나타내는 상태입니다.</summary>
    private readonly Dictionary<uint, CommandTraceState> _commandTraceByTick = new();
    /// <summary>확정된 edge 연결 정보를 제거할 tick 목록을 나타내는 임시 버퍼입니다.</summary>
    private readonly List<uint> _edgeAttachmentRemoveScratch = new();
    /// <summary>최초 송신 상태 반영 뒤 진단 이벤트를 출력할 tick 목록을 나타내는 임시 버퍼입니다.</summary>
    private readonly List<uint> _firstSendTraceScratch =
        new(HostAuthorityProtocol.MaximumCommandsPerBatch);

    private float _nextSendAt;
    private float _lastPublishAt;
    private bool _hasPublishedAt;
    private uint _nextShotIdentifier = 1;
    /// <summary>다음에 발급할 edge 진단 이벤트 번호의 기준값을 나타내는 상태입니다.</summary>
    private uint _nextEdgeEventIdentifier;
    private Func<uint> _authorityTickSource;
    private object _authorityTickSourceOwner;
    private bool _pendingJumpPressed;
    private bool _pendingFirePressed;
    /// <summary>아직 명령에 연결되지 않은 점프 이벤트 번호를 나타내는 상태입니다.</summary>
    private uint _pendingJumpEventIdentifier;
    /// <summary>아직 명령에 연결되지 않은 발사 이벤트 번호를 나타내는 상태입니다.</summary>
    private uint _pendingFireEventIdentifier;

    /// <summary>
    /// 붙잡아 둔 발사 edge 가 생긴 그 순간에 조준 중이었는지입니다.
    /// </summary>
    /// <remarks>
    /// 발사는 한 프레임짜리 edge 라 다음 tick 까지 붙잡아 두는데, 조준은 held 값이라
    /// <b>명령을 만드는 시점에 다시 읽습니다</b>. 그래서 쏘자마자 우클릭을 놓으면 Fire 는
    /// 실렸는데 Aiming 이 빠진 명령이 만들어지고, 호스트는 "원거리 무기인데 조준 중이
    /// 아니다"라며 그 발사를 거절합니다.
    ///
    /// 쏜 사람은 로컬로 이미 그렸으니 멀쩡해 보이고, 남에게만 아무 일도 일어나지
    /// 않습니다 — 던지고 바로 조준을 푸는 수류탄에서 특히 자주 걸렸습니다.
    /// </remarks>
    private bool _pendingFireAiming;
    private PlayerInputSample _latestSample;
    private bool _hasLatestSample;
    private bool _hasRecordedTick;
    private bool _hasResolvedTick;
    private bool _disposed;
    /// <summary>송신 실패와 분리해 출력 제한에 사용할 edge 진단 예외 수를 나타내는 상태입니다.</summary>
    private int _edgeTraceFailureCount;

    public PlayerInputStream(
        IUdpNetworkClient udp,
        IHostAuthoritySession session,
        Func<float> clock = null)
    {
        _udp = udp ?? throw new ArgumentNullException(nameof(udp));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _clock = clock ?? (() => Time.unscaledTime);

        _session.WorldChanged += OnWorldChanged;
    }

    public int UnresolvedCount => _history.Count;
    public uint LastResolvedInputTick { get; private set; }
    public uint LastRecordedTick { get; private set; }
    public HostAuthorityDiagnostics Diagnostics => _session.Diagnostics;
    public event Action<PlayerInputCommand> CommandRecorded;
    public event Action<InputEdgeTrace> EdgeTraced;

    public IDisposable BindAuthorityTickSource(Func<uint> nextTick)
    {
        if (nextTick == null) throw new ArgumentNullException(nameof(nextTick));
        if (_disposed) throw new ObjectDisposedException(nameof(PlayerInputStream));

        object owner = new object();
        _authorityTickSourceOwner = owner;
        _authorityTickSource = nextTick;
        return new Subscription(() =>
        {
            // 씬 전환 중 새 Bridge가 먼저 바인딩한 경우, 늦게 파괴되는 이전 Bridge가
            // 새 provider까지 지우지 않도록 소유 토큰을 확인합니다.
            if (!ReferenceEquals(_authorityTickSourceOwner, owner)) return;
            _authorityTickSourceOwner = null;
            _authorityTickSource = null;
        });
    }

    public AuthorityInputPreparationResult PrepareAuthorityTick(uint inputTick)
    {
        if (_authorityTickSource == null)
            return new AuthorityInputPreparationResult(AuthorityInputPreparationStatus.NotBound);

        // 세션·소켓·최신 샘플이 모두 준비되어 입력 공급 규칙을 검사할 수 있는지를 나타내는 상태입니다.
        if (_disposed ||
            !_session.IsSimulating ||
            _session.SelfEntityIdentifier == 0 ||
            _udp.State != NetworkConnectionState.Connected ||
            !_hasLatestSample)
        {
            return new AuthorityInputPreparationResult(AuthorityInputPreparationStatus.NotReady);
        }

        // Runner가 곧 실행할 tick과 호출자가 준비하려는 tick이 같은지를 나타내는 검사입니다.
        if (_authorityTickSource() != inputTick)
            return new AuthorityInputPreparationResult(AuthorityInputPreparationStatus.TickMismatch);

        if (TryGetCommand(inputTick, out PlayerInputCommand existing))
        {
            _edgeAttachments.TryGetValue(inputTick, out EdgeAttachment existingEdges);
            return new AuthorityInputPreparationResult(
                AuthorityInputPreparationStatus.AlreadyPrepared,
                existing,
                existingEdges.JumpEventIdentifier,
                existingEdges.FireEventIdentifier);
        }

        // 이미 더 최신 tick을 만든 뒤에는 history 정렬을 깨뜨리지 않도록 과거 tick을 새로 만들지 않는 상태입니다.
        if (_hasRecordedTick && !SequenceComparison.IsNewer(inputTick, LastRecordedTick))
            return new AuthorityInputPreparationResult(AuthorityInputPreparationStatus.OutOfOrder);

        uint jumpEventIdentifier = _pendingJumpEventIdentifier;
        uint fireEventIdentifier = _pendingFireEventIdentifier;
        PlayerInputCommand command = BuildCommand(
            inputTick,
            _latestSample,
            includePressedEdges: true,
            viewTickOverride: inputTick);

        AddCommand(command);
        AttachPendingEdges(inputTick);
        ClearPendingEdges();
        TrimHistory();
        Diagnostics.UnresolvedCommands = _history.Count;

        return new AuthorityInputPreparationResult(
            AuthorityInputPreparationStatus.Prepared,
            command,
            jumpEventIdentifier,
            fireEventIdentifier);
    }

    public void CancelPendingEdges()
    {
        if (_pendingJumpEventIdentifier != 0)
        {
            EdgeTraced?.Invoke(new InputEdgeTrace(
                _pendingJumpEventIdentifier,
                InputEdgeKind.Jump,
                InputEdgeTraceStage.Cancelled));
        }

        if (_pendingFireEventIdentifier != 0)
        {
            EdgeTraced?.Invoke(new InputEdgeTrace(
                _pendingFireEventIdentifier,
                InputEdgeKind.Fire,
                InputEdgeTraceStage.Cancelled));
        }

        ClearPendingEdges();
    }

    public int Publish(in PlayerInputSample sample)
    {
        if (_disposed) return 0;

        // 시뮬레이션 밖이거나 내 Entity를 모르면 보낼 근거가 없습니다. 확인하지 않고
        // 보내면 파이프라인이 30Hz로 예외를 던져 로그가 그것만으로 가득 찹니다.
        if (!_session.IsSimulating || _session.SelfEntityIdentifier == 0) return 0;
        if (_udp.State != NetworkConnectionState.Connected) return 0;

        // Jump/Fire는 한 렌더 프레임만 true인 edge입니다. 같은 host tick의 명령이 이미
        // 기록돼 있으면 그 명령은 불변이라 고칠 수 없으므로, 다음 새 tick까지 붙잡아
        // 둡니다. 이동은 held 값이라 다음 프레임에도 다시 읽히지만 edge는 여기서 놓치면
        // 키를 다시 누를 때까지 영영 전달되지 않습니다.
        if (sample.JumpPressed)
            CaptureEdge(InputEdgeKind.Jump);

        // 발사 edge 를 붙잡을 때 그 순간의 조준 상태도 함께 붙잡습니다.
        if (sample.FirePressed)
        {
            bool hadPendingFire = _pendingFireEventIdentifier != 0;
            CaptureEdge(InputEdgeKind.Fire);
            if (!hadPendingFire)
                _pendingFireAiming = sample.IsAiming;
        }

        // 호스트 바인딩 상태에서는 Update가 명령을 확정하지 않는 상태입니다. 최신 샘플만 보관하고
        // Runner의 pre-tick 호출이 정확한 Simulation.NextTick 명령을 만들도록 합니다.
        int recordedCount = _authorityTickSource == null ? Record(sample) : 0;

        // 같은 tick이라 새 명령을 만들지 못했더라도 held 입력의 최신 상태는 보존합니다.
        // 다음 렌더 프레임에서 tick이 여러 칸 진행되면 이 값으로 중간 tick을 채웁니다.
        _latestSample = sample;
        _hasLatestSample = true;

        float now = _clock();
        float lastFrameDelta = _hasPublishedAt ? Mathf.Max(0f, now - _lastPublishAt) : 0f;
        _lastPublishAt = now;
        _hasPublishedAt = true;
        if (InputPathTrace.Enabled)
            InputPathTrace.Tick("publishFrame", _session.World, _session.SelfEntityIdentifier,
                LastRecordedTick, "frame", detail: $"frameDeltaMs={lastFrameDelta * 1000f:F3}");
        bool hasNewJumpCommand =
            recordedCount > 0 &&
            TryGetCommand(LastRecordedTick, out PlayerInputCommand latestCommand) &&
            latestCommand.HasJump;

        // 실제 새 InputTick 명령에 Jump가 연결된 경우에만 정기 예약을 기다리지 않고 같은
        // 불변 batch를 한 번 먼저 보내는 과정입니다. 입력 샘플만 Jump인 같은 tick에서는
        // 명령이 아직 만들어지지 않았으므로 다음 유효 tick까지 edge를 보존합니다.
        if (hasNewJumpCommand) SendBatch("jumpImmediate");

        if (now + lastFrameDelta * 0.5f < _nextSendAt) return recordedCount;

        float interval = 1f / Mathf.Max((ushort)1, _session.InputSendHz);

        // 다음 목표는 "지금 + 주기"가 아니라 "직전 목표 + 주기"입니다. 프레임 경계에
        // 걸려 매번 조금씩 늦어지는 것이 누적되면 실제 송신율이 목표 아래로 내려갑니다.
        _nextSendAt += interval;

        // 씬 로딩처럼 오래 멈췄다 돌아오면 목표 시각이 한참 과거입니다. 그대로 두면
        // 밀린 횟수만큼 매 프레임 몰아 보내게 되므로 현재 기준으로 다시 잡습니다.
        if (_nextSendAt < now) _nextSendAt = now + interval;

        // 조기 송신과 정기 예약이 같은 Publish에 겹치면 같은 batch를 연속 두 번 보내지
        // 않는 과정입니다. 예약 시각 계산은 그대로 진행해 다음 정기 송신을 뒤로 밀지 않습니다.
        if (!hasNewJumpCommand) SendBatch("periodic");
        return recordedCount;
    }

    public IReadOnlyList<PlayerInputCommand> GetUnresolvedCommands() => _history;

    public bool TryGetCommand(uint inputTick, out PlayerInputCommand command)
    {
        for (int i = 0; i < _history.Count; i++)
        {
            if (_history[i].InputTick != inputTick) continue;
            command = _history[i];
            return true;
        }

        command = default;
        return false;
    }

    public void MarkResolved(uint lastResolvedInputTick)
    {
        if (_disposed) return;

        // 확정 tick은 뒤로 가지 않습니다. 늦게 도착한 오래된 스냅샷이 이미 지운
        // 명령을 되살리게 두면 history가 영영 줄지 않습니다.
        if (_hasResolvedTick &&
            !SequenceComparison.IsNewer(lastResolvedInputTick, LastResolvedInputTick))
            return;

        LastResolvedInputTick = lastResolvedInputTick;
        _hasResolvedTick = true;

        int removed = 0;
        while (removed < _history.Count &&
               !SequenceComparison.IsNewer(_history[removed].InputTick, lastResolvedInputTick))
            removed++;

        for (int index = 0; index < removed; index++)
        {
            uint resolvedTick = _history[index].InputTick;
            if (_commandTraceByTick.TryGetValue(
                    resolvedTick, out CommandTraceState commandTrace) &&
                !commandTrace.HasFirstSendRequest)
            {
                if (InputPathTrace.Enabled)
                    InputPathTrace.Tick("removedBeforeSend", _session.World,
                        _session.SelfEntityIdentifier, resolvedTick,
                        $"hostResolvedThrough={lastResolvedInputTick}");

                if (_edgeAttachments.TryGetValue(resolvedTick, out EdgeAttachment attachment))
                {
                    if (attachment.JumpEventIdentifier != 0)
                        TraceAttachedEdge(attachment.JumpEventIdentifier, InputEdgeKind.Jump,
                            InputEdgeTraceStage.ResolvedBeforeFirstSend, resolvedTick);
                    if (attachment.FireEventIdentifier != 0)
                        TraceAttachedEdge(attachment.FireEventIdentifier, InputEdgeKind.Fire,
                            InputEdgeTraceStage.ResolvedBeforeFirstSend, resolvedTick);
                }
            }

            _commandTraceByTick.Remove(resolvedTick);
        }

        if (removed > 0) _history.RemoveRange(0, removed);
        RemoveEdgeAttachmentsAtOrBefore(lastResolvedInputTick);

        Diagnostics.UnresolvedCommands = _history.Count;
    }

    public void Reset()
    {
        _history.Clear();
        LastResolvedInputTick = 0;
        LastRecordedTick = 0;
        _hasResolvedTick = false;
        _nextSendAt = 0f;
        _lastPublishAt = 0f;
        _hasPublishedAt = false;
        ClearPendingEdges();
        _edgeAttachments.Clear();
        _edgeAttachmentRemoveScratch.Clear();
        _firstSendTraceScratch.Clear();
        _commandTraceByTick.Clear();
        _edgeTraceFailureCount = 0;
        _latestSample = default;
        _hasLatestSample = false;
        _hasRecordedTick = false;

        // shotId는 <b>비우지 않습니다.</b> actor별로 단조 증가해야 하며, 새 월드에서
        // 1부터 다시 시작하면 이전 월드의 늦은 확정 결과와 번호가 겹칩니다.
        Diagnostics.UnresolvedCommands = 0;
    }

    public uint NextShotIdentifier()
    {
        uint identifier = _nextShotIdentifier++;

        // 0은 "발사가 아님"을 뜻하므로 건너뜁니다.
        if (_nextShotIdentifier == 0) _nextShotIdentifier = 1;
        return identifier;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _session.WorldChanged -= OnWorldChanged;
        _history.Clear();
        _edgeAttachments.Clear();
        _edgeAttachmentRemoveScratch.Clear();
        _firstSendTraceScratch.Clear();
        _commandTraceByTick.Clear();
        _authorityTickSourceOwner = null;
        _authorityTickSource = null;
    }

    // ------------------------------------------------------------------ 기록

    private int Record(in PlayerInputSample sample)
    {
        // 호스트는 같은 프로세스의 Runner가 곧 실행할 tick을 정확히 압니다. 게스트만
        // 네트워크 편도 지연을 고려한 선행 tick을 사용합니다.
        uint tick;
        GuestTickAssignment? tickAssignment = null;
        if (_authorityTickSource != null)
        {
            tick = _authorityTickSource();
        }
        else
        {
            GuestTickAssignment guestAssignment =
                ConstrainGuestTick(_session.NextInputTick);
            tick = guestAssignment.AssignedTick;
            tickAssignment = guestAssignment;
        }

        // 같은 tick으로 두 번 들어오면 먼저 기록한 것을 남깁니다. 렌더 FPS가 송신
        // 주기보다 높으면 흔히 일어나는 일이고, 나중 값으로 덮으면 "같은 tick의 명령은
        // 불변"이라는 계약이 깨집니다 — 이미 보낸 batch와 다음 batch의 같은 tick이
        // 서로 다른 내용을 담게 됩니다.
        if (_hasRecordedTick && LastRecordedTick == tick) return 0;

        // tick 추정이 뒤로 갔다면(시계 재보정 직후) 기록하지 않습니다. 순서가 뒤집힌
        // history는 확정 tick으로 잘라 내는 규칙을 무너뜨립니다.
        if (_hasRecordedTick && !SequenceComparison.IsNewer(tick, LastRecordedTick))
            return 0;

        int recordedCount = 0;
        if (_hasRecordedTick && _hasLatestSample)
        {
            // 호스트가 fallback으로 내가 마지막으로 만든 명령보다 앞선 tick까지 이미
            // 확정했을 수 있습니다. 그 구간을 뒤늦게 만들고 로컬에서 다시 실행하면 확정
            // 상태 위에 같은 시간을 두 번 예측하므로, 생성·확정 중 더 최신인 경계 뒤부터
            // 채웁니다.
            uint backfillBaseline = LastRecordedTick;
            if (_hasResolvedTick &&
                SequenceComparison.IsNewer(LastResolvedInputTick, backfillBaseline))
            {
                backfillBaseline = LastResolvedInputTick;
            }

            // 권위 tick provider나 시계가 이미 확정된 tick을 가리키면 새 명령으로 만들지
            // 않습니다. pending edge는 그대로 남아 다음 유효 tick에서 기록됩니다.
            if (!SequenceComparison.IsNewer(tick, backfillBaseline)) return 0;

            uint distance = unchecked(tick - backfillBaseline);
            uint missingTicks = distance - 1u;

            // 공백 크기와 무관하게 앞쪽 최대 3 tick은 직전 held 입력으로 복구합니다.
            // 이전 구현은 4 tick 이상 비면 backfill을 하나도 만들지 않아, 프레임이 크게
            // 밀릴수록 이동 시간이 통째로 사라졌습니다. 상한은 유지해 긴 정체 뒤 과거
            // 입력을 한 프레임에 대량 재생하지 않되, 복구 가능한 3 tick은 항상 보장합니다.
            uint backfilledTicks = Math.Min(missingTicks, MaximumBackfilledMissingTicks);
            if (backfilledTicks > 0u)
            {
                uint backfillTick = unchecked(backfillBaseline + 1u);
                for (uint i = 0; i < backfilledTicks; i++)
                {
                    AddCommand(
                        BuildCommand(backfillTick, _latestSample, includePressedEdges: false),
                        new GuestTickAssignment(
                            backfillTick,
                            backfillTick,
                            _hasResolvedTick ? LastResolvedInputTick : _session.StartHostTick,
                            _session.EstimatedHostTick,
                            GuestInputTickClampReason.Backfill));
                    recordedCount++;
                    backfillTick = unchecked(backfillTick + 1u);
                }
            }
        }

        AddCommand(BuildCommand(tick, sample, includePressedEdges: true), tickAssignment);
        recordedCount++;

        // edge는 현재 프레임의 목표 tick에 실제로 기록된 뒤에만 비웁니다. 중간 tick에는
        // 넣지 않으므로 Jump/Fire가 렌더 지연 횟수만큼 반복되지 않습니다.
        AttachPendingEdges(tick);
        ClearPendingEdges();
        TrimHistory();

        Diagnostics.UnresolvedCommands = _history.Count;
        return recordedCount;
    }

    private PlayerInputCommand BuildCommand(
        uint tick,
        in PlayerInputSample sample,
        bool includePressedEdges,
        uint? viewTickOverride = null)
    {

        Vector2 move = Vector2.ClampMagnitude(sample.WorldMove, 1f);

        HeldInputButtons held = HeldInputButtons.None;
        if (sample.IsSprinting) held |= HeldInputButtons.Sprint;
        if (sample.IsInteractHeld) held |= HeldInputButtons.InteractHold;
        // 붙잡아 둔 발사를 함께 보내는 명령이면, 그 순간 조준 중이었다는 사실이 지금
        // 조준 중인지보다 우선합니다.
        if (sample.IsAiming ||
            (includePressedEdges && _pendingFirePressed && _pendingFireAiming))
            held |= HeldInputButtons.Aiming;

        PressedInputButtons pressed = PressedInputButtons.None;
        if (includePressedEdges && _pendingJumpPressed) pressed |= PressedInputButtons.Jump;
        if (includePressedEdges && _pendingFirePressed) pressed |= PressedInputButtons.Fire;

        // shotId는 Fire edge일 때만 발급합니다. 그 외에 0이 아닌 값을 실으면 호스트가
        // 같은 발사를 두 번 처리할 수 있습니다.
        uint shotIdentifier = includePressedEdges && _pendingFirePressed
            ? NextShotIdentifier()
            : 0u;

        return new PlayerInputCommand(
            tick,
            HostAuthorityProtocol.EncodeMoveAxis(move.x),
            HostAuthorityProtocol.EncodeMoveAxis(move.y),
            HostAuthorityProtocol.EncodeAimYaw(sample.AimYawDegrees),
            HostAuthorityProtocol.EncodeAimPitch(sample.AimPitchDegrees),
            held,
            pressed,
            shotIdentifier,

            // viewTick은 "발사 순간 원격 대상을 어느 시간축으로 보고 있었는가"입니다.
            // 지연 보상이 꺼져 있는 지금은 진단값이며, 추정 tick을 그대로 적습니다.
            viewTickOverride ?? _session.EstimatedHostTick,
            sample.EquippedObjectEntityIdentifier,
            sample.EquipmentRevision,
            HostAuthorityProtocol.EncodeViewOrigin(sample.ViewOriginOffset.x),
            HostAuthorityProtocol.EncodeViewOrigin(sample.ViewOriginOffset.y),
            HostAuthorityProtocol.EncodeViewOrigin(sample.ViewOriginOffset.z));
    }

    private void AddCommand(
        in PlayerInputCommand command,
        GuestTickAssignment? tickAssignment = null)
    {
        _history.Add(command);
        LastRecordedTick = command.InputTick;
        _hasRecordedTick = true;

        if (tickAssignment.HasValue)
        {
            GuestTickAssignment assignment = tickAssignment.Value;
            float createdAt = _clock();
            if (InputPathTrace.Enabled)
            {
                float periodicDueInMs = Math.Max(0f, _nextSendAt - createdAt) * 1000f;
                InputPathTrace.Tick("created", _session.World, _session.SelfEntityIdentifier,
                    command.InputTick, assignment.ClampReason.ToString(), detail:
                        FormattableString.Invariant(
                            $"periodicDueInMs={periodicDueInMs:F3};periodicAlreadyDue={(_nextSendAt <= createdAt ? 1 : 0)};jumpEdge={(command.HasJump ? 1 : 0)}"));
            }
            _commandTraceByTick[command.InputTick] = new CommandTraceState
            {
                CreatedAt = createdAt,
                FirstSendRequestedAt = -1f,
                HasFirstSendRequest = false,
                DesiredTickBeforeClamp = assignment.DesiredTick,
                AssignedTickAfterClamp = assignment.AssignedTick,
                LastResolvedTickAtCreation = assignment.LastResolvedTick,
                EstimatedHostTickAtCreation = assignment.EstimatedHostTick,
                ClampReason = assignment.ClampReason,
            };
        }

        CommandRecorded?.Invoke(command);
    }

    private void CaptureEdge(InputEdgeKind kind)
    {
        uint eventIdentifier = NextEdgeEventIdentifier();
        EdgeTraced?.Invoke(new InputEdgeTrace(
            eventIdentifier,
            kind,
            InputEdgeTraceStage.Captured));

        uint pendingEventIdentifier = kind == InputEdgeKind.Jump
            ? _pendingJumpEventIdentifier
            : _pendingFireEventIdentifier;

        // 같은 종류의 edge가 소비 전에 이미 대기 중인지를 나타내는 상태입니다.
        // 현재 정책은 연타를 나중에 모두 실행하지 않고 최초 이벤트 하나로 합치는 방식입니다.
        if (pendingEventIdentifier != 0)
        {
            EdgeTraced?.Invoke(new InputEdgeTrace(
                eventIdentifier,
                kind,
                InputEdgeTraceStage.Coalesced,
                relatedEventIdentifier: pendingEventIdentifier));
            return;
        }

        if (kind == InputEdgeKind.Jump)
        {
            _pendingJumpPressed = true;
            _pendingJumpEventIdentifier = eventIdentifier;
            return;
        }

        _pendingFirePressed = true;
        _pendingFireEventIdentifier = eventIdentifier;
    }

    private void AttachPendingEdges(uint inputTick)
    {
        uint jumpEventIdentifier = _pendingJumpEventIdentifier;
        uint fireEventIdentifier = _pendingFireEventIdentifier;
        if (jumpEventIdentifier == 0 && fireEventIdentifier == 0) return;

        _edgeAttachments[inputTick] = new EdgeAttachment(
            jumpEventIdentifier,
            fireEventIdentifier);

        if (jumpEventIdentifier != 0)
        {
            TraceAttachedEdge(
                jumpEventIdentifier,
                InputEdgeKind.Jump,
                InputEdgeTraceStage.Attached,
                inputTick);
        }

        if (fireEventIdentifier != 0)
        {
            TraceAttachedEdge(
                fireEventIdentifier,
                InputEdgeKind.Fire,
                InputEdgeTraceStage.Attached,
                inputTick);
        }
    }

    private void TraceAttachedEdge(
        uint eventIdentifier,
        InputEdgeKind kind,
        InputEdgeTraceStage stage,
        uint inputTick)
    {
        TryGetCommand(inputTick, out PlayerInputCommand command);
        bool hasCommandTrace = _commandTraceByTick.TryGetValue(
            inputTick, out CommandTraceState commandTrace);

        EdgeTraced?.Invoke(new InputEdgeTrace(
            eventIdentifier,
            kind,
            stage,
            inputTick: inputTick,
            pressedButtons: command.PressedButtons,
            commandCreatedAt: hasCommandTrace ? commandTrace.CreatedAt : -1f,
            firstSendRequestedAt: hasCommandTrace && commandTrace.HasFirstSendRequest
                ? commandTrace.FirstSendRequestedAt
                : -1f,
            desiredTickBeforeClamp: commandTrace.DesiredTickBeforeClamp,
            assignedTickAfterClamp: commandTrace.AssignedTickAfterClamp,
            lastResolvedTickAtCreation: commandTrace.LastResolvedTickAtCreation,
            estimatedHostTickAtCreation: commandTrace.EstimatedHostTickAtCreation,
            clampReason: commandTrace.ClampReason));
    }

    private void ClearPendingEdges()
    {
        _pendingJumpPressed = false;
        _pendingFirePressed = false;
        _pendingFireAiming = false;
        _pendingJumpEventIdentifier = 0;
        _pendingFireEventIdentifier = 0;
    }

    private void TrimHistory()
    {
        if (_history.Count <= MaximumHistory) return;

        int removeCount = _history.Count - MaximumHistory;
        for (int i = 0; i < removeCount; i++)
        {
            uint removedTick = _history[i].InputTick;
            if (InputPathTrace.Enabled &&
                _commandTraceByTick.TryGetValue(removedTick, out CommandTraceState trace) &&
                !trace.HasFirstSendRequest)
                InputPathTrace.Tick("historyTrimmedBeforeSend", _session.World,
                    _session.SelfEntityIdentifier, removedTick);
            _edgeAttachments.Remove(removedTick);
            _commandTraceByTick.Remove(removedTick);
        }

        _history.RemoveRange(0, removeCount);
        Diagnostics.InputHistoryOverflows++;
    }

    private void RemoveEdgeAttachmentsAtOrBefore(uint inputTick)
    {
        _edgeAttachmentRemoveScratch.Clear();
        foreach (KeyValuePair<uint, EdgeAttachment> pair in _edgeAttachments)
        {
            if (!SequenceComparison.IsNewer(pair.Key, inputTick))
                _edgeAttachmentRemoveScratch.Add(pair.Key);
        }

        for (int i = 0; i < _edgeAttachmentRemoveScratch.Count; i++)
            _edgeAttachments.Remove(_edgeAttachmentRemoveScratch[i]);
        _edgeAttachmentRemoveScratch.Clear();
    }

    private uint NextEdgeEventIdentifier()
    {
        _nextEdgeEventIdentifier = unchecked(_nextEdgeEventIdentifier + 1u);
        if (_nextEdgeEventIdentifier == 0)
            _nextEdgeEventIdentifier = 1;
        return _nextEdgeEventIdentifier;
    }

    private GuestTickAssignment ConstrainGuestTick(uint desiredTick)
    {
        // 첫 2003 확정이 오기 전에도 시작 tick을 임시 기준선으로 씁니다. 이전에는 이
        // 구간만 상한이 없어서 호스트 스냅샷이 거절되거나 에디터가 버벅이면 게스트의
        // 예측 이동이 계속 앞서 나갔고, 화면에서는 비호스트 캐릭터만 매우 빨라 보였습니다.
        uint baselineTick = _hasResolvedTick
            ? LastResolvedInputTick
            : _session.StartHostTick;
        uint firstUnresolvedTick = unchecked(baselineTick + 1u);
        uint maximumTick = unchecked(baselineTick + MaximumResolvedTickLead);
        uint constrained = desiredTick;
        GuestInputTickClampReason clampReason = GuestInputTickClampReason.None;

        if (!SequenceComparison.IsNewer(constrained, baselineTick))
        {
            constrained = firstUnresolvedTick;
            clampReason = GuestInputTickClampReason.NotNewerThanResolved;
        }
        else if (SequenceComparison.IsNewer(constrained, maximumTick))
        {
            constrained = maximumTick;
            clampReason = GuestInputTickClampReason.MaximumResolvedLead;
        }

        if (constrained != desiredTick)
            Diagnostics.InputTicksClamped++;
        return new GuestTickAssignment(
            desiredTick,
            constrained,
            baselineTick,
            _session.EstimatedHostTick,
            clampReason);
    }

    // ------------------------------------------------------------------ 송신

    /// <summary>
    /// 확정되지 않은 명령 중 <b>가장 최근 8개</b>를 싣습니다.
    /// </summary>
    /// <remarks>
    /// 오래된 쪽부터 싣지 않는 이유는 그것들이 이미 늦었기 때문입니다. 호스트는 목표
    /// tick이 지난 입력을 버리므로, 아직 쓸모가 남은 최근 것을 우선합니다.
    ///
    /// 이미 보낸 명령을 다시 싣는 것은 낭비가 아니라 유실 대비입니다. 호스트는 tick
    /// 하나당 한 명령만 처리하므로 중복이 추가 이동을 만들지 않습니다.
    /// </remarks>
    private void SendBatch(string sendReason)
    {
        if (_history.Count == 0) return;

        _batch.Clear();
        int start = Math.Max(0, _history.Count - HostAuthorityProtocol.MaximumCommandsPerBatch);
        for (int i = start; i < _history.Count; i++) _batch.Add(_history[i]);

        HostWorldContext world = _session.World;
        uint entityIdentifier = _session.SelfEntityIdentifier;
        uint firstInputTick = _batch[0].InputTick;
        uint lastInputTick = _batch[_batch.Count - 1].InputTick;
        int commandCount = _batch.Count;
        PlayerInputBatchRequest request = new PlayerInputBatchRequest(
            world, entityIdentifier, _batch.ToArray());
        // 외부 구독자를 호출하지 않고 메모리의 시도 시각만 확보하는 과정입니다.
        // 실제 SendAsync 호출이 성공적으로 시작된 뒤 이 값을 명령 진단 상태에 반영합니다.
        float firstSendRequestedAt = _clock();

        ValueTask send;
        try
        {
            InputPathTrace.Batch("sendQueued", 0, world, entityIdentifier, request.Commands, sendReason);
            // 실제 전송 API 호출이 시작됐음을 먼저 확보하는 과정입니다. 이 호출보다
            // 앞에서 상세 로그나 외부 구독자를 실행하면 진단 자체가 송신을 늦출 수 있습니다.
            send = _udp.SendAsync(request);
        }
        catch (Exception exception)
        {
            // SendAsync 호출 자체가 동기적으로 실패해 실제 요청 경계에 진입하지 못한
            // 상태입니다. 이 경우 명령을 FirstSendRequested로 표시하지 않습니다.
            RecordSendFailure(
                exception, "invoke", world, entityIdentifier,
                firstInputTick, lastInputTick, commandCount);
            return;
        }

        Diagnostics.InputBatchesSent++;
        Diagnostics.InputCommandsSent += commandCount;

        // 진단 구독자가 실패해도 비동기 송신 완료를 놓치지 않도록 관찰을 먼저 등록하는
        // 과정입니다. 이후 예외는 phase=invoke 송신 실패로 분류되지 않습니다.
        _ = ObserveSendAsync(
            send, world, entityIdentifier, firstInputTick, lastInputTick, commandCount);

        _firstSendTraceScratch.Clear();
        for (int index = 0; index < _batch.Count; index++)
        {
            uint inputTick = _batch[index].InputTick;
            if (MarkFirstSendRequested(inputTick, firstSendRequestedAt))
                _firstSendTraceScratch.Add(inputTick);
        }

        // 모든 명령의 메모리 상태를 먼저 반영한 뒤 외부 진단 이벤트를 출력하는 과정입니다.
        // 한 구독자의 예외가 같은 batch의 다른 명령을 미송신 상태로 남기지 않게 합니다.
        for (int index = 0; index < _firstSendTraceScratch.Count; index++)
            TraceFirstSendRequestedSafely(_firstSendTraceScratch[index]);

    }

    private bool MarkFirstSendRequested(uint inputTick, float requestedAt)
    {
        if (!_commandTraceByTick.TryGetValue(
                inputTick, out CommandTraceState commandTrace) ||
            commandTrace.HasFirstSendRequest)
        {
            return false;
        }

        // 재전송 batch에도 같은 명령이 반복해서 포함되므로 최초 한 번만 상태를 바꾸는
        // 과정입니다. 이 기준이 있어야 중복 재전송을 여러 번의 생성·송신으로 세지 않습니다.
        commandTrace.HasFirstSendRequest = true;
        commandTrace.FirstSendRequestedAt = requestedAt;
        _commandTraceByTick[inputTick] = commandTrace;
        return true;
    }

    private void TraceFirstSendRequestedSafely(uint inputTick)
    {
        if (!_edgeAttachments.TryGetValue(inputTick, out EdgeAttachment attachment))
            return;

        if (attachment.JumpEventIdentifier != 0)
        {
            TryTraceFirstSendRequested(
                attachment.JumpEventIdentifier,
                InputEdgeKind.Jump,
                inputTick);
        }

        if (attachment.FireEventIdentifier != 0)
        {
            TryTraceFirstSendRequested(
                attachment.FireEventIdentifier,
                InputEdgeKind.Fire,
                inputTick);
        }
    }

    private void TryTraceFirstSendRequested(
        uint eventIdentifier,
        InputEdgeKind kind,
        uint inputTick)
    {
        try
        {
            TraceAttachedEdge(
                eventIdentifier,
                kind,
                InputEdgeTraceStage.FirstSendRequested,
                inputTick);
        }
        catch (Exception exception)
        {
            _edgeTraceFailureCount++;

            // 진단 구독 실패를 실제 UDP 송신 실패와 분리해 처음 몇 번만 남기는 과정입니다.
            if (_edgeTraceFailureCount > 3) return;
            LogPrinter.LogWarning(
                $"[HostAuthority] 입력 edge 진단 실패: stage=FirstSendRequested " +
                $"eventId={eventIdentifier} kind={kind} inputTick={inputTick} " +
                $"error={exception.Message}");
        }
    }

    private async Task ObserveSendAsync(
        ValueTask send,
        HostWorldContext world,
        uint entityIdentifier,
        uint firstInputTick,
        uint lastInputTick,
        int commandCount)
    {
        try
        {
            await send;
        }
        catch (Exception exception)
        {
            // SendAsync 호출은 시작됐지만 비동기 완료가 실패한 상태입니다.
            RecordSendFailure(
                exception, "await", world, entityIdentifier,
                firstInputTick, lastInputTick, commandCount);
        }
    }

    private void RecordSendFailure(
        Exception exception,
        string phase,
        HostWorldContext world,
        uint entityIdentifier,
        uint firstInputTick,
        uint lastInputTick,
        int commandCount)
    {
        Diagnostics.InputSendFailures++;

        // 30Hz로 실패하면 로그가 도배되므로 처음 몇 번만 남기는 과정입니다.
        if (Diagnostics.InputSendFailures > 3) return;

        LogPrinter.LogWarning(
            $"[HostAuthority] 입력 batch 전송 실패: phase={phase} " +
            $"room={world.RoomIdentifier} world={world.WorldEpoch} " +
            $"authority={world.AuthorityEpoch} entity={entityIdentifier} " +
            $"firstTick={firstInputTick} lastTick={lastInputTick} count={commandCount} " +
            $"error={exception.Message}");
    }

    private void OnWorldChanged(HostWorldContext world) => Reset();
}
