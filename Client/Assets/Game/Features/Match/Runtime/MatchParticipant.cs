using System.Collections.Generic;

/// <summary>
/// 한 매치에 참가하는 화가 1명의 정체성과 누적 점수 기록입니다.
///
/// <see cref="Label"/>은 <see cref="House.OwnerLabel"/>/<see cref="Painting.OwnerLabel"/>과
/// 문자열로 대조되는 식별자입니다 — 실제 멀티플레이가 붙으면 PlayerId 기반으로 바꿔야
/// 하는 부분이고, 지금은 싱글 로컬 프로토타입이라 문자열 하나로 충분합니다.
/// </summary>
public sealed class MatchParticipant
{
    private readonly List<int> _roundScores = new List<int>();

    public MatchParticipant(
        string label, string displayName, bool isLocalPlayer,
        ulong playerIdentifier = 0)
    {
        Label = label;
        DisplayName = displayName;
        IsLocalPlayer = isLocalPlayer;
        PlayerIdentifier = playerIdentifier;
    }

    public string Label { get; }

    public string DisplayName { get; }

    /// <summary>
    /// 서버가 쓰는 PlayerId입니다. 방 없이 도는 단독 씬에서는 0입니다.
    /// </summary>
    /// <remarks>
    /// 평가 제출·집계(전용 패킷 2300/2301)가 그림을 <b>그린 사람의 PlayerId</b>로
    /// 식별하기 때문에 필요합니다. <see cref="Label"/>은 EntityId에서 파생된 로컬
    /// 문자열이라 서버와 주고받을 수 없습니다.
    /// </remarks>
    public ulong PlayerIdentifier { get; }

    /// <summary>이 프로토타입에서 실제로 조작되는 플레이어인지 여부입니다. 나머지 3명은
    /// 아직 아무도 조작하지 않는 자리표시자(집과 테스트 그림만 존재)입니다.</summary>
    public bool IsLocalPlayer { get; }

    /// <summary>완전판 §6: 점수는 라운드마다 누적되며 그림 자체는 이월되지 않습니다.</summary>
    public int TotalScore { get; private set; }

    /// <summary>동점 시 2차 타이브레이크에 쓰이는, 이 참가자가 성공시킨 도둑질 횟수입니다.</summary>
    public int TheftCount { get; private set; }

    /// <summary>완전판 §2.1 "모든 플레이어가 준비된 상태이면 종료 가능": 이번 낮에 그리기를
    /// 마쳤다고 알린 상태입니다. 라운드가 바뀔 때마다 <see cref="MatchDirector.ResetReady"/>가
    /// 다시 내립니다.</summary>
    public bool IsReady { get; private set; }

    public void SetReady(bool ready)
    {
        IsReady = ready;
    }

    public IReadOnlyList<int> RoundScores => _roundScores;

    public int LastRoundScore =>
        _roundScores.Count == 0 ? 0 : _roundScores[_roundScores.Count - 1];

    public void AddRoundScore(int score)
    {
        _roundScores.Add(score);
        TotalScore += score;
    }

    public void RegisterTheft()
    {
        TheftCount++;
    }
}
