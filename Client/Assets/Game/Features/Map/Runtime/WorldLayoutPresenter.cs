using System;
using UnityEngine;

/// <summary>
/// 확정된 <see cref="WorldLayout"/>을 받아 두고, 마을을 세우는 쪽이 여기서 읽어 가게 합니다.
///
/// <b>적용은 전부 아니면 전무입니다.</b> 절반만 적용된 마을은 "내 집이 남의 집"으로
/// 나타나므로, 맵이 다르거나 자리가 모자라면 받아들이지 않고 이유를 남깁니다.
/// 그 판단이 곧 호스트가 게임 시작을 막는 근거입니다.
///
/// 아직 네트워크에 붙어 있지 않습니다. Role A의 Layout 패킷(2607/2608)이 나오면
/// 수신부가 <see cref="TryApply"/>를 부르고, ACK는 <see cref="AppliedRevision"/>을
/// 실어 보내면 됩니다. 그때까지는 호스트·싱글 양쪽에서 로컬로 만든 Layout을 넣습니다.
///
/// 싱글 프로토타입 관례를 따라 static입니다(<c>PhaseController</c>·<c>HeldItemUtility</c>와
/// 같은 이유). 화면당 마을은 하나입니다.
/// </summary>
public static class WorldLayoutPresenter
{
    /// <summary>지금 적용된 배치입니다. 아직 없으면 null입니다.</summary>
    public static WorldLayout Current { get; private set; }

    public static bool IsApplied => Current != null;

    /// <summary>적용된 배치의 revision입니다. ACK에 실을 값입니다.</summary>
    public static uint AppliedRevision => Current?.Revision ?? 0u;

    /// <summary>배치가 새로 적용됐을 때 알립니다. 같은 revision 재적용에서는 발생하지 않습니다.</summary>
    public static event Action<WorldLayout> Applied;

    /// <summary>
    /// 배치를 적용합니다. 같은 revision을 다시 받으면 <b>아무 일도 하지 않고 성공</b>으로
    /// 답합니다 — 재전송은 흔한 일이고, 두 번 적용하면 집이 두 채씩 생깁니다.
    /// </summary>
    /// <param name="expectedMapHash">
    /// 지금 로드된 맵의 hash입니다. 0이면 대조하지 않습니다(맵 hash를 아직 모르는 경로).
    /// </param>
    public static bool TryApply(WorldLayout layout, ulong expectedMapHash, out string error)
    {
        if (layout == null)
        {
            error = "적용할 Layout이 없습니다.";
            return false;
        }

        if (expectedMapHash != 0UL && layout.MapHash != expectedMapHash)
        {
            // 좌표만 맞춰 놓고 지형이 다르면 집이 산에 박히거나 허공에 뜹니다.
            error =
                $"맵이 다릅니다. Layout hash 0x{layout.MapHash:X16} / " +
                $"현재 맵 0x{expectedMapHash:X16}";
            return false;
        }

        if (Current != null && Current.Revision == layout.Revision)
        {
            // 멱등: 같은 revision은 이미 적용된 것으로 보고 조용히 통과합니다.
            error = null;
            return true;
        }

        if (Current != null && !IsNewer(layout.Revision, Current.Revision))
        {
            error =
                $"지난 Layout입니다. 받은 revision {layout.Revision} ≤ " +
                $"적용된 {Current.Revision}";
            return false;
        }

        Current = layout;
        error = null;
        Applied?.Invoke(layout);
        return true;
    }

    /// <summary>소유자 라벨로 자리를 찾습니다. 적용된 배치가 없으면 false입니다.</summary>
    public static bool TryGetByOwner(string ownerLabel, out HomeBinding binding)
    {
        if (Current != null) return Current.TryGetByOwner(ownerLabel, out binding);

        binding = default;
        return false;
    }

    /// <summary>씬을 벗어나거나 새 매치를 시작할 때 비웁니다. 이전 매치의 배치가 남아
    /// 있으면 다음 라운드가 옛 revision을 지난 것으로 보고 거절합니다.</summary>
    public static void Reset()
    {
        Current = null;
    }

    /// <summary>revision은 순환하는 수라 크기 비교로 판단하지 않습니다.</summary>
    private static bool IsNewer(uint candidate, uint current)
    {
        return unchecked((int)(candidate - current)) > 0;
    }
}
