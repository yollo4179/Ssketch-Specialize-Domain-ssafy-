using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 라운드마다 뽑는 그림 주제(제시어)의 단어 목록입니다. 완전판 §2.1이 근거입니다 —
/// "주제: 접두사 + 접미사 (랜덤으로 정해집니다)".
///
/// 기획서가 "단어 pool이 존재하나, 아직은 확정되지 않았습니다"로 열어 둔 부분이라
/// 아래 목록은 <b>임시 pool</b>입니다. 확정되면 이 에셋의 값만 갈아끼우면 되고 코드는
/// 건드릴 필요가 없습니다.
///
/// 단어를 고르는 규칙 자체는 <see cref="RoundPrompt"/>에 있습니다 — 이 에셋은 데이터만
/// 들고 있습니다.
/// </summary>
[CreateAssetMenu(fileName = "PromptConfig", menuName = "Game/Drawing/Prompt Config")]
public sealed class PromptConfig : ScriptableObject
{
    [Header("접두사 (완전판 §2.1: 주제 = 접두사 + 접미사)")]
    [SerializeField]
    private string[] _prefixes =
    {
        "새콤한",
        "거대한",
        "우울한",
        "빛나는",
        "수줍은",
        "화가 난",
        "잠든",
        "춤추는",
        "낡은",
        "매콤한",
    };

    [Header("접미사")]
    [SerializeField]
    private string[] _suffixes =
    {
        "고양이",
        "우주선",
        "찻잔",
        "탐정",
        "해파리",
        "등대",
        "로봇",
        "사과",
        "기사",
        "구름",
    };

    public IReadOnlyList<string> Prefixes => _prefixes;

    public IReadOnlyList<string> Suffixes => _suffixes;
}
