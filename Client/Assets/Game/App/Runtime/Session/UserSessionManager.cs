using System;

/// <summary>
/// 로그인한 나 자신의 정보를 들고 있습니다.
///
/// <c>PACKET_SPEC.md</c> §3의 <c>LoginResponse.playerIdentifier</c>가 <b>수신자 자신의 ID</b>이고,
/// 대기실에서 "어느 슬롯이 나인가", "내가 방장인가"를 판정하는 유일한 근거입니다. 그래서 방
/// 관련 코드가 각자 응답을 뒤지지 않도록 여기 한 곳에 보관합니다.
///
/// 연결이 끊기면 세션은 무효가 되므로 <see cref="Clear"/>로 비웁니다 — 재접속 정책이 정해지기
/// 전까지는 "끊기면 다시 로그인"이 기본 동작입니다.
/// </summary>
public sealed class UserSessionManager
{
    public bool IsLoggedIn { get; private set; }

    /// <summary>서버가 부여한 내 PlayerId입니다. 로그인 전에는 0입니다.</summary>
    public ulong PlayerId { get; private set; }

    /// <summary>로그인에 사용한 닉네임입니다.</summary>
    public string Nickname { get; private set; } = string.Empty;

    /// <summary>로그인 상태가 바뀔 때 발생합니다(로그인 성공 / 세션 무효화).</summary>
    public event Action Changed;

    public void SetLoggedIn(ulong playerId, string nickname)
    {
        IsLoggedIn = true;
        PlayerId = playerId;
        Nickname = nickname ?? string.Empty;
        Changed?.Invoke();
    }

    public void Clear()
    {
        if (!IsLoggedIn && PlayerId == 0UL && Nickname.Length == 0)
        {
            return;
        }

        IsLoggedIn = false;
        PlayerId = 0UL;
        Nickname = string.Empty;
        Changed?.Invoke();
    }

    /// <summary>그 PlayerId가 나인지 판정합니다. 참가자 목록 렌더링이 이걸 씁니다.</summary>
    public bool IsMe(ulong playerId) => IsLoggedIn && playerId == PlayerId;
}
