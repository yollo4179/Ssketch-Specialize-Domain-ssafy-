using System;
using UnityEngine;

/// <summary>
/// 맵과 맵을 잇는 승강장 노선표입니다. 어디에서 어디로 갈 수 있는지, 승강장은 어디에
/// 서고 내리면 어디인지를 이 한 장이 정합니다.
///
/// 이전에는 승강장을 씬에 직접 놓고 목적지 좌표를 인스펙터에 손으로 적었습니다. 맵이
/// 셋으로 늘자 그 방식이 두 가지로 무너졌습니다 — 좌표를 엉뚱한 승강장에 적어도 아무도
/// 모르고(실제로 복귀 승강장이 제자리로 보내는 버그가 있었습니다), 맵을 옮기면 승강장과
/// 목적지를 따로따로 고쳐야 해서 한쪽이 늘 뒤처집니다. 노선을 한곳에 모으면 <b>왕복이
/// 맞는지 표만 보고 확인</b>할 수 있고, 맵을 옮길 때도 고칠 곳이 한 줄입니다.
///
/// 승강장은 런타임에 세웁니다. 씬에 박아 두면 안 되는 이유가 하나 더 있는데,
/// 씬 로드 직후에는 콜라이더 위치가 물리에 반영되기 전이라 마을 바닥 존재 검사가
/// 오작동합니다(<c>InGameEntryPoint.CreateGroundIfMissing</c>의 <c>Physics.SyncTransforms</c>).
/// </summary>
[CreateAssetMenu(fileName = "TeleportNetworkConfig", menuName = "Game/Teleport/Teleport Network")]
public sealed class TeleportNetworkConfig : ScriptableObject
{
    /// <summary>맵 한 곳입니다.</summary>
    [Serializable]
    public struct Waypoint
    {
        [Tooltip("노선표 안에서만 쓰는 이름표입니다. 노선의 From/To가 이것을 가리킵니다.")]
        public string Id;

        [Tooltip("승강장 안내에 뜨는 이름입니다. 예: 메인 마을")]
        public string DisplayName;

        [Tooltip("다른 맵에서 이곳으로 올 때 내려서는 자리입니다.")]
        public Vector3 ArrivalPosition;

        [Tooltip("이 맵의 승강장들이 서는 기준 자리입니다. 노선이 여럿이면 옆으로 늘어섭니다.")]
        public Vector3 PadAnchor;

        [Tooltip("승강장이 늘어설 방향입니다(도). 0이면 +X 쪽으로 늘어섭니다.")]
        public float PadRowYawDeg;

        [Tooltip("승강장 사이 간격(m)입니다. 0 이하면 3m를 씁니다.")]
        public float PadSpacing;
    }

    /// <summary>한쪽 방향 노선입니다. 왕복하려면 두 줄을 넣습니다.</summary>
    [Serializable]
    public struct Route
    {
        public string FromId;
        public string ToId;
    }

    [SerializeField] private Waypoint[] _waypoints = Array.Empty<Waypoint>();
    [SerializeField] private Route[] _routes = Array.Empty<Route>();

    public Waypoint[] Waypoints => _waypoints;
    public Route[] Routes => _routes;

    public bool TryGetWaypoint(string id, out Waypoint waypoint)
    {
        for (int i = 0; i < _waypoints.Length; i++)
        {
            if (!string.Equals(_waypoints[i].Id, id, StringComparison.Ordinal)) continue;
            waypoint = _waypoints[i];
            return true;
        }

        waypoint = default;
        return false;
    }

    /// <summary>추출·편집 도구가 씁니다. 런타임에는 쓰지 않습니다.</summary>
    public void Fill(Waypoint[] waypoints, Route[] routes)
    {
        _waypoints = waypoints ?? Array.Empty<Waypoint>();
        _routes = routes ?? Array.Empty<Route>();
    }

    /// <summary>
    /// 표가 스스로 앞뒤가 맞는지 봅니다. 노선이 가리키는 맵이 없거나, 한쪽 방향만 있어
    /// 돌아올 수 없는 곳을 찾아냅니다 — 이번에 실제로 났던 종류의 사고입니다.
    /// </summary>
    public string[] Validate()
    {
        var problems = new System.Collections.Generic.List<string>();

        for (int i = 0; i < _waypoints.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(_waypoints[i].Id))
                problems.Add($"{i}번 맵에 Id가 없습니다.");
        }

        for (int i = 0; i < _routes.Length; i++)
        {
            Route r = _routes[i];
            if (!TryGetWaypoint(r.FromId, out _)) problems.Add($"노선 {i}: 출발 '{r.FromId}' 를 찾을 수 없습니다.");
            if (!TryGetWaypoint(r.ToId, out _)) problems.Add($"노선 {i}: 도착 '{r.ToId}' 를 찾을 수 없습니다.");
            if (string.Equals(r.FromId, r.ToId, StringComparison.Ordinal))
                problems.Add($"노선 {i}: 출발과 도착이 같습니다 — 제자리 이동이 됩니다.");

            bool hasReturn = false;
            for (int j = 0; j < _routes.Length; j++)
                if (string.Equals(_routes[j].FromId, r.ToId, StringComparison.Ordinal)
                    && string.Equals(_routes[j].ToId, r.FromId, StringComparison.Ordinal)) hasReturn = true;
            if (!hasReturn) problems.Add($"노선 {i}: {r.FromId} → {r.ToId} 의 돌아오는 길이 없습니다.");
        }

        return problems.ToArray();
    }
}
