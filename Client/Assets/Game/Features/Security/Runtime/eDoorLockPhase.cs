/// <summary>
/// 잠금장치를 상대하는 동안의 진행 단계입니다.
///
/// 기획 확정 흐름은 <b>접근 → 선택 → 결과</b>입니다. 잠금장치에 다가가면 두 선택지가
/// 주어지고, QTE에 실패하면 결과가 아니라 <b>선택 단계로 돌아옵니다</b>
/// ("맨 처음, 잠금장치에 접근했을 때처럼").
/// </summary>
public enum eDoorLockPhase : byte
{
    /// <summary>상대하고 있지 않습니다.</summary>
    Idle = 0,

    /// <summary>선택지를 보여 주는 중입니다 — QTE로 조용히 뚫기 / 억지로 열기.</summary>
    Choosing = 1,

    /// <summary>QTE를 수행하는 중입니다.</summary>
    Qte = 2
}
