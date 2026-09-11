using System.Collections.Generic;

/// <summary>
/// 참가자 라벨(<c>string</c>)과 원장이 쓰는 행위자 ID(<c>uint</c>) 사이를 잇습니다.
///
/// 원장은 정수 ID만 다뤄야 네트워크로 나갈 수 있는데, 기존 코드는 <c>MatchParticipant.Label</c>
/// 문자열을 정체성으로 씁니다(<c>House.OwnerLabel</c>, <c>Painting.OwnerLabel</c>).
/// 문자열을 전부 정수로 갈아엎으면 Match·House·이젤·평가까지 번지므로, 여기서 <b>한 방향
/// 대응표</b>만 두고 나머지는 그대로 둡니다.
///
/// <b>네트워크에서는 ID가 EntityId입니다.</b> 예전에는 <c>MatchDirector.Participants</c>의
/// 순서 + 1이었는데, 그 명단은 EntityId가 아직 없는 참가자를 걸러 내므로 클라이언트마다
/// 인덱스가 달라질 수 있었습니다. 그러면 같은 캔버스를 서로 다른 사람 것으로 보게 되어,
/// "내 그림만 보이고 남의 그림은 백지"이고 "남의 집 그림에 보강이 뜨는" 증상이 납니다.
///
/// 라벨이 <c>"E" + EntityId</c> 형식이라(<see cref="MatchIdentity.LabelFor"/>) 순서를 거치지
/// 않고 되돌릴 수 있습니다. 오프라인 라벨("Player", "Painter2"…)은 EntityId가 없으므로
/// 그때만 예전처럼 명단 순서를 씁니다. 0은 "없음"입니다.
/// </summary>
public static class PaintingActors
{
    /// <summary>행위자가 없음을 뜻하는 값입니다.</summary>
    public const uint None = 0;

    /// <summary>라벨에 대응하는 행위자 ID입니다. 참가자가 아니면 0입니다.</summary>
    public static uint IdOf(string label)
    {
        if (string.IsNullOrEmpty(label))
        {
            return None;
        }

        // 네트워크 라벨은 EntityId를 품고 있으므로 명단을 거치지 않습니다.
        if (MatchIdentity.TryParseEntityId(label, out ushort entityIdentifier))
        {
            return entityIdentifier;
        }

        IReadOnlyList<MatchParticipant> participants = Participants();
        if (participants == null)
        {
            return None;
        }

        for (int i = 0; i < participants.Count; i++)
        {
            if (participants[i].Label == label)
            {
                return (uint)(i + 1);
            }
        }

        return None;
    }

    /// <summary>행위자 ID에 대응하는 라벨입니다. 없으면 빈 문자열입니다.</summary>
    public static string LabelOf(uint actorId)
    {
        if (actorId == None)
        {
            return string.Empty;
        }

        // 네트워크에서는 ID가 곧 EntityId라 명단 없이도 라벨을 만들 수 있습니다.
        if (MatchIdentity.IsNetworked && actorId <= ushort.MaxValue)
        {
            return MatchIdentity.LabelFor((ushort)actorId);
        }

        IReadOnlyList<MatchParticipant> participants = Participants();
        int index = (int)actorId - 1;
        if (participants == null || index < 0 || index >= participants.Count)
        {
            return string.Empty;
        }

        return participants[index].Label;
    }

    /// <summary>로컬 플레이어의 행위자 ID입니다.</summary>
    public static uint LocalId => IdOf(MatchDirector.LocalPlayerLabel);

    /// <summary>
    /// 집 ID입니다. 이 게임은 참가자 한 명이 집 하나를 가지므로 집주인의 행위자 ID를
    /// 그대로 씁니다. 주인 없는 집은 0입니다.
    /// </summary>
    public static uint HouseIdOf(string ownerLabel) => IdOf(ownerLabel);

    private static IReadOnlyList<MatchParticipant> Participants()
    {
        PhaseController controller = PhaseController.Instance;
        return controller != null && controller.Match != null
            ? controller.Match.Participants
            : null;
    }
}
