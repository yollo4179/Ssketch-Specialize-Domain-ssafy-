using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 한 판 안에서 같은 명사(접미사)가 다시 나오지 않는 규칙을 고정합니다.
///
/// 판 씨앗으로 명사 순서를 한 번 섞고 라운드 번호 순서대로 꺼내므로, 이전 라운드를
/// 기억하지 않아도 <b>모든 클라이언트가 같은 순서</b>를 얻습니다 — 중간에 들어온
/// 사람도 같은 주제를 봅니다.
/// </summary>
public sealed class RoundPromptNoRepeatTests
{
    private PromptConfig _config;

    [SetUp]
    public void SetUp() => _config = ScriptableObject.CreateInstance<PromptConfig>();

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_config);

    [Test]
    public void 한_판_안에서는_명사가_겹치지_않는다([Values(0u, 1u, 7u, 1521204u, 0xDEADBEEFu)] uint matchSeed)
    {
        int count = _config.Suffixes.Count;
        var seen = new HashSet<int>();

        for (int round = 1; round <= count; round++)
        {
            int index = RoundPrompt.SuffixIndexForRound(matchSeed, round, count);
            Assert.IsTrue(seen.Add(index), $"{round}라운드에 이미 나온 명사가 다시 나왔다");
        }
    }

    [Test]
    public void 같은_입력이면_누가_계산해도_같은_주제다()
    {
        var host = new RoundPrompt(_config);
        var lateJoiner = new RoundPrompt(_config);
        uint matchSeed = 424242u;

        for (int round = 1; round <= 3; round++)
        {
            uint seed = MatchPhaseMap.PromptSeed(matchSeed, 5u, round);
            host.Roll(seed, matchSeed, round);
            lateJoiner.Roll(seed, matchSeed, round);
            Assert.AreEqual(host.Text, lateJoiner.Text, $"{round}라운드 주제가 사람마다 다르다");
        }
    }

    [Test]
    public void 세_라운드_주제의_명사가_모두_다르다()
    {
        var prompt = new RoundPrompt(_config);
        var nouns = new HashSet<string>();
        uint matchSeed = 99u;

        for (int round = 1; round <= 3; round++)
        {
            prompt.Roll(MatchPhaseMap.PromptSeed(matchSeed, 1u, round), matchSeed, round);
            string noun = prompt.Text.Substring(prompt.Text.LastIndexOf(' ') + 1);
            Assert.IsTrue(nouns.Add(noun), $"'{noun}'이(가) 다시 나왔다: {prompt.Text}");
        }
    }

    [Test]
    public void 판이_바뀌면_명사_순서도_바뀐다()
    {
        int count = _config.Suffixes.Count;
        bool anyDifferent = false;
        for (int round = 1; round <= 3; round++)
        {
            if (RoundPrompt.SuffixIndexForRound(1u, round, count) !=
                RoundPrompt.SuffixIndexForRound(2u, round, count))
            {
                anyDifferent = true;
            }
        }

        Assert.IsTrue(anyDifferent, "판 씨앗이 달라도 같은 명사 순서가 나왔다");
    }
}
