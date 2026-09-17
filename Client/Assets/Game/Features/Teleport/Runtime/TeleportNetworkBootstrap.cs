using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// <see cref="TeleportNetworkConfig"/> 노선표를 읽어 승강장을 런타임에 세웁니다.
///
/// 맵마다 나가는 노선 수만큼 승강장이 한 줄로 늘어섭니다. 승강장 하나가 목적지 하나를
/// 맡으므로, 맵을 하나 더 붙일 때 고칠 곳은 노선표 두 줄(가는 길·오는 길)뿐입니다.
///
/// <see cref="MapDressingBootstrap"/> 과 같은 부류입니다 — 씬 시작 때 한 번 세우고
/// 지우지 않으므로 Pool 대상이 아닙니다.
/// </summary>
public static class TeleportNetworkBootstrap
{
    private const string RootName = "TeleportNetwork";
    private const float DefaultSpacing = 3f;

    public static GameObject EnsureBuilt(PrefabFactory prefabs, TeleportNetworkConfig config)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null) return existing;

        if (config == null)
        {
            LogPrinter.LogWarning("[Teleport] 노선표가 없어 승강장을 세우지 않습니다.");
            return null;
        }

        if (prefabs == null)
        {
            LogPrinter.LogWarning("[Teleport] PrefabFactory 가 없어 승강장을 세우지 않습니다.");
            return null;
        }

        string[] problems = config.Validate();
        for (int i = 0; i < problems.Length; i++)
            LogPrinter.LogWarning($"[Teleport] 노선표 문제 — {problems[i]}");

        var root = new GameObject(RootName);

        // 맵마다 몇 번째 승강장인지 세어 옆으로 늘어세운다.
        var placedPerWaypoint = new Dictionary<string, int>();
        int built = 0;

        TeleportNetworkConfig.Route[] routes = config.Routes;
        for (int i = 0; i < routes.Length; i++)
        {
            TeleportNetworkConfig.Route route = routes[i];

            if (!config.TryGetWaypoint(route.FromId, out TeleportNetworkConfig.Waypoint from)) continue;
            if (!config.TryGetWaypoint(route.ToId, out TeleportNetworkConfig.Waypoint to)) continue;

            placedPerWaypoint.TryGetValue(route.FromId, out int index);
            placedPerWaypoint[route.FromId] = index + 1;

            float spacing = from.PadSpacing > 0f ? from.PadSpacing : DefaultSpacing;
            float yaw = from.PadRowYawDeg * Mathf.Deg2Rad;
            Vector3 along = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 position = from.PadAnchor + along * (spacing * index);

            GameObject pad = prefabs.Create(ePrefabId.TELEPORT_PAD, position, Quaternion.identity);
            if (pad == null)
            {
                LogPrinter.LogWarning("[Teleport] TELEPORT_PAD 프리팹을 만들지 못했습니다. "
                    + "PrefabCatalog 등록을 확인하십시오.");
                continue;
            }

            pad.name = $"TeleportPad_{route.FromId}_to_{route.ToId}";
            pad.transform.SetParent(root.transform, true);

            var teleport = pad.GetComponent<TeleportPad>();
            if (teleport == null)
            {
                LogPrinter.LogWarning($"[Teleport] {pad.name} 에 TeleportPad 컴포넌트가 없습니다.");
                continue;
            }

            teleport.Configure(to.ArrivalPosition, to.DisplayName);
            built++;
        }

        LogPrinter.Log(LogTag.Teleport, $"[Teleport] 승강장 {built}개를 세웠습니다 (노선 {routes.Length}개).");
        return root;
    }
}
