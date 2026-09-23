using UnityEngine;

/// <summary>
/// 캐릭터가 걸은 <b>거리</b>에 맞춰 발소리를 냅니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>시간이 아니라 거리로 셉니다.</b> 0.4초마다 한 번 같은 식으로 재면 걸을 때와 뛸 때
/// 보폭이 같아져, 뛰는 사람이 미끄러지듯 보입니다. 거리로 세면 속도가 빨라질수록 소리가
/// 저절로 촘촘해지므로 속도 구간마다 간격을 따로 맞출 필요가 없습니다.
/// </para>
/// <para>
/// <b>애니메이션 이벤트를 쓰지 않습니다.</b> 그쪽이 발이 땅에 닿는 순간과 정확히 맞지만,
/// 이 프로젝트의 캐릭터는 UnityChan·Synty 등 <b>남의 팩에서 온 클립</b>을 그대로 씁니다.
/// 클립마다 이벤트를 심으면 팩을 갱신할 때 전부 날아가고, 캐릭터를 늘릴 때마다 같은
/// 작업을 반복해야 합니다.
/// </para>
/// <para>
/// <b>내 캐릭터와 남의 캐릭터가 같은 코드를 씁니다.</b> 원격 캐릭터는 입력이 아니라
/// 스냅샷으로 움직이므로 <c>CharacterMotor</c> 의 속도나 <c>CharacterController.isGrounded</c>
/// 가 채워지지 않습니다(보간기가 transform 을 직접 씁니다). 그래서 어느 쪽이 움직였는지
/// 묻지 않고 <b>실제로 옮겨 간 거리</b>만 봅니다 — 호스트가 굴리는 몸이든, 보간되는
/// 몸이든 똑같이 들립니다. 밤에 남의 집에 들어가는 게임이라 <b>남의 발소리가 들리는
/// 것 자체가 규칙</b>입니다.
/// </para>
/// <para>
/// 소리는 <see cref="AudioManager.PlaySfxAt"/> 로 그 자리에서 냅니다. 거리 감쇠와 설정의
/// 효과음 볼륨은 믹서가 처리합니다 — <see cref="AudioSource"/> 를 직접 붙이면 그 둘을
/// 건너뜁니다(<see cref="WeaponAudio"/> 머리말과 같은 이유).
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class FootstepPlayer : MonoBehaviour
{
    [Tooltip("걸을 때 한 걸음의 거리(m)입니다. 이만큼 움직일 때마다 한 번 울립니다.")]
    [SerializeField, Min(0.1f)] private float _walkStride = 1.9f;

    [Tooltip("뛸 때 한 걸음의 거리(m)입니다. 사람은 뛰면 보폭도 함께 넓어집니다.")]
    [SerializeField, Min(0.1f)] private float _runStride = 2.6f;

    [Tooltip("이 속도(m/s)를 넘으면 뛰는 것으로 보고 뛰는 발소리를 냅니다.")]
    [SerializeField, Min(0.1f)] private float _runSpeedThreshold = 5.5f;

    /// <summary>
    /// 공중에 떠 있다고 보는 수직 속도(m/s)입니다.
    /// </summary>
    /// <remarks>
    /// <c>isGrounded</c> 를 보지 않는 이유는 머리말에 있습니다 — 원격 캐릭터에서는 그 값이
    /// 채워지지 않습니다. 대신 위아래로 빠르게 움직이는 동안은 발이 땅에 없다고 봅니다.
    /// 경사를 걸어 내려갈 때까지 막지 않도록 넉넉하게 둡니다.
    /// </remarks>
    [SerializeField, Min(0.1f)] private float _airborneVerticalSpeed = 4f;

    /// <summary>
    /// 한 프레임에 이만큼(m) 넘게 움직였으면 걸은 것이 아니라 <b>옮겨진 것</b>입니다.
    /// </summary>
    /// <remarks>
    /// 낙사 복귀는 마을 한가운데로 200m 를 한 번에 옮기고(<see cref="FallRecoveryZone"/>),
    /// 결투 탈락자는 관중석으로 올라갑니다. 그 거리를 그대로 누적하면 도착하자마자
    /// 발소리가 수십 번 몰아쳐 납니다. 누적을 지우고 넘어갑니다.
    /// </remarks>
    [SerializeField, Min(0.5f)] private float _teleportDistance = 3f;

    /// <summary>
    /// 풀숲 스침이 나는 간격(m)입니다. 걸음보다 길게 둡니다.
    /// </summary>
    /// <remarks>
    /// 걸음마다 울리면 발소리와 같은 순간에 겹쳐 한 덩어리로 들립니다. 두세 걸음에 한 번씩
    /// 나야 "헤치고 지나간다"로 들립니다.
    /// </remarks>
    [SerializeField, Min(0.5f)] private float _rustleStride = 3.4f;

    private Vector3 _lastPosition;
    private float _accumulated;
    private float _rustleAccumulated;
    private bool _hasLastPosition;

    private void OnEnable()
    {
        // 풀에서 다시 꺼내 쓰는 몸입니다(PoolableObject). 지난 판의 자리에서 이어 재면
        // 되살아나는 순간 그 거리만큼 발소리가 납니다.
        _lastPosition = transform.position;
        _accumulated = 0f;
        _rustleAccumulated = 0f;
        _hasLastPosition = true;
    }

    private void OnDisable() => _hasLastPosition = false;

    private void Update()
    {
        if (!_hasLastPosition)
        {
            _lastPosition = transform.position;
            _hasLastPosition = true;
            return;
        }

        Vector3 current = transform.position;
        Vector3 delta = current - _lastPosition;
        _lastPosition = current;

        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        if (delta.magnitude > _teleportDistance)
        {
            _accumulated = 0f;
            return;
        }

        if (Mathf.Abs(delta.y / deltaTime) > _airborneVerticalSpeed)
        {
            // 뛰어오르거나 떨어지는 중입니다. 착지음은 이 클래스가 내지 않습니다
            // (eSfxId 200 구간에 자리를 비워 두었습니다).
            _accumulated = 0f;
            return;
        }

        Vector3 flat = new Vector3(delta.x, 0f, delta.z);
        float distance = flat.magnitude;
        if (distance <= 0.0001f) return;

        float speed = distance / deltaTime;
        bool running = speed >= _runSpeedThreshold;
        float stride = running ? _runStride : _walkStride;

        _accumulated += distance;
        _rustleAccumulated += distance;
        if (_accumulated < stride) return;

        // 남은 거리를 버리지 않고 넘깁니다. 버리면 프레임이 튈 때마다 걸음이 조금씩
        // 밀려, 오래 걸을수록 발소리가 실제 이동보다 뒤처집니다.
        _accumulated -= stride;

        // 발밑을 물어보는 것은 <b>여기까지 온 뒤</b>입니다. 위의 순간이동·공중 가드보다
        // 뒤에 두어야 합니다 — 낙사 복귀로 200m 를 옮기는 프레임에 레이캐스트를 쏘면
        // 헛일이고, 실제로 한 걸음이 성립할 때만 비용을 씁니다.
        eFootstepSurface surface = FootstepSurface.Resolve(current, transform);

        Play(FootstepSurface.ToSfxId(surface, running), running, current);

        // 풀 위를 지나는 동안에는 발소리 위에 스침을 얹습니다. 걸음보다 긴 간격이라
        // 매번 나지는 않고, 판정은 방금 구한 표면을 다시 씁니다 — 이것 때문에 레이캐스트를
        // 한 번 더 쏘지 않습니다.
        if (surface != eFootstepSurface.Grass) { _rustleAccumulated = 0f; return; }
        if (_rustleAccumulated < _rustleStride) return;

        _rustleAccumulated -= _rustleStride;
        PlayOptional(eSfxId.PLAYER_FOLEY_GRASS_RUSTLE, current);
    }

    /// <summary>
    /// 있으면 내고, 없으면 <b>조용히 넘어갑니다</b>.
    /// </summary>
    /// <remarks>
    /// 발소리와 달리 대신 낼 소리가 없습니다. 스침이 없다고 발소리를 한 번 더 내면
    /// 그 걸음만 두 번 울립니다.
    /// </remarks>
    private static void PlayOptional(eSfxId id, Vector3 position)
    {
        GameInstance instance = GameInstance.Instance;
        AppServices services = instance != null ? instance.Services : null;
        if (services == null || !services.Audio.HasSfx(id)) return;

        services.Audio.PlaySfxAt(id, position);
    }

    /// <summary>
    /// 소리를 냅니다. 그 표면의 클립이 아직 없으면 <b>합성 기본음</b>으로 떨어집니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>표면 판정이 성공해도 소리가 없을 수 있습니다.</b> 202~209 는 표면별 번호인데,
    /// 클립은 음원 팩을 붙이는 대로 하나씩 채워집니다. 아직 빈 번호를 그대로 부르면
    /// <see cref="AudioManager"/>가 경고 한 줄을 남기고 <b>아무 소리도 나지 않습니다</b>.
    /// 그래서 있는지 먼저 묻고, 없으면 200·201 로 냅니다.
    /// </para>
    /// <para>
    /// 이 길이 실제로 쓰이는 곳은 세 가지입니다 — <b>지형이 없는 씬</b>(대기방·결투장),
    /// 지형이 있어도 <b>아는 레이어가 아닌 바닥</b>(집 안·다리·이젤 받침), 그리고
    /// <b>아직 클립을 안 넣은 표면</b>. 셋 다 "조용한 것보다 기본음이 낫다"가 답입니다.
    /// </para>
    /// <para>
    /// 서비스가 아직 없으면(부팅 전·단독 씬) 조용히 넘어갑니다. 소리 하나 때문에 이동이
    /// 막히는 쪽이 더 나쁩니다.
    /// </para>
    /// </remarks>
    private static void Play(eSfxId id, bool running, Vector3 position)
    {
        // UnityEngine.Object 는 파괴된 뒤에도 ?. 에 null 로 안 잡힙니다. 명시적으로 뺍니다.
        GameInstance instance = GameInstance.Instance;
        AppServices services = instance != null ? instance.Services : null;
        if (services == null) return;

        if (!services.Audio.HasSfx(id))
            id = running ? eSfxId.PLAYER_FOOTSTEP_RUN : eSfxId.PLAYER_FOOTSTEP_WALK;

        services.Audio.PlaySfxAt(id, position);
    }
}
