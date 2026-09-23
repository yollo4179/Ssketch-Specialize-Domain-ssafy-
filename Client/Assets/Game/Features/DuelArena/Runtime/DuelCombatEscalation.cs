using UnityEngine;

/// <summary>
/// 결투가 길어질수록 맨손 타격이 세지고, 기절시킨 순간 더 높이 띄우게 하는 배율입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>왜 필요한가.</b> 맨손 밀침은 1.2m/s 인데 걷기가 4m/s 입니다. 넉백은 피격자의 입력
/// 위에 더해지므로(<c>CharacterMotor</c>의 <c>horizontal + _externalVelocity</c>),
/// 맞은 쪽이 걸어 나오면 밀림이 그대로 상쇄됩니다. 피격 경직은 조작감을 해쳐 넣지
/// 않기로 했으므로, 대신 <b>시간이 갈수록 밀침을 키워</b> 장외가 성립하게 합니다.
/// </para>
/// <para>
/// <b>넘어야 하는 문턱이 있습니다.</b> 감쇠가 D 일 때 넉백 이동은 P²/(2D) 이고, 맞은
/// 쪽이 속도 w 로 되걸어 오면 순 이동은 P(P-2w)/(2D) 입니다. 즉 <b>P 가 상대 이동속도의
/// 2배를 넘어야</b> 비로소 순 이동이 생깁니다 — 걷기 4m/s 면 8, 달리기 7m/s 면 14.
/// 이 문턱은 감쇠와 무관하며, 감쇠는 <b>얼마나 멀리</b> 가는지만 정합니다. 시작값을
/// 문턱보다 한참 아래로 잡으면 초반 내내 아무 일도 일어나지 않습니다.
/// </para>
/// <para>
/// <b>기절 순간의 띄우기가 실제 결정타입니다.</b> 띄우면 공중 가속(8m/s²)이 지상
/// 가속(12m/s²)보다 낮아 되걸어 나올 수 없고, <c>StunnableActor.ApplyMotorBlast</c> 가
/// 착지할 때까지 조작을 막습니다. 경직 없이 경직과 같은 효과를 내는 자리입니다.
/// </para>
/// <para>
/// <b>결투장 밖에서는 꺼져 있습니다.</b> 맨손 타격은 밤 페이즈와 공용이라, 켜진 채로
/// 씬을 넘어가면 밤에 주먹이 점점 세집니다. <see cref="Reset"/> 을
/// <c>DuelArenaStage.Close</c> 가 반드시 부릅니다. 꺼져 있을 때의 값은 배율 1 · 띄우기 0
/// 이라, 누가 부르지 않아도 기존 동작 그대로입니다.
/// </para>
/// <para>
/// 곱해지는 것은 <b>맨손뿐</b>입니다. 방망이·권총 등 무기 넉백은
/// <c>CatalogWeaponDamage</c> 소관이라 여기서 건드리지 않습니다.
/// </para>
/// </remarks>
public static class DuelCombatEscalation
{
    private static float _elapsedSeconds;
    private static float _rampSeconds;
    private static float _pushSpeedStart;
    private static float _pushSpeedEnd;
    private static float _launchSpeedStart;
    private static float _launchSpeedEnd;

    /// <summary>결투가 진행 중입니까. 꺼져 있으면 평소 수치를 씁니다.</summary>
    public static bool IsActive { get; private set; }

    /// <summary>경과를 0~1 로 정규화한 값입니다. 화면 표시가 필요하면 이것을 씁니다.</summary>
    public static float Progress =>
        !IsActive ? 0f
        : _rampSeconds <= 0f ? 1f
        : Mathf.Clamp01(_elapsedSeconds / _rampSeconds);

    /// <summary>
    /// <see cref="BareHandAttack.PushStrength"/> 에 곱할 배율입니다. 꺼져 있으면 1 입니다.
    /// </summary>
    public static float PushScale
    {
        get
        {
            if (!IsActive) return 1f;

            float speed = Mathf.Lerp(_pushSpeedStart, _pushSpeedEnd, Progress);
            return speed / BareHandAttack.PushStrength;
        }
    }

    /// <summary>
    /// 기절시킨 순간 위로 더할 속도(m/s)입니다. 꺼져 있으면 0 이라 띄우지 않습니다.
    /// </summary>
    public static float LaunchSpeed =>
        !IsActive ? 0f : Mathf.Lerp(_launchSpeedStart, _launchSpeedEnd, Progress);

    /// <summary>결투 시작과 함께 켭니다.</summary>
    public static void Begin(DuelArenaConfig config)
    {
        if (config == null)
        {
            Reset();
            return;
        }

        _rampSeconds = config.EscalationSeconds;
        _pushSpeedStart = config.PushSpeedStart;
        _pushSpeedEnd = config.PushSpeedEnd;
        _launchSpeedStart = config.LaunchSpeedStart;
        _launchSpeedEnd = config.LaunchSpeedEnd;
        _elapsedSeconds = 0f;
        IsActive = true;
    }

    /// <summary>
    /// 결투 진행 시간을 흘립니다. <c>DuelArenaStage.Tick</c> 이 부릅니다.
    /// </summary>
    /// <remarks>
    /// 동시 장외로 판을 다시 세울 때(<c>DuelArenaBout.Reset</c>)는 <b>되감지 않습니다</b>.
    /// 이미 한 번 결판이 안 난 판이라, 경과를 0 으로 돌리면 같은 교착이 처음부터
    /// 반복됩니다. 다시 세운 판은 세진 상태로 시작해 빨리 끝나는 편이 낫습니다.
    /// </remarks>
    public static void Tick(float deltaSeconds)
    {
        if (!IsActive || deltaSeconds <= 0f) return;

        _elapsedSeconds += deltaSeconds;
    }

    /// <summary>결투가 끝나면 끕니다. 부르지 않으면 밤 페이즈까지 따라갑니다.</summary>
    public static void Reset()
    {
        IsActive = false;
        _elapsedSeconds = 0f;
        _rampSeconds = 0f;
        _pushSpeedStart = 0f;
        _pushSpeedEnd = 0f;
        _launchSpeedStart = 0f;
        _launchSpeedEnd = 0f;
    }
}
