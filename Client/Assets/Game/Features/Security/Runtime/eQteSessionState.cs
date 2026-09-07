/// <summary>QTE 한 판의 진행 상태입니다.</summary>
public enum eQteSessionState : byte
{
    /// <summary>시작 전이거나 끝나고 정리된 상태입니다.</summary>
    Idle = 0,

    /// <summary>입력을 받는 중입니다.</summary>
    Running = 1,

    /// <summary>모든 단계를 통과했습니다.</summary>
    Succeeded = 2,

    /// <summary>플레이어가 스스로 그만뒀거나 외부(기절 등)가 중단시켰습니다.</summary>
    Cancelled = 3
}

/// <summary>키 하나를 눌렀을 때 무슨 일이 일어났는지입니다.</summary>
public enum eQtePressResult : byte
{
    /// <summary>진행 중이 아니어서 무시했습니다.</summary>
    Ignored = 0,

    /// <summary>맞았고 아직 남았습니다.</summary>
    Correct = 1,

    /// <summary>틀렸습니다. 규칙대로 처음부터 다시 시작했습니다.</summary>
    Wrong = 2,

    /// <summary>이번 단계를 끝냈고 다음 단계로 넘어갔습니다(탈옥 전용).</summary>
    StageCleared = 3,

    /// <summary>마지막 단계까지 끝냈습니다.</summary>
    Completed = 4
}
