/// <summary>
/// QTE에 쓰이는 키입니다. 확정 규칙의 <c>q w e r a s d f</c> 8개뿐입니다.
///
/// <b>UnityEngine에 의존하지 않습니다.</b> 실제 키보드 <c>Key</c>로의 변환은 입력을 읽는
/// <see cref="QteRunner"/>에서만 합니다 — 시퀀스는 호스트/서버가 발급해 와이어로 넘어오는
/// 값이라(합의: 키 시퀀스 생성 주체는 호스트/서버), 장치 타입에 묶이면 안 됩니다.
///
/// 값은 와이어에 실릴 수 있으므로 <b>바꾸지 마십시오.</b> 서버가 보내는
/// <c>QteChallengeChange.keys</c>가 이 정수와 대응합니다.
/// </summary>
public enum eQteKey : byte
{
    Q = 0,
    W = 1,
    E = 2,
    R = 3,
    A = 4,
    S = 5,
    D = 6,
    F = 7
}

/// <summary>키 풀과 표시 문자를 다루는 도우미입니다.</summary>
public static class QteKeys
{
    /// <summary>확정 키 풀 8개입니다. 순서를 바꾸면 와이어 정수의 의미가 달라집니다.</summary>
    public static readonly eQteKey[] Pool =
    {
        eQteKey.Q, eQteKey.W, eQteKey.E, eQteKey.R,
        eQteKey.A, eQteKey.S, eQteKey.D, eQteKey.F
    };

    public const int PoolSize = 8;

    /// <summary>화면에 그대로 찍는 한 글자입니다.</summary>
    public static string ToDisplay(eQteKey key)
    {
        switch (key)
        {
            case eQteKey.Q: return "Q";
            case eQteKey.W: return "W";
            case eQteKey.E: return "E";
            case eQteKey.R: return "R";
            case eQteKey.A: return "A";
            case eQteKey.S: return "S";
            case eQteKey.D: return "D";
            case eQteKey.F: return "F";
            default: return "?";
        }
    }

    /// <summary>와이어에서 온 정수가 실제로 정의된 키인지 확인합니다.</summary>
    public static bool IsDefined(byte value) => value < PoolSize;
}
