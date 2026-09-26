using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이번 라운드의 그림 주제입니다. 완전판 §2.1 "주제: 접두사 + 접미사 (랜덤으로
/// 정해집니다)"를 구현합니다.
///
/// 라운드가 시작될 때 <see cref="PhaseController"/>가 <see cref="Roll"/>을 부르고,
/// 그 라운드가 끝날 때까지 같은 주제가 유지됩니다 — 낮에는 무엇을 그릴지, 아침에는
/// 무엇을 기준으로 평가하는지가 같은 문장이어야 하기 때문입니다.
///
/// 단어 목록은 <see cref="PromptConfig"/>가 들고 있습니다. 이 클래스는 고르는 규칙만
/// 담당하며, MonoBehaviour가 아니라 순수 로직이라 씬 없이도 테스트할 수 있습니다.
/// </summary>
public sealed class RoundPrompt
{
    /// <summary>단어 목록이 아직 없을 때 화면에 띄울 문구입니다. 주제 자리가 비어 보이면
    /// 버그처럼 읽히므로, 원인을 그대로 적어 둡니다.</summary>
    public const string MissingPoolText = "주제 없음 (단어 목록이 비어 있습니다)";

    private readonly PromptConfig _config;

    private string _lastPrefix;
    private string _lastSuffix;

    public RoundPrompt(PromptConfig config)
    {
        _config = config;
        Text = MissingPoolText;
    }

    /// <summary>화면에 그대로 띄우는 주제 문장입니다(예: "새콤한 고양이").</summary>
    public string Text { get; private set; }

    /// <summary>새 라운드의 주제를 뽑습니다. 직전 라운드와 같은 단어는 피합니다 —
    /// 세 라운드밖에 안 되는 한 판에서 같은 주제가 연달아 나오면 라운드가 바뀐 티가
    /// 나지 않습니다.</summary>
    public void Roll()
    {
        string prefix = Pick(_config != null ? _config.Prefixes : null, _lastPrefix);
        string suffix = Pick(_config != null ? _config.Suffixes : null, _lastSuffix);

        if (prefix == null || suffix == null)
        {
            Text = MissingPoolText;
            return;
        }

        _lastPrefix = prefix;
        _lastSuffix = suffix;
        Text = prefix + " " + suffix;
    }

    /// <summary>
    /// 씨앗으로 주제를 뽑습니다. 같은 씨앗이면 어느 클라이언트에서든 같은 문장입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 멀티플레이에서 <see cref="Roll()"/>을 쓰면 <c>Random.Range</c>가 각자 돌아
    /// <b>네 명이 서로 다른 주제를 봅니다</b> — 그러면 아침에 무엇을 기준으로 평가하는지가
    /// 사람마다 달라져 게임이 성립하지 않습니다(팀 결정 d8: "4인이 같은 주제를 봐야함").
    /// 씨앗은 <see cref="MatchPhaseMap.PromptSeed"/>가 호스트의 <c>ruleRevision</c>과
    /// 라운드 번호로 만듭니다.
    /// </para>
    /// <para>
    /// 이 오버로드는 이전 라운드를 피하지 않습니다. 경기에서는 한 판 안의 명사 중복을
    /// 막는 <see cref="Roll(uint, uint, int)"/>을 씁니다.
    /// </para>
    /// </remarks>
    public void Roll(uint seed)
    {
        IReadOnlyList<string> prefixes = _config != null ? _config.Prefixes : null;
        IReadOnlyList<string> suffixes = _config != null ? _config.Suffixes : null;

        if (prefixes == null || prefixes.Count == 0 || suffixes == null || suffixes.Count == 0)
        {
            Text = MissingPoolText;
            return;
        }

        _lastPrefix = prefixes[(int)(Scramble(seed, 0u) % (uint)prefixes.Count)];
        _lastSuffix = suffixes[(int)(Scramble(seed, 1u) % (uint)suffixes.Count)];
        Text = _lastPrefix + " " + _lastSuffix;
    }

    /// <summary>
    /// 씨앗으로 주제를 뽑되, <b>한 판 안에서는 같은 명사(접미사)가 다시 나오지 않게</b>
    /// 합니다. 같은 입력이면 어느 클라이언트에서든 같은 문장입니다.
    /// </summary>
    /// <remarks>
    /// 이전 라운드를 기억해 피하는 방식은 중간에 접속한 사람의 기록이 달라 결정성이
    /// 깨집니다. 대신 <b>판 씨앗(<paramref name="matchSeed"/>)으로 명사 순서를 한 번
    /// 섞고 라운드 번호 순서대로 꺼냅니다</b>. 기록 없이 계산만으로 모두 같은 순서를
    /// 얻고, 명사 수(100)만큼의 라운드까지는 겹치지 않습니다. 형용사는 라운드
    /// 씨앗(<paramref name="seed"/>)으로 지금처럼 따로 뽑습니다.
    /// </remarks>
    /// <param name="seed">라운드 씨앗(<see cref="MatchPhaseMap.PromptSeed(uint, uint, int)"/>).</param>
    /// <param name="matchSeed">판마다 서버가 정해 모두가 같은 값을 가진 씨앗.</param>
    /// <param name="roundNumber">1부터 시작하는 라운드 번호.</param>
    public void Roll(uint seed, uint matchSeed, int roundNumber)
    {
        IReadOnlyList<string> prefixes = _config != null ? _config.Prefixes : null;
        IReadOnlyList<string> suffixes = _config != null ? _config.Suffixes : null;

        if (prefixes == null || prefixes.Count == 0 || suffixes == null || suffixes.Count == 0)
        {
            Text = MissingPoolText;
            return;
        }

        _lastPrefix = prefixes[(int)(Scramble(seed, 0u) % (uint)prefixes.Count)];
        _lastSuffix = suffixes[SuffixIndexForRound(matchSeed, roundNumber, suffixes.Count)];
        Text = _lastPrefix + " " + _lastSuffix;
    }

    /// <summary>판 씨앗으로 섞은 명사 순서에서 이 라운드의 자리를 돌려줍니다.</summary>
    /// <remarks>피셔-예이츠 섞기입니다. 라운드가 명사 수를 넘으면 처음부터 다시 돕니다.</remarks>
    public static int SuffixIndexForRound(uint matchSeed, int roundNumber, int count)
    {
        if (count <= 1) return 0;

        var order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;

        uint state = Scramble(matchSeed, 2u);
        for (int i = count - 1; i > 0; i--)
        {
            state = Scramble(state, 3u);
            int j = (int)(state % (uint)(i + 1));
            (order[i], order[j]) = (order[j], order[i]);
        }

        int slot = (Mathf.Max(1, roundNumber) - 1) % count;
        return order[slot];
    }

    /// <summary>씨앗을 잘 섞습니다. 접두사와 접미사가 같은 값에서 나란히 움직이면
    /// 목록 길이가 같을 때 늘 짝지어진 단어만 나오므로, 갈래마다 다르게 섞습니다.</summary>
    private static uint Scramble(uint seed, uint lane)
    {
        // MurmurHash3 finalizer. 순서 있는 값(1, 2, 3…)을 고르게 퍼뜨리는 것이 목적이라
        // 암호학적 성질은 필요하지 않습니다.
        uint hash = unchecked(seed * 2654435761u + lane * 2246822519u + 0x9E3779B9u);
        hash ^= hash >> 16;
        hash = unchecked(hash * 0x85EBCA6Bu);
        hash ^= hash >> 13;
        hash = unchecked(hash * 0xC2B2AE35u);
        hash ^= hash >> 16;
        return hash;
    }

    /// <summary>목록에서 한 단어를 고릅니다. <paramref name="avoid"/>와 같은 단어는
    /// 피하되, 고를 수 있는 단어가 그것뿐이면 그대로 씁니다.</summary>
    private static string Pick(IReadOnlyList<string> words, string avoid)
    {
        if (words == null || words.Count == 0)
        {
            return null;
        }

        if (words.Count == 1)
        {
            return words[0];
        }

        for (int attempt = 0; attempt < 8; attempt++)
        {
            string candidate = words[Random.Range(0, words.Count)];
            if (candidate != avoid)
            {
                return candidate;
            }
        }

        // 여기까지 왔다면 같은 단어만 계속 뽑힌 것이라, 더 붙잡고 있을 이유가 없습니다.
        return words[Random.Range(0, words.Count)];
    }
}
