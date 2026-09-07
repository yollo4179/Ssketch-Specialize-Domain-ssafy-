/// <summary>
/// 지금 어떤 원장과 확정자를 쓰는지 한곳에서 정합니다.
///
/// 그림을 다루는 곳(플레이어 상호작용, 집, 페이즈 종료)이 각자 원장을 만들면 확정
/// 주체가 여럿이 됩니다. CHS-028이 "단일 host writer"를 요구하는 이유이므로, 인스턴스를
/// 여기 하나만 둡니다.
///
/// 와이어가 붙으면 부트스트랩에서 <see cref="SetAuthority"/>로 호스트 확정 구현을
/// 끼웁니다. 이 파일 밖은 고치지 않아도 됩니다.
/// </summary>
public static class PaintingAuthorityService
{
    private static PaintingLedger _ledger;
    private static IPaintingAuthority _authority;

    /// <summary>확정된 사실을 보관하는 원장입니다.</summary>
    public static PaintingLedger Ledger => _ledger ?? (_ledger = new PaintingLedger());

    /// <summary>명령을 보내는 곳입니다. 설정하지 않으면 로컬 임시 구현을 씁니다.</summary>
    public static IPaintingAuthority Authority =>
        _authority ?? (_authority = new LocalPaintingAuthority(Ledger));

    /// <summary>호스트/서버 확정 구현으로 교체합니다.</summary>
    public static void SetAuthority(IPaintingAuthority authority)
    {
        _authority = authority;
    }

    /// <summary>씬을 벗어나거나 매치를 다시 시작할 때 원장을 비웁니다.</summary>
    public static void Reset()
    {
        _ledger?.Clear();
        _ledger = null;
        _authority = null;
    }
}
