using System.Collections.Generic;
using UnityEngine;

/// <summary>인게임 집과 이젤을 구성합니다. 실제 참가자 순서에 따라 소유권을 배정하고 온라인 캔버스를 연결합니다.</summary>
public static class DrawingSliceBootstrap
{
    private const bool EnableDoorLockDebugOverlay = false;
    private const float HiddenDebugConsoleY = -1000f;
    private static readonly string[] DirectionNames = { "East", "North", "West", "South" };

    /// <summary>드로잉 도구 수치입니다. 이젤을 세울 때와 EntityId 대기 뒤 재시도할 때
    /// 다시 필요하므로 EnsureBuilt에서 받은 값을 들고 있어야 합니다.</summary>
    private static DrawingConfig _drawingConfig;
    private static DrawingService _networkService;

    /// <remarks>집 링·스테이션 링·콘솔 위치는 <see cref="MapLayoutConfig"/>가 들고 있습니다.
    /// 예전에는 이 파일의 const와 직교좌표로 굳어 있어, 콘솔을 반경 8에서 10으로 옮기려면
    /// 사인/코사인을 손으로 계산해야 했습니다.</remarks>
    public static void EnsureBuilt(
        PrefabFactory prefabs,
        MapLayoutConfig layout,
        PhaseConfig phaseConfig = null,
        DrawingConfig drawingConfig = null,
        PromptConfig promptConfig = null,
        int? totalRounds = null,
        DrawingService networkService = null,
        bool installDoorLocks = true,
        DuelArenaConfig duelArenaConfig = null,
        WillowCreekLayout creekLayout = null)
    {
        _drawingConfig = drawingConfig;
        _networkService = networkService;

        // 재시도용으로 기억해 둡니다 — 아래 EntityId 대기에 걸리면 같은 인자로 다시 옵니다.
        _pendingPrefabs = prefabs;
        _pendingLayout = layout;
        _pendingPhaseConfig = phaseConfig;
        _pendingPromptConfig = promptConfig;
        _pendingDuelArenaConfig = duelArenaConfig;
        _pendingCreekLayout = creekLayout;
        _pendingInstallDoorLocks = installDoorLocks;
        _hasPendingArgs = true;

        if (!_buildPending)
        {
            _buildPending = true;
            _buildPendingSince = Time.unscaledTime;
        }

        // EntityId가 아직 없는 참가자가 있으면 <b>아무것도 짓지 않고 기다립니다</b>.
        //
        // MatchDirector.CreateFromRoom은 EntityId가 0인 사람을 명단에서 빼고, 그 명단으로
        // 만든 배치는 WorldLayoutPresenter에 그대로 고정됩니다. 즉 한 프레임 늦게 도착한
        // EntityId 하나 때문에 그 사람이 <b>매치 내내</b> 집도 이젤도 갖지 못합니다.
        // 지어 놓고 나중에 고치는 것보다 잠깐 기다리는 편이 훨씬 안전합니다 — 이미 세운
        // 마을을 다시 세우려면 캔버스에 그려진 그림까지 함께 버려야 합니다.
        if (!IsRosterReady(out string notReadyReason))
        {
            if (Time.unscaledTime - _buildPendingSince < EntityWaitTimeoutSeconds)
            {
                return;
            }

            // 영영 오지 않을 수도 있습니다. 그때는 마을이 아예 없는 것보다 한 명이
            // 빠진 마을이 낫습니다 — 다만 조용히 넘어가지는 않습니다.
            LogPrinter.LogError(
                $"[Match] EntityId를 {EntityWaitTimeoutSeconds:F0}초 기다렸지만 {notReadyReason} " +
                "그대로 마을을 세웁니다. 그 참가자는 집과 이젤을 갖지 못합니다.");
        }

        _buildPending = false;

        // 마을을 세우기 전에 명단을 확정해야 한다 — 집과 이젤이 명단 순서대로 배정된다.
        BindRoomParticipantsIfAvailable();

        // 씬을 다시 들어올 때 이전 매치의 그림 원장이 남아 있으면 안 됩니다 — ID가 계속
        // 커지고 사라진 그림의 기록이 점수 귀속에 섞입니다. 마을을 세우기 전에 비웁니다.
        if (!HasMainVillageHouse())
        {
            PaintingAuthorityService.Reset();

            // 배치도 함께 비웁니다. static이라 씬을 다시 들어와도 남는데, 이전
            // 매치의 주인 라벨이 그대로 붙은 마을이 다시 서게 됩니다.
            WorldLayoutPresenter.Reset();
        }

        // 씬을 다시 들어올 때 이전 매치의 그림 원장이 남아 있으면 안 됩니다 — ID가 계속
        // 커지고 사라진 그림의 기록이 점수 귀속에 섞입니다. 마을을 세우기 전에 비웁니다.
        if (!HasMainVillageHouse())
        {
            PaintingAuthorityService.Reset();
        }

        // 씬 시작과 동시에 타이머가 돌기 시작하도록 미리 접근해 생성하고, 기획이 조정하는
        // 값(페이즈 길이/라운드 수/주제 단어)을 주입한다. 설정이 null이면 기본값으로 돈다.
        PhaseController.Instance.Configure(
            phaseConfig, promptConfig, totalRounds, duelArenaConfig, creekLayout);

        // 마을을 세우기 전에 배치를 확정합니다. 실패하면 <b>아무것도 짓지 않습니다</b> —
        // 일부만 지으면 자리를 못 받은 참가자가 집 없이 시작하고, 그 상태가 화면상
        // 정상으로 보입니다.
        if (!EnsureWorldLayout(layout))
        {
            return;
        }

        if (!HasMainVillageHouse())
        {
            BuildVillage(prefabs, installDoorLocks);
        }

        if (!HasMatchPaintingEasel())
        {
            BuildPaintingRing(prefabs);
        }

        // PF_DayNightConsole에는 디버그 버튼뿐 아니라 하늘/조명/날씨가 의존하는
        // DayNightController도 들어 있다. 프리팹 생성을 없애지 말고, 활성 상태를 유지한 채
        // 플레이어에게 보이거나 상호작용되지 않도록 지면 훨씬 아래에 둔다.
        if (Object.FindFirstObjectByType<DayNightController>() == null)
        {
            Vector3 consolePosition = MapLayoutConfig.PositionOnRing(
                layout.DayNightConsoleRadius, layout.DayNightConsoleAngleDeg);
            Quaternion consoleRotation =
                Quaternion.LookRotation(-consolePosition.normalized, Vector3.up);
            consolePosition.y = HiddenDebugConsoleY;

            prefabs.Create(ePrefabId.DAY_NIGHT_CONSOLE, consolePosition, consoleRotation);
        }

        // 잠금장치 확인용 F9 오버레이는 출시 화면에 노출하지 않습니다. 구현은 개발 중
        // 다시 사용할 수 있도록 보존하고, 이 플래그를 켰을 때만 런타임에 생성합니다.
        if (EnableDoorLockDebugOverlay)
        {
            DoorLockDebugOverlay.Ensure();
        }

        // 예전에는 여기서 완성된 라이벌 그림을 집에 미리 걸었다. 지금은 이젤의 캔버스에
        // 색만 칠한다 — 이유는 FillRivalEaselsIfSolo 주석 참고. 밤에 훔칠 대상은 낮이
        // 끝날 때 PhaseController.EnsureParticipantPaintings 가 이젤마다 하나씩 만든다.
        //
        // 1라운드 낮은 페이즈 전환 없이 시작하므로 SyncStationEasels 가 아직 돌지 않는다.
        // 여기서 한 번 불러 준다.
        FillRivalEaselsIfSolo();
    }

    /// <summary>
    /// 솔로 테스트에서 라이벌 이젤을 각기 다른 색으로 채웁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>테스트 픽스처입니다.</b> 방에 들어와 있으면 라이벌은 실제 사람이고 자기 그림을
    /// 직접 그리므로 아무것도 하지 않습니다 — <c>InstallDoorLock</c>과 같은 성격입니다.
    /// </para>
    /// <para>
    /// 예전 픽스처는 <b>완성된 그림을 집에 미리 걸었습니다</b>. 그래서 낮이 시작하자마자
    /// 집집마다 그림이 있었고, 실내 전시로 바뀌자 "아직 아무도 안 그렸는데 그림이 있는"
    /// 상태로 드러났습니다. 이번에는 <b>이젤의 캔버스에 붓질을 넣습니다</b> — 그러면 낮이
    /// 끝날 때 평소 경로(<c>EnsureParticipantPaintings</c> → 집으로 이동)가 그 색을 그대로
    /// 실어 나르므로, 게임 흐름에 예외를 만들지 않고도 집을 색으로 구분할 수 있습니다.
    /// </para>
    /// <para>
    /// 이미 무언가 그려져 있으면 건드리지 않습니다. 사람이 라이벌 이젤에 사보타주를 한
    /// 경우를 덮어써서는 안 됩니다.
    /// </para>
    /// </remarks>
    public static void FillRivalEaselsIfSolo()
    {
        if (MatchIdentity.IsNetworked) return;

        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance.Match.Participants;

        foreach (PaintingEasel easel in
            Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel == null || !easel.ParticipatesInMatch || easel.IsOwnedByPlayer)
                continue;

            PaintingSurface surface = easel.GetComponentInChildren<PaintingSurface>(true);
            if (surface == null || surface.Strokes.Count > 0) continue;

            surface.ApplyStrokes(
                BuildTestStrokes(easel.OwnerLabel, ColorIndexFor(participants, easel.OwnerLabel)));
        }
    }

    /// <summary>명단에서 몇 번째 사람인지로 색을 고릅니다. 같은 사람은 늘 같은 색입니다.</summary>
    private static int ColorIndexFor(
        IReadOnlyList<MatchParticipant> participants, string ownerLabel)
    {
        for (int i = 0; i < participants.Count; i++)
        {
            if (participants[i].Label == ownerLabel) return i;
        }

        return 0;
    }

    /// <summary>캔버스를 가로지르는 굵은 줄 셋입니다. 칠한 면적이 있어야 임시 자동 채점
    /// (<c>PaintingSurface.CoverageRatio</c>)도 0이 아닙니다.</summary>
    private static IEnumerable<PaintStroke> BuildTestStrokes(string ownerLabel, int colorIndex)
    {
        const int RowCount = 3;
        const int PointCount = 9;

        for (int row = 0; row < RowCount; row++)
        {
            PaintStroke stroke = new PaintStroke
            {
                OwnerLabel = ownerLabel,
                Brush = eBrushType.Normal,
                ColorIndex = colorIndex,
                Width = 0.12f,
                RandomSeed = ownerLabel.GetHashCode() + row,
            };

            float y = 0.3f + row * 0.2f;
            for (int i = 0; i < PointCount; i++)
            {
                stroke.Points.Add(new Vector2(0.15f + i * 0.0875f, y));
            }

            yield return stroke;
        }
    }

    /// <summary>EntityId가 늦게 오는 참가자를 이만큼 기다립니다.</summary>
    private const float EntityWaitTimeoutSeconds = 5f;

    private static bool _buildPending;
    private static float _buildPendingSince;
    private static bool _hasPendingArgs;
    private static PrefabFactory _pendingPrefabs;
    private static MapLayoutConfig _pendingLayout;
    private static PhaseConfig _pendingPhaseConfig;
    private static PromptConfig _pendingPromptConfig;
    private static DuelArenaConfig _pendingDuelArenaConfig;
    private static WillowCreekLayout _pendingCreekLayout;
    private static bool _pendingInstallDoorLocks;

    /// <summary>
    /// EntityId를 기다리느라 미뤄 둔 마을 세우기를 다시 시도합니다. 프레임마다 불러도
    /// 됩니다 — 기다리는 중이 아니면 곧바로 돌아옵니다.
    /// </summary>
    public static void RetryPendingBuild()
    {
        if (!_buildPending || !_hasPendingArgs) return;

        EnsureBuilt(
            _pendingPrefabs,
            _pendingLayout,
            _pendingPhaseConfig,
            _drawingConfig,
            _pendingPromptConfig,
            networkService: _networkService,
            installDoorLocks: _pendingInstallDoorLocks,
            duelArenaConfig: _pendingDuelArenaConfig,
            creekLayout: _pendingCreekLayout);
    }

    /// <summary>
    /// 방 명단의 모두가 EntityId를 받았습니까. 방이 없으면(오프라인·샌드박스) 항상 참입니다.
    /// </summary>
    private static bool IsRosterReady(out string reason)
    {
        reason = null;

        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        RoomSnapshot room = services?.Room?.Current;
        if (room == null || room.Players.Count == 0) return true;

        for (int i = 0; i < room.Players.Count; i++)
        {
            if (room.Players[i].EntityIdentifier != 0) continue;

            reason = $"PlayerId {room.Players[i].Id}에게 아직 EntityId가 없습니다.";
            return false;
        }

        return true;
    }

    /// <summary>
    /// 방에 들어와 있으면 그 참가자로 매치 명단을 만듭니다. 방이 없으면(싱글/샌드박스)
    /// 아무것도 하지 않고 기존 기본 명단을 그대로 둡니다.
    /// </summary>
    /// <remarks>
    /// 집과 이젤 수는 <c>MapLayoutConfig.HouseAnglesDeg</c>가 정하므로, 방 인원이 그보다
    /// 많으면 뒷사람은 자기 집을 갖지 못합니다. 조용히 넘어가면 "왜 내 집이 없지"로
    /// 나타나므로 경고를 남깁니다.
    /// </remarks>
    private static void BindRoomParticipantsIfAvailable()
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        RoomSnapshot room = services?.Room?.Current;
        if (services == null || room == null || room.Players.Count == 0) return;

        MatchDirector match = MatchDirector.CreateFromRoom(room, services.UserSession);
        PhaseController.Instance.BindMatch(match);

        if (match.LocalParticipant == null)
        {
            LogPrinter.LogWarning(
                "[Match] 방 명단에서 내 참가자를 찾지 못했습니다. EntityId가 아직 없을 수 있습니다.");
        }
    }

    /// <summary>
    /// 이번 매치의 배치를 확정해 <see cref="WorldLayoutPresenter"/>에 넣습니다.
    ///
    /// 지금은 호스트·게스트 구분 없이 로컬에서 같은 값을 계산합니다. 계산이 결정론적이라
    /// 전원이 같은 마을을 보지만, 이것은 v5 계약(호스트가 고르고 전송)이 아니라 그 자리를
    /// 채워 둔 것입니다. Role A의 Layout 패킷이 나오면 수신부가 같은 Presenter에 넣도록
    /// 바꾸면 되고, 아래 소비 코드는 그대로 둘 수 있습니다.
    /// </summary>
    private static bool EnsureWorldLayout(MapLayoutConfig layout)
    {
        if (WorldLayoutPresenter.IsApplied) return true;

        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance.Match.Participants;

        List<string> ownerLabels = new List<string>(participants.Count);
        for (int i = 0; i < participants.Count; i++) ownerLabels.Add(participants[i].Label);

        // 자리 배정도 명단 순서에 기대면 안 됩니다. 같은 사람이 클라이언트마다 다른 집을
        // 받으면 남의 집이 내 집으로 보입니다. 라벨에 든 EntityId로 정렬해 순서를 고정합니다.
        // (오프라인 라벨은 EntityId가 없어 0으로 묶이므로 원래 순서가 유지됩니다.)
        ownerLabels.Sort(CompareByEntityId);

        if (!WorldLayoutBuilder.TryBuild(
                layout, ownerLabels, revision: 1u, out WorldLayout built, out string error))
        {
            // 예전에는 경고만 남기고 있는 만큼만 지었습니다. 그러면 자리를 못 받은
            // 참가자가 집도 이젤도 없이 게임을 시작합니다.
            LogPrinter.LogError($"[Match] 마을 배치를 만들 수 없습니다 — {error}");
            return false;
        }

        if (!WorldLayoutPresenter.TryApply(
                built, WorldLayoutBuilder.ComputeMapHash(layout), out string applyError))
        {
            LogPrinter.LogError($"[Match] 마을 배치를 적용할 수 없습니다 — {applyError}");
            return false;
        }

        return true;
    }

    /// <summary>라벨에 든 EntityId로 비교합니다. 같은 참가자 집합이면 어느 클라이언트에서든
    /// 같은 순서가 나오므로, 같은 사람이 같은 집을 받습니다.</summary>
    private static int CompareByEntityId(string left, string right)
    {
        MatchIdentity.TryParseEntityId(left, out ushort leftId);
        MatchIdentity.TryParseEntityId(right, out ushort rightId);
        int byId = leftId.CompareTo(rightId);
        return byId != 0 ? byId : string.CompareOrdinal(left, right);
    }

    /// <summary>
    /// 집 배치 순서에 대응하는 프리팹. 인덱스 = 집 각도 순서(0/90/180/270도).
    ///
    /// <b>네 채 모두 Big 입니다(2026-09-09).</b> 전에는 Big/Small 을 번갈아 놓아 마을에
    /// 변화를 주었는데, Play Mode 에서 재어 보니 <b>Small 오두막은 실제로 들어갈 수
    /// 없었습니다.</b> 문 통과 폭이 캐릭터 지름 0.60m 에 대해 0.75~0.80m 뿐인데 그 자리에
    /// 바닥보다 0.25m 높은 문턱이 겹쳐, <c>CharacterController.stepOffset</c> 을 0.50 으로
    /// 올려도 경사 콜라이더를 대 줘도 넘지 못합니다. 집 안에 그림을 두고 밤에 남의 집에
    /// 들어가는 것이 게임 규칙이므로(<c>DoorLock</c>, ITM-009 / CHS-016) 못 들어가는 집이
    /// 절반이면 규칙이 성립하지 않습니다. Big 은 같은 검사에서 방 끝까지 걸어 들어가집니다.
    ///
    /// Small 을 되살리려면 <c>PF_CottageCabin_Small</c> 의 Body MeshCollider 를 끄고 벽·바닥을
    /// BoxCollider 로 다시 짜서 문 자리를 비워야 합니다. 프리팹과 실내 가구는 그대로 있으므로
    /// 충돌만 고치면 이 표를 되돌릴 수 있습니다.
    /// </summary>
    private static readonly ePrefabId[] CottageVariants =
    {
        ePrefabId.COTTAGE_CABIN_BIG,
        ePrefabId.COTTAGE_CABIN_BIG,
        ePrefabId.COTTAGE_CABIN_BIG,
        ePrefabId.COTTAGE_CABIN_BIG,
    };

    // The underground WillowVillage also has House components; those decorative
    // cabins must not suppress the main map's participant homes.
    private static bool HasMainVillageHouse()
    {
        foreach (House house in Object.FindObjectsByType<House>(FindObjectsSortMode.None))
        {
            for (int i = 0; i < DirectionNames.Length; i++)
                if (house.name == "Cottage_" + DirectionNames[i]) return true;
        }
        return false;
    }

    /// <summary>
    /// 자유 연습용 화판이 이미 있어도 정식 마을 화판 생성을 막지 않습니다.
    /// </summary>
    private static bool HasMatchPaintingEasel()
    {
        foreach (PaintingEasel easel in
            Object.FindObjectsByType<PaintingEasel>(FindObjectsSortMode.None))
        {
            if (easel != null && easel.ParticipatesInMatch) return true;
        }

        return false;
    }

    /// <summary>
    /// 확정된 배치대로 집을 세웁니다. 좌표·회전·주인을 여기서 다시 계산하지 않습니다 —
    /// 계산이 두 곳에 있으면 한쪽만 고쳐져 "내 집이 남의 집"이 됩니다.
    /// </summary>
    /// <remarks>
    /// 인덱스 0 = 동쪽(+X) = 플레이어 소유 — 그림 스테이션 0(+X)과 같은
    /// 방향으로 맞춰, "내 스테이션과 같은 방향의 집이 내 집" 규칙을 그대로 따른다.
    /// 나머지 3채는 MatchDirector 참가자 명단의 라이벌 3명에게 배정된다 — 점수 귀속이
    /// "밤이 끝난 시점 그림이 있던 집의 주인"이라, 집에 주인이 없으면 그 집에 있던 그림은
    /// 아무에게도 정산되지 않기 때문이다.
    /// </remarks>
    private static void BuildVillage(PrefabFactory prefabs, bool installDoorLocks)
    {
        WorldLayout layout = WorldLayoutPresenter.Current;

        for (int i = 0; i < layout.Count; i++)
        {
            HomeBinding binding = layout.Bindings[i];

            // 지금은 네 채 모두 같은 Big 이다. 크기를 섞으면 마을이 덜 단조롭지만,
            // Small 은 문으로 들어갈 수 없어서 뺐다 — 이유는 CottageVariants 주석 참고.
            ePrefabId cottageId = CottageVariants[i % CottageVariants.Length];
            GameObject cottage = prefabs.Create(
                cottageId, binding.HousePosition, binding.HouseRotation);
            cottage.name = "Cottage_" + DirectionNames[i % DirectionNames.Length];

            House house = cottage.GetComponent<House>();
            house.SetOwner(binding.OwnerLabel);

            if (installDoorLocks)
            {
                InstallDoorLock(cottage, binding.OwnerLabel, i);
            }
        }
    }

    /// <summary>
    /// 집 문에 잠금장치를 답니다 (ITM-009 / CHS-016 / CHS-017).
    ///
    /// <b>테스트 픽스처입니다.</b> 정식 규칙은 저녁 아이템 드래프트에서 자물쇠·도어락을
    /// 뽑은 사람이 직접 설치하는 것인데(ITM-001), 드래프트 경로가 아직 없어 밤에 상대할
    /// 잠금장치가 하나도 없습니다. 드래프트가 붙으면 이 픽스처도 함께 사라집니다.
    ///
    /// 로컬 플레이어 집은 잠그지 않습니다 — 자기 집에 드나들 때마다 해제를 시키면
    /// 검증하려는 것(남의 집 침입)이 아니라 자기 집 출입만 번거로워집니다.
    /// 라이벌 집은 자물쇠와 도어락을 번갈아 달아 두 난이도를 모두 눌러 볼 수 있게 합니다.
    /// </summary>
    private static void InstallDoorLock(GameObject cottage, string ownerLabel, int index)
    {
        if (string.IsNullOrEmpty(ownerLabel))
        {
            return;
        }

        DoorLock doorLock = cottage.GetComponentInChildren<DoorLock>();
        if (doorLock == null)
        {
            doorLock = CreateDoorLockAnchor(cottage);
        }

        if (ownerLabel == MatchDirector.LocalPlayerLabel)
        {
            doorLock.Configure(ownerLabel, eDoorLockKind.None);
            return;
        }

        doorLock.Configure(
            ownerLabel,
            index % 2 == 0 ? eDoorLockKind.Padlock : eDoorLockKind.Doorlock);
    }

    /// <summary>
    /// 잠금장치를 <b>문 위치</b>에 세웁니다.
    ///
    /// 오두막 루트에 붙이면 상호작용이 잡히지 않습니다. 문은 루트에서 약 1.9m 떨어져
    /// 있는데 <see cref="DoorLock.InteractionRange"/>가 2.5m라, 문 앞에 선 플레이어는
    /// 루트까지 3m 안팎이 되어 <c>CanInteract</c>에서 걸러집니다.
    ///
    /// 전용 앵커에 트리거 콜라이더를 함께 답니다. <c>PlayerInteractor</c>가
    /// <c>Physics.OverlapSphere</c> 뒤에 <c>GetComponentInParent</c>로 대상을 찾는데,
    /// 오두막의 콜라이더는 루트와 Body에만 있어서 앵커에 콜라이더가 없으면 아예
    /// 후보에 오르지 못합니다.
    /// </summary>
    private static DoorLock CreateDoorLockAnchor(GameObject cottage)
    {
        GameObject anchor = new GameObject("DoorLockAnchor");
        anchor.transform.SetParent(cottage.transform, false);

        // 문짝을 매단 경첩이 곧 문 위치입니다. 프리팹 구조가 바뀌어 경첩을 못 찾으면
        // 오두막 정면(로컬 -Z) 쪽으로 물러난 지점을 씁니다.
        HouseDoor hinge = cottage.GetComponentInChildren<HouseDoor>();
        anchor.transform.position = hinge != null
            ? hinge.transform.position
            : cottage.transform.TransformPoint(new Vector3(0f, 0f, -1.9f));

        SphereCollider zone = anchor.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = 1.2f;
        zone.center = new Vector3(0f, 1f, 0f);

        return anchor.AddComponent<DoorLock>();
    }

    private static void BuildPaintingRing(PrefabFactory prefabs)
    {
        // 스테이션은 집과 같은 자리에 선다 — "내 스테이션과 같은 방향의 집이 내 집"
        // 규칙이 성립하려면 어긋나면 안 되므로, 같은 Layout에서 두 pose를 함께 읽는다.
        WorldLayout layout = WorldLayoutPresenter.Current;


        for (int i = 0; i < layout.Count; i++)
        {
            HomeBinding binding = layout.Bindings[i];
            // 예전에는 내 캔버스만 스폰 바로 앞(0,0,1.6)에 두어 링에서 빼냈지만, 그러면
            // 시작하자마자 캔버스에 파묻히고 중앙이 꽉 찬다. 이제 넷 다 같은 링에 서고
            // 중앙(스폰 지점)은 비워 둔다 — 내 것은 깃발 색이 같은 방향의 집으로 찾는다.
            // 내 자리인지는 <b>라벨</b>로 본다. 예전에는 명단 인덱스와 배치 인덱스를
            // 비교했는데(i == LocalParticipantIndex), 그 둘은 순서가 다르다 — 배치는
            // EnsureWorldLayout 에서 라벨로 정렬되기 때문이다. 오프라인 라벨
            // ("Player", "Painter2"…)은 EntityId 가 없어 문자열 순서로 정렬되고, 그러면
            // "Painter2" < "Player" 라서 명단 0번인 로컬이 배치 3번으로 간다. 그 결과
            // 남의 이젤이 내 것으로 표시되고, 내가 그린 그림이 남의 집으로 갔으며,
            // 밤에는 내가 그리지도 않은 그림에 보강이 떴다.
            bool isOwned = MatchIdentity.IsLocal(binding.OwnerLabel);
            Vector3 position = binding.EaselPosition;

            // 캔버스 정면(로컬 +Z, CanvasPainter가 조준 레이를 받는 쪽)이 링 바깥을
            // 보도록 한다. 그리는 사람이 마을 안쪽이 아니라 바깥 풍경을 마주 보게 하려는
            // 것이다 — 이 게임에서 그리는 대상이 풍경이므로 캔버스가 그 풍경을 등지면 안 된다.
            //
            // 대가가 있다. CanvasPainter는 표면의 +forward 쪽에서 온 레이만 받으므로
            // (Plane.Raycast), 스폰 지점(중심)에서 곧장 다가온 플레이어는 캔버스 뒷면과
            // 마주친다. 그릴 수 있으려면 이젤을 돌아 링 바깥쪽에 서야 한다. 접근 자체는
            // PaintingEasel.CanInteract가 거리(2.5m)만 보므로 어느 쪽에서든 된다.
            Quaternion rotation = binding.EaselRotation;

            GameObject station = prefabs.Create(ePrefabId.PAINTING_STATION, position, rotation);
            station.name = "PaintingStation_" + (i + 1);

            PaintingEasel easel = station.GetComponent<PaintingEasel>();
            easel.Configure(binding.OwnerLabel, isOwnedByPlayer: isOwned);

            // 드로잉 도구 수치를 넘겨야 캔버스에 그리기 면(PaintingSurface)이 만들어진다.
            var painter = station.GetComponent<CanvasPainter>();
            painter.Configure(_drawingConfig);
            // 그림은 주인의 PlayerId 로 식별합니다(서버 TargetPlayerIdentifier). 명단에
            // 없는 자리는 잇지 않습니다 — 0을 넘기면 서버가 패킷을 통째로 거부합니다.
            //
            // 자리 순번(i)이 아니라 <b>자리의 주인 라벨</b>로 명단을 찾습니다. 이 반복문은
            // 참가자가 아니라 Layout의 자리를 돕니다 — 마을은 인원과 무관하게 Anchor 수만큼
            // 서고 주인 없는 자리도 있어서, 순번으로 명단을 인덱싱하면 어긋납니다.
            MatchParticipant owner = PhaseController.Instance.Match.FindByLabel(binding.OwnerLabel);
            if (_networkService != null && owner != null && owner.PlayerIdentifier != 0)
                painter.BindNetwork(_networkService, owner.PlayerIdentifier);
        }
    }

    /// <summary>라이벌 그림에 눈에 보이는 붓질을 몇 개 넣습니다. 실제 플레이어와 똑같이
    /// <see cref="PaintingSurface"/>의 스트로크 API를 거치므로, 이 그림도 벡터 원본을
    /// 가진 진짜 그림입니다 — 훔쳐서 아침 평가에 올려도 그대로 보입니다.</summary>
    private static void PaintTestStrokes(PaintingSurface surface, string ownerLabel, int colorIndex)
    {
        for (int stroke = 0; stroke < 3; stroke++)
        {
            surface.BeginStroke(
                ownerLabel, eBrushType.Normal, colorIndex, 0.05f,
                isEraser: false, isSabotage: false);

            float baseHeight = 0.28f + stroke * 0.22f;
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                float wobble = Mathf.Sin(t * 6f + stroke) * 0.08f;
                surface.AppendPoint(new Vector2(0.15f + t * 0.7f,
                    Mathf.Clamp01(baseHeight + wobble)));
            }

            surface.EndStroke();
        }
    }

    private static Color CanvasBaseColor()
    {
        return _drawingConfig != null
            ? _drawingConfig.CanvasBaseColor
            : new Color(0.96f, 0.93f, 0.85f);
    }

    private static GameObject AddBox(GameObject parent, string name, Material material,
        Vector3 position, Vector3 scale)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        Object.Destroy(box.GetComponent<Collider>());
        box.GetComponent<Renderer>().sharedMaterial = material;
        box.transform.SetParent(parent.transform, false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        return box;
    }

    private static Material RuntimeMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader);
        material.SetColor("_BaseColor", color);
        return material;
    }

}
