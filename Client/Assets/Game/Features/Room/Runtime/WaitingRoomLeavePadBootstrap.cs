using UnityEngine;

/// <summary>대기방 숲에 RoomLeavePad를 한 번 생성합니다.</summary>
public static class WaitingRoomLeavePadBootstrap
{
    private const string RootName = "WaitingRoomLeavePad";

    public static RoomLeavePad EnsureBuilt(
        PrefabFactory prefabs,
        GameObject forest,
        Transform localPlayer,
        System.Func<bool> requestLeave,
        System.Func<UnityEngine.InputSystem.Key, eKeyState> getKeyState,
        UI_InteractionPrompt promptUI,
        bool useAutomaticPlacement = true,
        Vector3 fixedLocalPosition = default,
        float fixedLocalYaw = 0f,
        bool snapFixedPositionToTerrain = true)
    {
        RoomLeavePad existing = GameObject.Find(RootName)?.GetComponent<RoomLeavePad>();
        if (existing != null) return existing;
        if (prefabs == null || forest == null || localPlayer == null ||
            requestLeave == null || getKeyState == null)
        {
            LogPrinter.LogWarning("[RoomLeavePad] 생성에 필요한 대기방 의존성이 없습니다.");
            return null;
        }

        TerrainCollider terrain = forest.GetComponentInChildren<TerrainCollider>(true);
        if (terrain == null)
        {
            LogPrinter.LogWarning("[RoomLeavePad] 개울 숲에서 TerrainCollider를 찾지 못했습니다.");
            return null;
        }

        Vector3 position;
        Quaternion rotation;
        if (!useAutomaticPlacement && WaitingRoomReadyPadBootstrap.TryResolveFixedPlacement(
                forest.transform, terrain, fixedLocalPosition, snapFixedPositionToTerrain,
                out position))
        {
            rotation = forest.transform.rotation * Quaternion.Euler(0f, fixedLocalYaw, 0f);
        }
        else
        {
            if (!useAutomaticPlacement)
                LogPrinter.LogWarning("[RoomLeavePad] 지정 위치를 Terrain에 맞출 수 없어 자동 배치로 전환합니다.");
            if (!WaitingRoomReadyPadBootstrap.TryFindPlacement(forest.transform, terrain, out position))
            {
                LogPrinter.LogWarning("[RoomLeavePad] 개울 숲에서 발판을 놓을 평지를 찾지 못했습니다.");
                return null;
            }
            rotation = WaitingRoomReadyPadBootstrap.GetAutomaticRotation(forest.transform, position);
        }

        GameObject instance = prefabs.Create(ePrefabId.READY_PAD, position, rotation, forest.transform);
        instance.name = RootName;
        ReadyPad readyPad = instance.GetComponent<ReadyPad>();
        if (readyPad != null) Object.Destroy(readyPad);
        RoomLeavePad pad = instance.GetComponent<RoomLeavePad>();
        if (pad == null) pad = instance.AddComponent<RoomLeavePad>();
        pad.Configure(localPlayer, requestLeave, getKeyState, promptUI);
        Physics.SyncTransforms();
        return pad;
    }
}
