using System.Text;

/// <summary>
/// 방 제목 검증입니다. 서버 <c>Room::ValidateRoomTitle</c>과 <b>같은 판정</b>을 합니다.
/// </summary>
/// <remarks>
/// 서버가 어차피 다시 검사하므로 이것은 보안 장치가 아니라, 왕복 한 번을 아끼고
/// 사용자에게 즉시 알려 주기 위한 것입니다. 서버 규칙이 바뀌면 여기도 함께 고칩니다.
/// 규칙 출처: <c>Server/Server/Model/Room/Room.cpp</c>의 <c>ValidateRoomTitle</c>.
/// </remarks>
public static class RoomTitleValidator
{
    public enum Result
    {
        Success,
        Empty,
        TooLong,
        InvalidCharacter
    }

    public static Result Validate(string roomTitle)
    {
        string value = roomTitle ?? string.Empty;

        if (string.IsNullOrWhiteSpace(value))
            return Result.Empty;

        // 서버는 wstring 길이(문자 수)로 자르고, 와이어는 UTF-8 바이트 상한이 따로 있습니다.
        // 둘 중 하나라도 넘으면 거절되므로 양쪽을 다 봅니다.
        if (value.Length > LobbyProtocolLimits.MaximumTextLength ||
            Encoding.UTF8.GetByteCount(value) > LobbyProtocolLimits.MaximumRoomTitleBytes)
        {
            return Result.TooLong;
        }

        foreach (char character in value)
        {
            if (!IsAllowedCharacter(character))
                return Result.InvalidCharacter;
        }

        return Result.Success;
    }

    /// <summary>
    /// 영문 대소문자, 숫자, 한글 완성형·자모, 공백만 허용합니다.
    /// </summary>
    /// <remarks>
    /// 경계는 서버 <c>Room::ValidateRoomTitle</c>과 같은 코드포인트입니다.
    /// 완성형 <c>U+AC00</c>~<c>U+D7A3</c>('가'~'힣'), 자모 <c>U+1100</c>~<c>U+11FF</c>와
    /// 호환 자모 <c>U+3130</c>~<c>U+318F</c>. 서버 쪽을 고치면 여기도 함께 고칩니다.
    /// </remarks>
    private static bool IsAllowedCharacter(char character)
    {
        bool isEnglish =
            (character >= 'A' && character <= 'Z') ||
            (character >= 'a' && character <= 'z');
        bool isNumber = character >= '0' && character <= '9';
        bool isHangulSyllable = character >= '가' && character <= '힣';
        bool isHangulJamo =
            (character >= 'ᄀ' && character <= 'ᇿ') ||
            (character >= '㄰' && character <= '㆏');
        bool isSpace = character == ' ';

        return isEnglish || isNumber || isHangulSyllable || isHangulJamo || isSpace;
    }
}

/// <summary>
/// 방 비밀번호 검증입니다. 서버 <c>Room::ValidatePassword</c>와 같은 판정을 합니다.
/// 영문 대소문자와 숫자만 1~20자입니다.
/// </summary>
public static class RoomPasswordValidator
{
    /// <summary>
    /// TMP 입력 단계에서 서버가 허용하는 ASCII 영문/숫자만 통과시킵니다.
    /// 한글 IME 조합 결과를 비밀번호 필드에 넣지 않아 불필요한 마스킹 문자가
    /// 남는 현상도 함께 막습니다.
    /// </summary>
    public static char ValidateInputCharacter(string text, int charIndex, char addedChar) =>
        IsAsciiLetterOrDigit(addedChar) ? addedChar : '\0';

    public static bool IsValid(string password)
    {
        if (string.IsNullOrEmpty(password))
            return false;

        if (password.Length > LobbyProtocolLimits.MaximumTextLength ||
            Encoding.UTF8.GetByteCount(password) > LobbyProtocolLimits.MaximumPasswordBytes)
        {
            return false;
        }

        foreach (char character in password)
        {
            if (!IsAsciiLetterOrDigit(character))
                return false;
        }

        return true;
    }

    private static bool IsAsciiLetterOrDigit(char character) =>
        (character >= '0' && character <= '9') ||
        (character >= 'A' && character <= 'Z') ||
        (character >= 'a' && character <= 'z');
}
