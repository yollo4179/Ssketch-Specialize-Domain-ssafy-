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
