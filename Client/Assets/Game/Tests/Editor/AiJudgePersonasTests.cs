using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 라운드마다 한 페르소나가 채점하고, 한 판 안에서 겹치지 않으며, 누가 계산해도 같은
/// 페르소나가 나오는 규칙을 고정합니다. 판정 서버(<c>AiService/personas.py</c>)와 id 가
/// 어긋나면 서버가 모르는 id 를 받아 기본 규칙으로 채점하므로 그것도 확인합니다.
/// </summary>
public sealed class AiJudgePersonasTests
{
    [Test]
    public void 페르소나는_열_명이고_id_가_겹치지_않는다()
    {
        var ids = new HashSet<string>();
        foreach (AiJudgePersonas.Persona persona in AiJudgePersonas.List)
        {
            Assert.IsTrue(ids.Add(persona.Id), $"id '{persona.Id}'가 겹친다");
            Assert.IsFalse(string.IsNullOrWhiteSpace(persona.DisplayName));
        }

        Assert.AreEqual(10, ids.Count);
    }

    [Test]
    public void 한_판_안에서는_페르소나가_겹치지_않는다([Values(0u, 3u, 1521204u, 0xCAFEBABEu)] uint matchSeed)
    {
        var seen = new HashSet<string>();
        for (int round = 1; round <= AiJudgePersonas.List.Count; round++)
        {
            string id = AiJudgePersonas.ForRound(matchSeed, round).Id;
            Assert.IsTrue(seen.Add(id), $"{round}라운드에 '{id}'가 다시 나왔다");
        }
    }

    [Test]
    public void 같은_판_같은_라운드면_같은_페르소나다()
    {
        Assert.AreEqual(
            AiJudgePersonas.ForRound(777u, 2).Id,
            AiJudgePersonas.ForRound(777u, 2).Id);
    }

    [Test]
    public void 판정_서버와_id_와_순서가_같다()
    {
        string path = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "..", "AiService", "personas.py"));
        if (!File.Exists(path))
        {
            Assert.Ignore($"판정 서버 소스가 없습니다: {path}");
        }

        MatchCollection matches = Regex.Matches(File.ReadAllText(path), "\"id\":\\s*\"([a-z]+)\"");
        var serverIds = new List<string>();
        foreach (Match match in matches) serverIds.Add(match.Groups[1].Value);

        var clientIds = new List<string>();
        foreach (AiJudgePersonas.Persona persona in AiJudgePersonas.List) clientIds.Add(persona.Id);

        CollectionAssert.AreEqual(serverIds, clientIds,
            "AiService/personas.py 와 AiJudgePersonas.cs 의 id 목록이 다르다");
    }
}
