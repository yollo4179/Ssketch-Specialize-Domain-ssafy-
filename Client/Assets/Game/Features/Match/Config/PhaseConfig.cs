using UnityEngine;

[CreateAssetMenu(
    fileName = "PhaseConfig",
    menuName = "Game/Match/Phase Config")]
/// <summary>
/// 페이즈 길이와 매치 라운드 수처럼 기획이 직접 조정해야 하는 값을 모아 둔 설정 데이터입니다.
///
/// 이전에는 <see cref="PhaseController"/>가 런타임에 스스로 생성되는 싱글턴이라
/// 직렬화 필드에 접근할 방법이 아예 없었고(에셋도 프리팹도 없었음), 라운드 수나 페이즈
/// 시간을 바꾸려면 코드를 고쳐야 했습니다. PlayerMovementConfig/PlayerInputConfig와 같은
/// 패턴으로 빼내 인스펙터에서 조정할 수 있게 합니다.
///
/// 값의 근거는 완전판 기획서입니다 — §2 페이즈 비율 2:3:1, §7.3 기준값 60초,
/// §2 기본 3라운드(옵션 5라운드).
/// </summary>
public sealed class PhaseConfig : ScriptableObject
{
    [Header("Timing (완전판 §7.3: 절대 시간 = 비율 × 기준값)")]
    [SerializeField, Min(1f)] private float _baseSecondsPerRatioUnit = 60f;

    [Header("Phase ratio (완전판 §2: 점심 2 / 저녁 3 / 아침 1)")]
    [SerializeField, Min(1)] private int _dayRatio = 2;
    [SerializeField, Min(1)] private int _nightRatio = 3;
    [SerializeField, Min(1)] private int _morningRatio = 1;

    [Header("Match (완전판 §2: 기본 3라운드, 옵션 5라운드)")]
    [SerializeField, Min(1)] private int _totalRounds = MatchDirector.DefaultTotalRounds;

    public float BaseSecondsPerRatioUnit => _baseSecondsPerRatioUnit;
    public int DayRatio => _dayRatio;
    public int NightRatio => _nightRatio;
    public int MorningRatio => _morningRatio;
    public int TotalRounds => _totalRounds;
}
