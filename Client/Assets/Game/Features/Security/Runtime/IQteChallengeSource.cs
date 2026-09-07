/// <summary>
/// QTE 시퀀스를 발급하는 쪽입니다.
///
/// <b>계약상 실제 발급자는 호스트/서버입니다.</b> 이 인터페이스를 둔 이유는, 네트워크
/// 경로가 붙기 전까지 로컬 구현으로 게임을 돌려 보되 그때 문·탈옥 코드를 고치지 않기
/// 위해서입니다. 와이어가 붙으면 <see cref="LocalQteChallengeSource"/> 자리에
/// "서버가 보낸 <c>QteChallengeChange</c>를 그대로 돌려주는" 구현을 끼우면 됩니다.
/// </summary>
public interface IQteChallengeSource
{
    /// <summary>용도에 맞는 챌린지를 하나 발급합니다.</summary>
    QteChallenge Issue(eQtePurpose purpose);
}
