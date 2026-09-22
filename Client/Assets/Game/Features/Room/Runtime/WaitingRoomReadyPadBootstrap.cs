using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>대기방 개울 숲에 Ready Pad를 한 번 생성하고 방 명령을 연결합니다.</summary>
public static class WaitingRoomReadyPadBootstrap
{
    private const string RootName = "WaitingRoomReadyPad";
    private const string StartRootName = "WaitingRoomStartPad";
    private const float ProbeHeight = 60f;
    private const float GroundOffset = .02f;
    private static readonly float[] CandidateRadii = { 15f, 17f, 13f };

    public static ReadyPad EnsureBuilt(
        PrefabFactory prefabs,
        GameObject forest,
        Transform localPlayer,
        IRoomService room,
        UserSessionManager session,
        TimeSpan requestTimeout,
        bool useAutomaticPlacement = true,
        Vector3 fixedLocalPosition = default,
        float fixedLocalYaw = 0f,
        bool snapFixedPositionToTerrain = true,
        Func<bool> requestGameStart = null,
        Func<Key, eKeyState> getKeyState = null,
        UI_InteractionPrompt promptUI = null)
    {
        bool isHost = room?.Current != null && session != null &&
            room.Current.HostPlayerId == session.PlayerId;
        string rootName = isHost ? StartRootName : RootName;
        ReadyPad existing = GameObject.Find(rootName)?.GetComponent<ReadyPad>();
        if (existing != null)
        {
            WaitingRoomWorldNavigator.AttachToReadyPad(existing);
            return existing;
        }
        if (prefabs == null || forest == null || localPlayer == null || room == null || session == null)
        {
            LogPrinter.LogWarning("[ReadyPad] 생성에 필요한 대기방 의존성이 없습니다.");
            return null;
        }
        if (isHost && (requestGameStart == null || getKeyState == null)) return null;

        // 방장이 바뀌어도 씬은 다시 로드되지 않습니다. 기존 게스트 ReadyPad를 그대로
        // 두면 새 방장은 준비 변경만 시도하고 게임 시작 요청을 보낼 수 없습니다.
        // 반대 역할의 발판이 있으면 새로 겹쳐 만들지 않고 현재 역할로 재설정합니다.
        string previousRootName = isHost ? RootName : StartRootName;
        ReadyPad roleChangedPad = GameObject.Find(previousRootName)?.GetComponent<ReadyPad>();
        if (roleChangedPad != null)
        {
            roleChangedPad.gameObject.name = rootName;
            ConfigureForRole(
                roleChangedPad,
                isHost,
                localPlayer,
                room,
                session,
                requestTimeout,
                requestGameStart,
                getKeyState,
                promptUI);
            Physics.SyncTransforms();
            return roleChangedPad;
        }

        TerrainCollider terrain = forest.GetComponentInChildren<TerrainCollider>(true);
        if (terrain == null)
        {
            LogPrinter.LogWarning("[ReadyPad] 개울 숲에서 TerrainCollider를 찾지 못했습니다.");
            return null;
        }

        Vector3 position;
        Quaternion rotation;
        if (!useAutomaticPlacement)
        {
            if (TryResolveFixedPlacement(
                    forest.transform,
                    terrain,
                    fixedLocalPosition,
                    snapFixedPositionToTerrain,
                    out position))
            {
                rotation = forest.transform.rotation * Quaternion.Euler(0f, fixedLocalYaw, 0f);
            }
            else
            {
                LogPrinter.LogWarning("[ReadyPad] 지정 위치를 Terrain에 맞출 수 없어 자동 배치로 전환합니다.");
                if (!TryFindPlacement(forest.transform, terrain, out position))
                {
                    LogPrinter.LogWarning("[ReadyPad] 개울 숲에서 발판을 놓을 평지를 찾지 못했습니다.");
                    return null;
                }

                rotation = GetAutomaticRotation(forest.transform, position);
            }
        }
        else
        {
            if (!TryFindPlacement(forest.transform, terrain, out position))
            {
                LogPrinter.LogWarning("[ReadyPad] 개울 숲에서 발판을 놓을 평지를 찾지 못했습니다.");
                return null;
            }

            rotation = GetAutomaticRotation(forest.transform, position);
        }

        GameObject instance = prefabs.Create(ePrefabId.READY_PAD, position, rotation, forest.transform);
        instance.name = rootName;
        // 프리팹 Variant는 TeleportPad 외형과 물리 영역만 소유합니다. 동작 컴포넌트는
        // 런타임에 붙여 스크립트 GUID 변경이 직렬화 에셋 참조를 깨뜨리지 않게 합니다.
        ReadyPad pad = instance.GetComponent<ReadyPad>();
        if (pad == null) pad = instance.AddComponent<ReadyPad>();

        ConfigureForRole(
            pad,
            isHost,
            localPlayer,
            room,
            session,
            requestTimeout,
            requestGameStart,
            getKeyState,
            promptUI);
        Physics.SyncTransforms();
        return pad;
    }

    private static void ConfigureForRole(
        ReadyPad pad,
        bool isHost,
        Transform localPlayer,
        IRoomService room,
        UserSessionManager session,
        TimeSpan requestTimeout,
        Func<bool> requestGameStart,
        Func<Key, eKeyState> getKeyState,
        UI_InteractionPrompt promptUI)
    {
        if (isHost)
        {
            pad.ConfigureStartPad(localPlayer, requestGameStart, getKeyState, promptUI);
        }
        else
        {
            pad.Configure(
                localPlayer,
                (ready, token) => room.SetReadyAsync(ready, requestTimeout, token),
                () => CanLocalPlayerSetReady(room.Current, session.PlayerId),
                IsLocalPlayerReady(room.Current, session.PlayerId));
        }

        WaitingRoomWorldNavigator.AttachToReadyPad(pad);
    }

    internal static bool TryResolveFixedPlacement(
        Transform forest,
        TerrainCollider terrain,
        Vector3 localPosition,
        bool snapToTerrain,
        out Vector3 position)
    {
        position = forest.TransformPoint(localPosition);
        if (!snapToTerrain) return true;

        Bounds bounds = terrain.bounds;
        Vector3 origin = new(position.x, bounds.max.y + ProbeHeight, position.z);
        float maxDistance = bounds.size.y + ProbeHeight * 2f;
        if (!terrain.Raycast(new Ray(origin, Vector3.down), out RaycastHit hit, maxDistance))
            return false;

        position = hit.point + forest.up * (GroundOffset + localPosition.y);
        return true;
    }

    internal static Quaternion GetAutomaticRotation(Transform forest, Vector3 position)
    {
        Vector3 towardCenter = forest.position - position;
        towardCenter.y = 0f;
        return towardCenter.sqrMagnitude > .01f
            ? Quaternion.LookRotation(towardCenter.normalized, Vector3.up)
            : forest.rotation;
    }

    private static bool CanLocalPlayerSetReady(RoomSnapshot snapshot, ulong localPlayerId) =>
        snapshot != null && snapshot.State == RoomState.Waiting &&
        snapshot.HostPlayerId != localPlayerId && Find(snapshot, localPlayerId) != null;

    private static bool IsLocalPlayerReady(RoomSnapshot snapshot, ulong localPlayerId)
    {
        RoomPlayer player = Find(snapshot, localPlayerId);
        return player != null && player.IsReady;
    }

    private static RoomPlayer Find(RoomSnapshot snapshot, ulong playerId)
    {
        if (snapshot == null) return null;
        for (int i = 0; i < snapshot.Players.Count; i++)
            if (snapshot.Players[i].Id == playerId) return snapshot.Players[i];
        return null;
    }

    internal static bool TryFindPlacement(
        Transform forest, TerrainCollider terrain, out Vector3 position)
    {
        Vector3 center = forest.position;
        for (int radiusIndex = 0; radiusIndex < CandidateRadii.Length; radiusIndex++)
        {
            float radius = CandidateRadii[radiusIndex];
            for (int step = 0; step < 24; step++)
            {
                // 입구가 남쪽부터 시작해 시계 방향으로 빈 자리를 찾습니다.
                float angle = (180f + step * 15f) * Mathf.Deg2Rad;
                Vector3 probe = center + new Vector3(
                    Mathf.Sin(angle) * radius, ProbeHeight, Mathf.Cos(angle) * radius);
                if (!terrain.Raycast(new Ray(probe, Vector3.down), out RaycastHit hit, ProbeHeight * 2f))
                    continue;
                if (Vector3.Angle(hit.normal, Vector3.up) > 10f) continue;
                if (!HasPadClearance(hit.point, terrain)) continue;

                position = hit.point + Vector3.up * GroundOffset;
                return true;
            }
        }

        position = default;
        return false;
    }

    private static bool HasPadClearance(Vector3 ground, TerrainCollider terrain)
    {
        Collider[] overlaps = Physics.OverlapBox(
            ground + Vector3.up * 1.2f,
            new Vector3(1.45f, 1.2f, 1.45f),
            Quaternion.identity,
            ~0,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlaps.Length; i++)
            if (overlaps[i] != terrain) return false;
        return true;
    }
}
