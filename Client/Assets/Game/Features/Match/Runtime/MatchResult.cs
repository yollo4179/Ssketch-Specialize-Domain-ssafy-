using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 매치가 끝났을 때의 성적표입니다. 씬을 넘어가면 인게임 오브젝트가 전부 사라지므로,
/// 엔딩 씬이 읽을 수 있도록 <b>정적</b>으로 들고 갑니다.
///
/// 순위는 <see cref="MatchDirector.Standings"/> 그대로입니다 — 아침 상호평가로 매겨진
/// 누적 점수이고, 동점 판정(마지막 라운드 점수 → 도둑질 횟수)도 그쪽 규칙을 따릅니다.
///
/// 우승작은 <b>매치 전체에서 가장 높은 점수를 받은 그림 한 점</b>입니다. 순위 1등의
/// 그림이 아닐 수 있습니다 — 누적 점수는 세 라운드의 합이라 한 점의 최고작과 갈릴 수
/// 있고, 액자에 걸 그림으로는 최고작이 맞습니다.
/// </summary>
public static class MatchResult
{
    public sealed class Entry
    {
        public string Label;          // 화면에 보일 이름 (예: "나", "화가 2")
        public int Score;             // 누적 점수
        public bool IsLocalPlayer;
    }

    /// <summary>등수 순으로 정렬된 결과. 비어 있으면 엔딩 씬이 안내 문구만 띄웁니다.</summary>
    public static List<Entry> Ranking { get; private set; } = new List<Entry>();

    public static int TotalRounds { get; private set; }

    /// <summary>매치 최고점 그림을 떠 둔 사진. 없으면 null입니다.</summary>
    public static Texture2D BestPainting { get; private set; }

    /// <summary>최고작을 그린 사람의 표시 이름. 사진이 없으면 비어 있습니다.</summary>
    public static string BestPaintingArtist { get; private set; }

    /// <summary>최고작이 받은 점수입니다. 참가자 4명이 각자 0~10점을 매긴 합이라
    /// 0~40 범위입니다(<see cref="PaintingReview.TotalScore"/>).</summary>
    public static int BestPaintingScore { get; private set; }

    public static Entry Winner => Ranking.Count > 0 ? Ranking[0] : null;

    /// <summary>
    /// 라운드마다 최고작 후보를 갱신합니다 — 지금까지의 최고점보다 높을 때만 사진을
    /// 새로 뜹니다. 아침이 끝나면 그림 오브젝트가 파괴되므로(완전판 §3) 그 전에
    /// 불러야 합니다.
    /// </summary>
    public static void OfferBestPainting(Texture2D snapshot, string artist, int score)
    {
        if (snapshot == null)
        {
            return;
        }

        if (BestPainting != null && score <= BestPaintingScore)
        {
            Object.Destroy(snapshot);
            return;
        }

        if (BestPainting != null)
        {
            Object.Destroy(BestPainting);
        }

        BestPainting = snapshot;
        BestPaintingArtist = artist;
        BestPaintingScore = score;
    }

    /// <summary>매치가 끝날 때 순위를 확정합니다. 최고작 사진은 그대로 둡니다.</summary>
    public static void SetRanking(List<Entry> ranking, int totalRounds)
    {
        Ranking = ranking ?? new List<Entry>();
        TotalRounds = totalRounds;
    }

    /// <summary>다시 시작할 때 호출합니다. 떠 둔 사진도 함께 버립니다.</summary>
    public static void Clear()
    {
        if (BestPainting != null)
        {
            Object.Destroy(BestPainting);
            BestPainting = null;
        }

        BestPaintingArtist = null;
        BestPaintingScore = 0;
        Ranking = new List<Entry>();
        TotalRounds = 0;
    }
}
