using UnityEngine;

/// <summary>대기방 숲에 SkinChangePad를 한 번 생성합니다.</summary>
public static class WaitingRoomSkinChangePadBootstrap
{
    private const string RootName = "WaitingRoomSkinChangePad";

    public static SkinChangePad EnsureBuilt(
        PrefabFactory prefabs,
        GameObject forest,
        Transform localPlayer,
        System.Func<int, bool> requestSkinStep,
        System.Func<UnityEngine.InputSystem.Key, eKeyState> getKeyState,
        UI_InteractionPrompt promptUI,
        bool useAutomaticPlacement = true,
        Vector3 fixedLocalPosition = default,
        float fixedLocalYaw = 0f,
        bool snapFixedPositionToTerrain = true)
    {
        SkinChangePad existing = GameObject.Find(RootName)?.GetComponent<SkinChangePad>();
        if (existing != null)
        {
            WaitingRoomWorldNavigator.AttachToSkinChangePad(existing);
            return existing;
        }
        if (prefabs == null || forest == null || localPlayer == null ||
            requestSkinStep == null || getKeyState == null)
        {
            LogPrinter.LogWarning("[SkinChangePad] 생성에 필요한 대기방 의존성이 없습니다.");
            return null;
        }

        TerrainCollider terrain = forest.GetComponentInChildren<TerrainCollider>(true);
        if (terrain == null)
        {
            LogPrinter.LogWarning("[SkinChangePad] 개울 숲에서 TerrainCollider를 찾지 못했습니다.");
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
                LogPrinter.LogWarning("[SkinChangePad] 지정 위치를 Terrain에 맞출 수 없어 자동 배치로 전환합니다.");
            if (!WaitingRoomReadyPadBootstrap.TryFindPlacement(forest.transform, terrain, out position))
            {
                LogPrinter.LogWarning("[SkinChangePad] 개울 숲에서 발판을 놓을 평지를 찾지 못했습니다.");
                return null;
            }
            rotation = WaitingRoomReadyPadBootstrap.GetAutomaticRotation(forest.transform, position);
        }

        // 현재는 Ready Pad의 승강장 외형만 재사용합니다. 스킨 변경은 기존 UI 요청 경로가
        // 담당하며, 캐릭터 오브젝트 자체를 갈아 끼우는 로직은 이 컴포넌트에 없습니다.
        GameObject instance = prefabs.Create(ePrefabId.READY_PAD, position, rotation, forest.transform);
        instance.name = RootName;
        ReadyPad readyPad = instance.GetComponent<ReadyPad>();
        if (readyPad != null) Object.Destroy(readyPad);
        SkinChangePad pad = instance.GetComponent<SkinChangePad>();
        if (pad == null) pad = instance.AddComponent<SkinChangePad>();
        pad.Configure(localPlayer, requestSkinStep, getKeyState, promptUI);
        WaitingRoomWorldNavigator.AttachToSkinChangePad(pad);
        Physics.SyncTransforms();
        return pad;
    }
}
