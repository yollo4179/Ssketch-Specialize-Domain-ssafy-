using UnityEngine;

[CreateAssetMenu(
    fileName = "PhaseConfig",
    menuName = "Game/Match/Phase Config")]
/// <summary>
/// 페이즈 길이와 매치 라운드 수처럼 기획이 직접 조정해야 하는 값을 모아 둔 설정 데이터입니다.
///
/// <para>
/// <b>주의 — 이 에셋은 방에 들어가서 하는 멀티플레이에는 영향을 주지 않습니다.</b>
/// 그때는 C++ 서버가 페이즈 길이의 주인이고(<c>GameLoopService.h</c>의 상수 4개),
/// 클라이언트는 2904에서 받은 남은 초를 그대로 셉니다. 이 에셋이 실제로 쓰이는 곳은
/// 둘뿐입니다.
/// </para>
/// <list type="number">
///   <item>오프라인·단독 씬 — <see cref="PhaseController"/>가 이 값으로 타이머를 돕니다.</item>
///   <item>구형 서버 fallback(Unity 호스트 권위) — <c>InGameEntryPoint.ResolveHostPhaseSeconds</c>가
///         이 값으로 계산해 방 전체에 알립니다.</item>
/// </list>
/// <para>
/// 세 경로를 한 장으로 본 표는 <c>Client/Docs/Project/Dev/PHASE_TIMING.md</c>에 있습니다.
/// "인스펙터에서 60초로 바꿨는데 게임은 그대로다"라는 증상은 거의 항상 서버 상수를
/// 고치고 서버를 다시 빌드하지 않은 것입니다.
/// </para>
///
/// 이전에는 <see cref="PhaseController"/>가 런타임에 스스로 생성되는 싱글턴이라
/// 직렬화 필드에 접근할 방법이 아예 없었고(에셋도 프리팹도 없었음), 라운드 수나 페이즈
/// 시간을 바꾸려면 코드를 고쳐야 했습니다. PlayerMovementConfig/PlayerInputConfig와 같은
/// 패턴으로 빼내 인스펙터에서 조정할 수 있게 합니다.
///
/// 값의 근거는 완전판 기획서입니다 — §2 페이즈 비율 2:3:1, §7.3 기준값 60초,
/// 기본 3라운드(방 생성 옵션 1/3/5라운드).
/// </summary>
public sealed class PhaseConfig : ScriptableObject
{
    [Header("Timing (완전판 §7.3: 절대 시간 = 비율 × 기준값)")]
    [SerializeField, Min(1f)] private float _baseSecondsPerRatioUnit = 60f;

    [Header("Phase ratio (완전판 §2: 점심 2 / 저녁 3 / 아침 1)")]
    [SerializeField, Min(1)] private int _dayRatio = 2;
    [SerializeField, Min(1)] private int _nightRatio = 3;
    [SerializeField, Min(1)] private int _morningRatio = 1;

    [Header("Match (기본 3라운드, 방 생성 옵션 1/3/5라운드)")]
    [SerializeField, Min(1)] private int _totalRounds = MatchDirector.DefaultTotalRounds;

    public float BaseSecondsPerRatioUnit => _baseSecondsPerRatioUnit;
    public int DayRatio => _dayRatio;
    public int NightRatio => _nightRatio;
    public int MorningRatio => _morningRatio;
    public int TotalRounds => _totalRounds;
}
