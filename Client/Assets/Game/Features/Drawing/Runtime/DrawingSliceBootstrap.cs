using System.Collections.Generic;
using UnityEngine;

/// <summary>인게임 집과 이젤을 구성합니다. 실제 참가자 순서에 따라 소유권을 배정하고 온라인 캔버스를 연결합니다.</summary>
public static class DrawingSliceBootstrap
{
    private static readonly string[] DirectionNames = { "East", "North", "West", "South" };

    /// <summary>드로잉 도구 수치입니다. EnsureRivalPaintings가 라운드마다 따로 불리므로
    /// (PhaseController가 낮 종료 시 호출) EnsureBuilt에서 받은 값을 들고 있어야 합니다.</summary>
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
        DrawingService networkService = null,
        bool installDoorLocks = true)
    {
        _drawingConfig = drawingConfig;
        _networkService = networkService;

        // 재시도용으로 기억해 둡니다 — 아래 EntityId 대기에 걸리면 같은 인자로 다시 옵니다.
        _pendingPrefabs = prefabs;
        _pendingLayout = layout;
        _pendingPhaseConfig = phaseConfig;
        _pendingPromptConfig = promptConfig;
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
            Debug.LogError(
                $"[Match] EntityId를 {EntityWaitTimeoutSeconds:F0}초 기다렸지만 {notReadyReason} " +
                "그대로 마을을 세웁니다. 그 참가자는 집과 이젤을 갖지 못합니다.");
        }

        _buildPending = false;

        // 마을을 세우기 전에 명단을 확정해야 한다 — 집과 이젤이 명단 순서대로 배정된다.
        BindRoomParticipantsIfAvailable();

        // 씬을 다시 들어올 때 이전 매치의 그림 원장이 남아 있으면 안 됩니다 — ID가 계속
        // 커지고 사라진 그림의 기록이 점수 귀속에 섞입니다. 마을을 세우기 전에 비웁니다.
        if (Object.FindFirstObjectByType<House>() == null)
        {
            PaintingAuthorityService.Reset();

            // 배치도 함께 비웁니다. static이라 씬을 다시 들어와도 남는데, 이전
            // 매치의 주인 라벨이 그대로 붙은 마을이 다시 서게 됩니다.
            WorldLayoutPresenter.Reset();
        }

        // 씬을 다시 들어올 때 이전 매치의 그림 원장이 남아 있으면 안 됩니다 — ID가 계속
        // 커지고 사라진 그림의 기록이 점수 귀속에 섞입니다. 마을을 세우기 전에 비웁니다.
        if (Object.FindFirstObjectByType<House>() == null)
        {
            PaintingAuthorityService.Reset();
        }

        // 씬 시작과 동시에 타이머가 돌기 시작하도록 미리 접근해 생성하고, 기획이 조정하는
        // 값(페이즈 길이/라운드 수/주제 단어)을 주입한다. 설정이 null이면 기본값으로 돈다.
        PhaseController.Instance.Configure(phaseConfig, promptConfig);

        // 마을을 세우기 전에 배치를 확정합니다. 실패하면 <b>아무것도 짓지 않습니다</b> —
        // 일부만 지으면 자리를 못 받은 참가자가 집 없이 시작하고, 그 상태가 화면상
        // 정상으로 보입니다.
        if (!EnsureWorldLayout(layout))
        {
            return;
        }

        if (Object.FindFirstObjectByType<House>() == null)
        {
            BuildVillage(prefabs, installDoorLocks);
        }

        if (Object.FindFirstObjectByType<PaintingEasel>() == null)
        {
            BuildPaintingRing(prefabs);
        }

        if (Object.FindFirstObjectByType<DayNightController>() == null)
        {
            Vector3 consolePosition = MapLayoutConfig.PositionOnRing(
                layout.DayNightConsoleRadius, layout.DayNightConsoleAngleDeg);
            prefabs.Create(ePrefabId.DAY_NIGHT_CONSOLE, consolePosition,
                Quaternion.LookRotation(-consolePosition.normalized, Vector3.up));
        }

        // 잠금장치는 문 옆 작은 앵커라 눈에 보이는 것이 없습니다. 확인용 오버레이를
        // 함께 세워 둡니다(기본은 꺼져 있고 F9로 켭니다).
        DoorLockDebugOverlay.Ensure();

        // 1라운드 밤에 훔칠 대상이 있어야 하므로 시작 시점에도 한 번 채운다.
        EnsureRivalPaintings();
    }

    /// <summary>인덱스 0 = 동쪽(+X) = 플레이어 소유 — 그림 스테이션 0(+X)과 같은
    /// 방향으로 맞춰, "내 스테이션과 같은 방향의 집이 내 집" 규칙을 그대로 따른다.
    /// 나머지 3채는 MatchDirector 참가자 명단의 라이벌 3명에게 배정된다 — 점수 귀속이
    /// "밤이 끝난 시점 그림이 있던 집의 주인"이라, 집에 주인이 없으면 그 집에 있던 그림은
    /// 아무에게도 정산되지 않기 때문이다.</summary>
    /// <summary>
    /// 방에 들어와 있으면 그 참가자로 매치 명단을 만듭니다. 방이 없으면(싱글/샌드박스)
    /// 아무것도 하지 않고 기존 기본 명단을 그대로 둡니다.
    /// </summary>
    /// <remarks>
    /// 집과 이젤 수는 <c>MapLayoutConfig.HouseAnglesDeg</c>가 정하므로, 방 인원이 그보다
    /// 많으면 뒷사람은 자기 집을 갖지 못합니다. 조용히 넘어가면 "왜 내 집이 없지"로
    /// 나타나므로 경고를 남깁니다.
    /// </remarks>
    /// <summary>EntityId가 늦게 오는 참가자를 이만큼 기다립니다.</summary>
    private const float EntityWaitTimeoutSeconds = 5f;

    private static bool _buildPending;
    private static float _buildPendingSince;
    private static bool _hasPendingArgs;
    private static PrefabFactory _pendingPrefabs;
    private static MapLayoutConfig _pendingLayout;
    private static PhaseConfig _pendingPhaseConfig;
    private static PromptConfig _pendingPromptConfig;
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
            _networkService,
            _pendingInstallDoorLocks);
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

    private static void BindRoomParticipantsIfAvailable()
    {
        AppServices services = GameInstance.Instance != null ? GameInstance.Instance.Services : null;
        RoomSnapshot room = services?.Room?.Current;
        if (services == null || room == null || room.Players.Count == 0) return;

        MatchDirector match = MatchDirector.CreateFromRoom(room, services.UserSession);
        PhaseController.Instance.BindMatch(match);

        if (match.LocalParticipant == null)
        {
            Debug.LogWarning(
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
            Debug.LogError($"[Match] 마을 배치를 만들 수 없습니다 — {error}");
            return false;
        }

        if (!WorldLayoutPresenter.TryApply(
                built, WorldLayoutBuilder.ComputeMapHash(layout), out string applyError))
        {
            Debug.LogError($"[Match] 마을 배치를 적용할 수 없습니다 — {applyError}");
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

    /// <summary>
    /// 확정된 배치대로 집을 세웁니다. 좌표·회전·주인을 여기서 다시 계산하지 않습니다 —
    /// 계산이 두 곳에 있으면 한쪽만 고쳐져 "내 집이 남의 집"이 됩니다.
    /// </summary>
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
    /// 잠금장치가 하나도 없습니다. <c>EnsureRivalPaintings</c>가 라이벌 그림을 대신
    /// 채워 주는 것과 같은 이유이며, 드래프트가 붙으면 함께 사라집니다.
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

    /// <summary>라이벌 3명의 집에 그림이 없으면 채웁니다. 아직 다른 플레이어가 없어 이들은
    /// 실제로 그림을 그리지 않으므로, 매 라운드 낮이 끝날 때 PhaseController가 이걸 호출해
    /// "라이벌들도 그렸다" 상태를 만들어 줍니다 — 이게 없으면 그림이 아침마다 폐기되는
    /// 규칙 때문에 2라운드부터 훔칠 대상이 하나도 없어집니다. 실제 멀티플레이가 붙으면
    /// 통째로 사라질 테스트 픽스처입니다.</summary>
    public static void EnsureRivalPaintings()
    {
        // 방에 들어와 있으면 나머지 참가자는 실제 사람이고 자기 그림을 직접 그립니다.
        // 그때도 이 픽스처가 돌면 아직 그리지 않은 사람의 집에 가짜 그림이 걸려,
        // 그 사람이 그린 진짜 그림과 두 장이 됩니다.
        if (MatchIdentity.IsNetworked) return;

        IReadOnlyList<MatchParticipant> participants =
            PhaseController.Instance.Match.Participants;
        Painting[] existing = Object.FindObjectsByType<Painting>(FindObjectsSortMode.None);

        for (int i = 0; i < participants.Count; i++)
        {
            MatchParticipant participant = participants[i];
            if (participant.IsLocalPlayer)
            {
                continue;
            }

            House house = House.FindByOwner(participant.Label);
            if (house == null || HasPaintingIn(existing, house))
            {
                continue;
            }

            Painting painting = BuildTestPainting(participant.Label, TestColorIndex(i - 1));
            house.ReceivePainting(painting);
        }
    }

    private static bool HasPaintingIn(Painting[] paintings, House house)
    {
        foreach (Painting painting in paintings)
        {
            if (painting != null && painting.CurrentHouse == house)
            {
                return true;
            }
        }

        return false;
    }

    private static void BuildPaintingRing(PrefabFactory prefabs)
    {
        // 스테이션은 집과 같은 자리에 선다 — "내 스테이션과 같은 방향의 집이 내 집"
        // 규칙이 성립하려면 어긋나면 안 되므로, 같은 Layout에서 두 pose를 함께 읽는다.
        WorldLayout layout = WorldLayoutPresenter.Current;

        // 싱글에서는 로컬 플레이어가 언제나 0번이었지만, 방에서는 사람마다 자기 자리가
        // 다르다. 명단에서 내가 몇 번째인지를 보고 그 방향을 내 것으로 잡는다.
        int localIndex = PhaseController.Instance.Match.LocalParticipantIndex;

        for (int i = 0; i < layout.Count; i++)
        {
            HomeBinding binding = layout.Bindings[i];
            // 예전에는 내 캔버스만 스폰 바로 앞(0,0,1.6)에 두어 링에서 빼냈지만, 그러면
            // 시작하자마자 캔버스에 파묻히고 중앙이 꽉 찬다. 이제 넷 다 같은 링에 서고
            // 중앙(스폰 지점)은 비워 둔다 — 내 것은 깃발 색이 같은 방향의 집으로 찾는다.
            bool isOwned = i == localIndex;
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

            // CanvasId는 <b>자리 번호가 아니라 주인의 행위자 ID</b>입니다. 자리 번호를 쓰면
            // 명단 순서가 클라이언트마다 달라질 때 같은 캔버스를 서로 다른 사람 것으로
            // 보게 되어, 내 그림만 보이고 남의 그림은 백지가 됩니다.
            //
            // 주인 없는 자리는 아무도 그리지 않으므로 붙이지 않습니다 — 0은 "없음"이라
            // 그대로 넘기면 모든 빈 이젤이 같은 캔버스를 공유하게 됩니다.
            uint actorId = PaintingActors.IdOf(binding.OwnerLabel);
            if (_networkService != null && actorId != PaintingActors.None)
            {
                painter.BindNetwork(_networkService, actorId, actorId);
            }
        }
    }

    private static Painting BuildTestPainting(string ownerLabel, int colorIndex)
    {
        GameObject rig = new GameObject("TempCanvasRig");

        GameObject frame = AddBox(rig, "CanvasFrame",
            RuntimeMaterial(new Color(0.62f, 0.47f, 0.30f)),
            new Vector3(0f, 0.62f, 0f), new Vector3(0.92f, 1.16f, 0.05f));
        GameObject canvas = AddBox(rig, "Canvas",
            RuntimeMaterial(CanvasBaseColor()),
            new Vector3(0f, 0.62f, 0.03f), new Vector3(0.82f, 1.06f, 0.02f));

        PaintingSurface surface = PaintingSurface.Ensure(canvas.transform, _drawingConfig);
        if (surface != null)
        {
            PaintTestStrokes(surface, ownerLabel, colorIndex);
        }

        Painting painting = Painting.CreateFromCanvas(frame.transform, canvas.transform, ownerLabel);
        Object.Destroy(rig);
        return painting;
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

    private static int TestColorIndex(int index)
    {
        int[] colorIndices = { 1, 5, 4 };
        return colorIndices[index % colorIndices.Length];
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
