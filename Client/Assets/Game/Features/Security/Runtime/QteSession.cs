using System.Collections.Generic;

/// <summary>
/// QTE 한 판의 상태기계입니다. 자물쇠·도어락·탈옥이 모두 이걸 씁니다.
///
/// <b>UnityEngine에 의존하지 않습니다.</b> 시간은 호출자가 넘겨 주고 입력은
/// <see cref="Press"/>로 들어오므로, 프레임 없이 EditMode 테스트로 규칙을 그대로
/// 검증할 수 있습니다. 키보드를 읽는 일은 <see cref="QteRunner"/>가 맡습니다.
///
/// 규칙(전부 확정 사항):
/// <list type="bullet">
///   <item>주어진 키를 <b>순서대로</b> 누른다.</item>
///   <item>틀리거나 제한 시간을 넘기면 <b>처음부터</b> 다시 한다 (CHS-016, PEN-007).</item>
///   <item>탈옥만 3단계를 <b>연속</b>으로 통과해야 하며, 한 번이라도 실패하면
///         1단계로 되돌아간다 (PEN-007).</item>
/// </list>
///
/// "처음부터"의 범위를 단계가 아니라 <b>챌린지 전체</b>로 잡은 것은 PEN-007이
/// "한 번이라도 실패하면 처음부터"라고 명시했기 때문입니다. 자물쇠·도어락은 단계가
/// 하나뿐이라 두 해석이 같은 동작이 됩니다.
/// </summary>
public sealed class QteSession
{
    private QteChallenge _challenge;
    private float _stageStartedAt;

    public eQteSessionState State { get; private set; } = eQteSessionState.Idle;

    /// <summary>지금 몇 번째 단계인지입니다(0부터).</summary>
    public int StageIndex { get; private set; }

    /// <summary>이번 단계에서 몇 글자를 맞췄는지입니다.</summary>
    public int InputIndex { get; private set; }

    /// <summary>처음부터 다시 시작한 횟수입니다. 화면 연출과 로그에 씁니다.</summary>
    public int RestartCount { get; private set; }

    public QteChallenge Challenge => _challenge;

    public bool IsRunning => State == eQteSessionState.Running;

    /// <summary>이번 단계의 키 시퀀스입니다. 진행 중이 아니면 null입니다.</summary>
    public IReadOnlyList<eQteKey> CurrentKeys =>
        IsRunning ? _challenge.KeysOf(StageIndex) : null;

    /// <summary>지금 눌러야 하는 키입니다. 진행 중이 아니면 의미가 없습니다.</summary>
    public eQteKey ExpectedKey => _challenge.KeysOf(StageIndex)[InputIndex];

    /// <summary>이번 단계에 남은 시간(초)입니다. 0 아래로 내려가지 않습니다.</summary>
    public float RemainingSeconds(float now)
    {
        if (!IsRunning)
        {
            return 0f;
        }

        float remaining = _challenge.StageSeconds - (now - _stageStartedAt);
        return remaining > 0f ? remaining : 0f;
    }

    /// <summary>0~1 진행률입니다. 남은 시간 게이지에 씁니다.</summary>
    public float RemainingRatio(float now)
    {
        if (!IsRunning)
        {
            return 0f;
        }

        return RemainingSeconds(now) / _challenge.StageSeconds;
    }

    public void Begin(QteChallenge challenge, float now)
    {
        _challenge = challenge;
        State = eQteSessionState.Running;
        StageIndex = 0;
        InputIndex = 0;
        RestartCount = 0;
        _stageStartedAt = now;
    }

    /// <summary>플레이어가 그만두거나 기절 등으로 중단됐습니다.</summary>
    public void Cancel()
    {
        if (State != eQteSessionState.Running)
        {
            return;
        }

        State = eQteSessionState.Cancelled;
    }

    /// <summary>성공·취소 뒤 상태를 비웁니다.</summary>
    public void Reset()
    {
        _challenge = null;
        State = eQteSessionState.Idle;
        StageIndex = 0;
        InputIndex = 0;
        RestartCount = 0;
    }

    /// <summary>
    /// 제한 시간을 넘겼는지 확인합니다. 매 프레임 호출합니다.
    /// 시간 초과는 오답과 같은 처리 — 처음부터 다시입니다.
    /// </summary>
    /// <returns>이번 호출에서 시간 초과로 되돌아갔으면 true입니다.</returns>
    public bool Tick(float now)
    {
        if (!IsRunning)
        {
            return false;
        }

        if (now - _stageStartedAt < _challenge.StageSeconds)
        {
            return false;
        }

        RestartFromBeginning(now);
        return true;
    }

    /// <summary>키 하나를 입력합니다.</summary>
    public eQtePressResult Press(eQteKey key, float now)
    {
        if (!IsRunning)
        {
            return eQtePressResult.Ignored;
        }

        // 누른 시점이 이미 시간 초과였다면 그 입력은 없던 것으로 봅니다 —
        // Tick과 Press의 호출 순서에 따라 결과가 달라지면 안 됩니다.
        if (Tick(now))
        {
            return eQtePressResult.Wrong;
        }

        if (key != ExpectedKey)
        {
            RestartFromBeginning(now);
            return eQtePressResult.Wrong;
        }

        InputIndex++;

        if (InputIndex < _challenge.KeysOf(StageIndex).Count)
        {
            return eQtePressResult.Correct;
        }

        // 이번 단계를 끝냈습니다.
        StageIndex++;
        InputIndex = 0;

        if (StageIndex >= _challenge.StageCount)
        {
            StageIndex = _challenge.StageCount - 1;
            State = eQteSessionState.Succeeded;
            return eQtePressResult.Completed;
        }

        // 다음 단계는 제한 시간을 새로 받습니다(PEN-007의 "3초 이내 … 3회 연속").
        _stageStartedAt = now;
        return eQtePressResult.StageCleared;
    }

    private void RestartFromBeginning(float now)
    {
        StageIndex = 0;
        InputIndex = 0;
        RestartCount++;
        _stageStartedAt = now;
    }
}
