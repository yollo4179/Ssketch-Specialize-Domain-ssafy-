using System.Collections.Generic;

/// <summary>
/// AI 평가자 페르소나 10명의 id 와 화면 이름입니다. 채점 기준과 말투는 판정 서버
/// (<c>AiService/personas.py</c>)에 있고, <b>id 와 순서가 그쪽과 같아야 합니다</b>.
/// </summary>
/// <remarks>
/// <para>
/// 라운드마다 한 명이 그 라운드 그림을 모두 채점합니다 — 같은 라운드 안에서 기준이
/// 다르면 공정하지 않습니다.
/// </para>
/// <para>
/// 누가 채점할지는 <b>판 씨앗으로 계산</b>합니다(<see cref="ForRound"/>). 호스트만
/// 판정하지만 모든 클라이언트가 같은 계산으로 같은 페르소나를 알게 되므로, 결과 화면에
/// 이름을 띄우는 데 새 패킷이 필요 없습니다. 판 씨앗으로 순서를 섞어 라운드 순서대로
/// 꺼내므로 한 판 안에서 같은 페르소나가 다시 나오지 않습니다(10라운드까지).
/// </para>
/// </remarks>
public static class AiJudgePersonas
{
    public readonly struct Persona
    {
        public Persona(string id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
        }

        /// <summary>판정 서버에 보내는 id 입니다.</summary>
        public string Id { get; }

        /// <summary>결과 화면에 쓰는 이름입니다.</summary>
        public string DisplayName { get; }
    }

    private static readonly Persona[] All =
    {
        new Persona("critic", "깐깐한 평론가"),
        new Persona("kind", "다정한 선생님"),
        new Persona("zen", "여백의 선비"),
        new Persona("color", "색깔 요정"),
        new Persona("adjective", "형용사 탐정"),
        new Persona("abstract", "추상화 큐레이터"),
        new Persona("realist", "사실주의 장인"),
        new Persona("comedian", "개그 심사위원"),
        new Persona("storyteller", "동화 작가"),
        new Persona("robot", "채점 로봇 R-5"),
    };

    public static IReadOnlyList<Persona> List => All;

    /// <summary>이 판, 이 라운드를 채점할 페르소나입니다. 같은 입력이면 누가 계산해도 같습니다.</summary>
    /// <param name="matchSeed">판마다 서버가 정한 씨앗(<c>WorldSeed.Current</c>).</param>
    /// <param name="roundNumber">1부터 시작하는 라운드 번호.</param>
    public static Persona ForRound(uint matchSeed, int roundNumber)
    {
        // 주제 명사와 같은 섞기를 쓰되, 씨앗을 비틀어 명사 순서와 엮이지 않게 합니다.
        int index = RoundPrompt.SuffixIndexForRound(
            unchecked(matchSeed ^ 0x9E3779B9u), roundNumber, All.Length);
        return All[index];
    }
}
