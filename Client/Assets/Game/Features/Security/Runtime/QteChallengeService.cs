/// <summary>
/// 지금 어떤 <see cref="IQteChallengeSource"/>를 쓰는지 한곳에서 정합니다.
///
/// 문·탈옥 코드가 직접 발급자를 만들면 네트워크로 갈아탈 때 호출부를 전부 찾아 고쳐야
/// 합니다. 여기 한 줄만 바꾸도록 모아 둡니다.
/// </summary>
public static class QteChallengeService
{
    private static IQteChallengeSource _source;

    /// <summary>
    /// 현재 발급자입니다. 설정하지 않으면 임시 로컬 구현을 씁니다 —
    /// 네트워크 경로가 붙으면 부트스트랩에서 <see cref="SetSource"/>로 교체하십시오.
    /// </summary>
    public static IQteChallengeSource Source =>
        _source ?? (_source = new LocalQteChallengeSource());

    /// <summary>서버/호스트 발급 구현으로 교체합니다.</summary>
    public static void SetSource(IQteChallengeSource source)
    {
        _source = source;
    }

    /// <summary>씬을 벗어날 때 임시 구현이 남지 않게 되돌립니다.</summary>
    public static void Reset()
    {
        _source = null;
    }
}
