using System;
using System.Text;

public static class NicknameValidator
{
    public const int MinimumLength = 2;
    public const int MaximumLength = 8;
    private const string HangulInitials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

    public static bool TryValidate(string nickname, out string error)
    {
        if (string.IsNullOrWhiteSpace(nickname))
        {
            error = "닉네임을 입력해 주세요.";
            return false;
        }

        string trimmed = nickname.Trim();
        if (!string.Equals(nickname, trimmed, StringComparison.Ordinal))
        {
            error = "닉네임에는 영문, 숫자, 한글만 사용할 수 있습니다.";
            return false;
        }

        if (trimmed.Length < MinimumLength || trimmed.Length > MaximumLength)
        {
            error = $"닉네임은 {MinimumLength}~{MaximumLength}자로 입력해 주세요.";
            return false;
        }

        foreach (char character in trimmed)
        {
            if (!IsAllowedCharacter(character))
            {
                error = "닉네임에는 영문, 숫자, 한글만 사용할 수 있습니다.";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    public static bool IsAllowedCharacter(char character) =>
        character >= 'A' && character <= 'Z' ||
        character >= 'a' && character <= 'z' ||
        character >= '0' && character <= '9' ||
        character >= '\uAC00' && character <= '\uD7A3' ||
        HangulInitials.IndexOf(character) >= 0 ||
        character >= '\u1100' && character <= '\u1112';

    public static string Sanitize(string nickname)
    {
        if (string.IsNullOrEmpty(nickname))
            return string.Empty;

        StringBuilder builder = new StringBuilder(MaximumLength);
        foreach (char character in nickname)
        {
            if (!IsAllowedCharacter(character))
                continue;

            builder.Append(character);
            if (builder.Length == MaximumLength)
                break;
        }

        return builder.ToString();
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
