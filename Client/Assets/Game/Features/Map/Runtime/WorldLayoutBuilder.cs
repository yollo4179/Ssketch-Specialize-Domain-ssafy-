using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 호스트가 참가자 명단과 맵 설정으로 <see cref="WorldLayout"/>을 만듭니다.
///
/// <b>인원이 Anchor보다 많으면 만들지 않고 실패합니다.</b> 예전 배치 코드는 있는 만큼만
/// 놓고 경고만 남겼는데, 그러면 뒷사람은 집도 이젤도 없이 게임이 시작됩니다. 시작 명단을
/// 전부 수용하거나 시작을 명시적으로 거절하는 것이 이번 계약입니다.
///
/// Anchor는 <see cref="MapLayoutConfig"/>가 이미 계산하고 있으므로 새 좌표계를 만들지 않고
/// 그대로 씁니다 — 마을 장식·길·풀밭이 전부 같은 각도를 기준으로 배치돼 있어서, 여기서
/// 따로 계산하면 집만 다른 자리에 서게 됩니다.
/// </summary>
public static class WorldLayoutBuilder
{
    /// <summary>
    /// 배치를 만듭니다. 성공하면 <paramref name="layout"/>이 채워지고, 실패하면
    /// <paramref name="error"/>에 사람이 읽을 이유가 담깁니다.
    /// </summary>
    /// <param name="ownerLabels">참가자 순서대로의 소유자 라벨. 명단 순서가 곧 자리입니다.</param>
    public static bool TryBuild(
        MapLayoutConfig config,
        IReadOnlyList<string> ownerLabels,
        uint revision,
        out WorldLayout layout,
        out string error)
    {
        layout = null;

        if (config == null)
        {
            error = "MapLayoutConfig가 없습니다.";
            return false;
        }

        if (ownerLabels == null || ownerLabels.Count == 0)
        {
            error = "참가자 명단이 비어 있습니다.";
            return false;
        }

        float[] angles = config.HouseAnglesDeg;
        if (ownerLabels.Count > angles.Length)
        {
            // 잘라서 일부만 배치하지 않습니다. 이 실패는 호스트가 게임 시작을 막는 근거입니다.
            error =
                $"참가자 {ownerLabels.Count}명인데 배치할 수 있는 자리는 {angles.Length}개뿐입니다. " +
                "MapLayoutConfig.HouseCount를 늘리거나 인원을 줄여야 합니다.";
            return false;
        }

        // 자리는 Anchor 수만큼 만듭니다. 참가자가 적어도 마을은 그대로 서고,
        // 남는 집은 주인이 없을 뿐입니다. 인원만큼만 지으면 다음 라운드에 사람이
        // 늘 때 배치가 통째로 바뀝니다.
        HomeBinding[] bindings = new HomeBinding[angles.Length];
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 housePosition = MapLayoutConfig.PositionOnRing(
                config.HouseRingRadius, angles[i]);
            Vector3 easelPosition = MapLayoutConfig.PositionOnRing(
                config.StationRingRadius, angles[i]);

            // 기존 배치와 같은 규칙입니다. 집 정면(로컬 -Z)이 마을 중심을 보게 하려면
            // +Z는 중심 반대쪽을 봐야 하므로 position.normalized를 넘깁니다.
            // 이젠도 같은 이유로 링 바깥을 봅니다(그리는 대상이 바깥 풍경이라서).
            string owner = i < ownerLabels.Count ? ownerLabels[i] : string.Empty;
            bindings[i] = new HomeBinding(
                i, owner, housePosition, LookOutward(housePosition),
                easelPosition, LookOutward(easelPosition));
        }

        if (!HasEnoughSeparation(bindings, out error))
        {
            return false;
        }

        layout = new WorldLayout(revision, ComputeMapHash(config), bindings);
        error = null;
        return true;
    }

    /// <summary>맵이 서로 같은지 대조할 값입니다. 배치에 실제로 영향을 주는 수치만 넣습니다 —
    /// 나무 개수 같은 장식까지 넣으면 무해한 차이로 게임이 시작되지 않습니다.</summary>
    public static ulong ComputeMapHash(MapLayoutConfig config)
    {
        if (config == null) return 0UL;

        unchecked
        {
            ulong hash = 1469598103934665603UL; // FNV-1a offset basis
            hash = Mix(hash, (ulong)config.HouseCount);
            hash = Mix(hash, (ulong)Mathf.RoundToInt(config.HouseRingRadius * 100f));
            hash = Mix(hash, (ulong)Mathf.RoundToInt(config.StationRingRadius * 100f));
            return hash;
        }
    }

    private static ulong Mix(ulong hash, ulong value)
    {
        unchecked
        {
            return (hash ^ value) * 1099511628211UL; // FNV-1a prime
        }
    }

    private static Quaternion LookOutward(Vector3 position)
    {
        Vector3 outward = position.sqrMagnitude > 0.0001f
            ? position.normalized
            : Vector3.forward;
        return Quaternion.LookRotation(outward, Vector3.up);
    }

    /// <summary>집끼리 겹치지 않는지 봅니다. 각도만 나눠서는 반경이 작을 때 발치가 겹칩니다.</summary>
    private static bool HasEnoughSeparation(HomeBinding[] bindings, out string error)
    {
        float required = MapLayoutConfig.HouseFootprintRadius * 2f;

        for (int i = 0; i < bindings.Length; i++)
        {
            for (int j = i + 1; j < bindings.Length; j++)
            {
                float distance = Vector3.Distance(
                    bindings[i].HousePosition, bindings[j].HousePosition);
                if (distance >= required) continue;

                error =
                    $"집 {i}번과 {j}번이 {distance:0.##}m로 너무 가깝습니다. " +
                    $"최소 {required:0.##}m가 필요합니다.";
                return false;
            }
        }

        error = null;
        return true;
    }
}
