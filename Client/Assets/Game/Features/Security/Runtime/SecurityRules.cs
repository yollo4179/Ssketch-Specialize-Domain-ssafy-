/// <summary>
/// 잠금장치와 QTE의 확정 수치입니다.
///
/// 출처를 밝혀 둡니다 — 이 값들은 <c>SSketch_요구사항_기능명세서</c>의 "수치 TBD" 시트에서
/// <b>확정</b>으로 표시된 것이고, 임의로 정한 값이 아닙니다.
///
/// <list type="bullet">
///   <item>CHS-016 자물쇠 — 5초 이내, 실패 시 처음부터 재시도</item>
///   <item>CHS-017 도어락 — 3초 이내, 자물쇠보다 높은 난이도</item>
///   <item>PEN-007 탈옥 — 3초 이내 입력을 3회 연속, 한 번이라도 실패하면 처음부터</item>
///   <item>수치 TBD — 키 풀은 <c>q w e r a s d f</c> 8개, 시퀀스 길이 10자</item>
///   <item>난이도 서열 — 탈옥 &gt; 도어락 &gt; 자물쇠</item>
/// </list>
///
/// 난이도 차이를 "제한 시간"으로만 표현합니다. 길이를 함께 늘리면 도어락이 자물쇠보다
/// 두 배 어려워져 서열이 아니라 벽이 됩니다 — 같은 길이를 더 짧은 시간에 치게 하는 쪽이
/// 서열을 만들면서도 조작감을 유지합니다.
///
/// 억지로 열기도 같은 서열을 따릅니다 — 자물쇠 1초, 도어락 2초. 등급이 높은 잠금장치가
/// <b>두 경로 모두</b>에서 더 버티므로, 방어 아이템의 등급 차이가 조용히 뚫든 시끄럽게
/// 뚫든 일관되게 드러납니다.
/// </summary>
public static class SecurityRules
{
    /// <summary>한 단계에서 입력해야 하는 키 개수입니다. 세 용도가 모두 같습니다.</summary>
    public const int SequenceLength = 10;

    /// <summary>CHS-016 — 자물쇠 제한 시간(초).</summary>
    public const float PadlockSeconds = 5f;

    /// <summary>CHS-017 — 도어락 제한 시간(초).</summary>
    public const float DoorlockSeconds = 3f;

    /// <summary>PEN-007 — 탈옥 제한 시간(초).</summary>
    public const float JailbreakSeconds = 3f;

    /// <summary>PEN-007 — 탈옥만 연속 3회입니다. 자물쇠·도어락은 1회입니다.</summary>
    public const int JailbreakStageCount = 3;

    public const int SingleStageCount = 1;

    /// <summary>CHS-018 — 자물쇠를 억지로 열 때 걸리는 시간(초).</summary>
    public const float PadlockForceOpenSeconds = 1f;

    /// <summary>CHS-018 — 도어락을 억지로 열 때 걸리는 시간(초).</summary>
    public const float DoorlockForceOpenSeconds = 2f;

    /// <summary>용도별 제한 시간입니다.</summary>
    public static float SecondsFor(eQtePurpose purpose)
    {
        switch (purpose)
        {
            case eQtePurpose.Padlock: return PadlockSeconds;
            case eQtePurpose.Doorlock: return DoorlockSeconds;
            case eQtePurpose.Jailbreak: return JailbreakSeconds;
            default: return DoorlockSeconds;
        }
    }

    /// <summary>용도별 연속 성공 횟수입니다.</summary>
    public static int StageCountFor(eQtePurpose purpose)
    {
        return purpose == eQtePurpose.Jailbreak
            ? JailbreakStageCount
            : SingleStageCount;
    }

    /// <summary>UI와 로그에 쓰는 사람이 읽는 이름입니다.</summary>
    public static string DisplayNameOf(eQtePurpose purpose)
    {
        switch (purpose)
        {
            case eQtePurpose.Padlock: return "자물쇠";
            case eQtePurpose.Doorlock: return "도어락";
            case eQtePurpose.Jailbreak: return "탈옥";
            default: return "잠금장치";
        }
    }
}
