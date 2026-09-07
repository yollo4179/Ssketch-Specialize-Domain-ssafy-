using System.Collections.Generic;

/// <summary>
/// 참가자 라벨(<c>string</c>)과 원장이 쓰는 행위자 ID(<c>uint</c>) 사이를 잇습니다.
///
/// 원장은 정수 ID만 다뤄야 네트워크로 나갈 수 있는데, 기존 코드는 <c>MatchParticipant.Label</c>
/// 문자열을 정체성으로 씁니다(<c>House.OwnerLabel</c>, <c>Painting.OwnerLabel</c>).
/// 문자열을 전부 정수로 갈아엎으면 Match·House·이젤·평가까지 번지므로, 여기서 <b>한 방향
/// 대응표</b>만 두고 나머지는 그대로 둡니다.
///
/// ID는 <c>MatchDirector.Participants</c>의 <b>순서 + 1</b>입니다. 0은 "없음"입니다.
/// 서버가 EntityId를 발급하기 시작하면 이 클래스만 그쪽을 참조하도록 바꾸면 됩니다.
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
