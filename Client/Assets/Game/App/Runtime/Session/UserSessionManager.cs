using System;
using System.Text;

public static class NicknameValidator
{
    public static bool TryValidate(string nickname, out string error)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            error = "닉네임을 입력해 주세요.";
            return false;
        }

        string trimmed = nickname.Trim();
        if (trimmed.Length > LobbyProtocolLimits.MaximumTextLength ||
            Encoding.UTF8.GetByteCount(trimmed) > LobbyProtocolLimits.MaximumNicknameBytes)
        {
            error = "닉네임은 한글/영문 모두 최대 20자입니다.";
            return false;
        }

        foreach (char character in trimmed)
        {
            if (char.IsControl(character))
            {
                error = "닉네임에는 제어 문자를 사용할 수 없습니다.";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }
}

/// <summary>현재 로그인한 사용자의 서버 세션 정보를 앱 수명 동안 보관합니다.</summary>
public sealed class UserSessionManager
{
    public bool IsLoggedIn { get; private set; }
    public ulong PlayerId { get; private set; }
    public string Nickname { get; private set; } = string.Empty;

    // 기존 시작 화면/대기실 코드가 순차적으로 이관될 수 있도록 이름 호환성을 유지한다.
    public bool IsAuthenticated => IsLoggedIn;
    public ulong PlayerIdentifier => PlayerId;

    public event Action Changed;

    public void SetLoggedIn(ulong playerId, string nickname)
    {
        if (playerId == 0UL)
            throw new ArgumentOutOfRangeException(nameof(playerId));
        if (!NicknameValidator.TryValidate(nickname, out string error))
            throw new ArgumentException(error, nameof(nickname));

        IsLoggedIn = true;
        PlayerId = playerId;
        Nickname = nickname.Trim();
        Changed?.Invoke();
    }

    public void Begin(ulong playerIdentifier, string nickname) =>
        SetLoggedIn(playerIdentifier, nickname);

    public void Clear()
    {
        if (!IsLoggedIn && PlayerId == 0UL && Nickname.Length == 0)
            return;

        IsLoggedIn = false;
        PlayerId = 0UL;
        Nickname = string.Empty;
        Changed?.Invoke();
    }

    public bool IsMe(ulong playerId) => IsLoggedIn && playerId == PlayerId;
}
