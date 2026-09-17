using UnityEngine;

/// <summary>
/// 걷기 애니메이션의 재생 속도를 <b>실제 이동 속도에 맞춥니다.</b>
///
/// 미끄러지는 느낌의 원인은 애니메이션 품질이 아니라 <b>보폭과 이동 속도의 불일치</b>입니다.
/// 걷기 한 주기가 0.3m를 나아가도록 만들어졌는데 캐릭터가 초당 1.8m를 가면, 발은 땅을
/// 1.5m 미끄러집니다. 발이 지면에 붙어 보이려면
///
///     재생 속도 = 실제 속도 ÷ (한 주기 보폭 ÷ 주기 길이)
///
/// 이어야 합니다. 이 계산은 캐릭터 크기·다리 길이와 무관하게 성립하므로, 앞으로 만들
/// 다른 캐릭터에도 그대로 씁니다 — 각자의 <see cref="_authoredSpeed"/>만 넣으면 됩니다.
/// </summary>
[RequireComponent(typeof(Animator))]
public sealed class LocomotionAnimatorSync : MonoBehaviour
{
    [Tooltip("재생 속도 1.0일 때 이 걷기가 실제로 나아가는 속도(m/s)입니다. "
        + "Blender 빌드 스크립트가 '걷기 보폭' 줄에 출력합니다 — 그 값을 그대로 넣습니다.")]
    [SerializeField, Min(0.01f)] private float _authoredSpeed = 0.322f;

    [Tooltip("이 속도 아래면 멈춘 것으로 봅니다. 0에 가까울 때 재생 속도가 0으로 수렴하면 "
        + "발이 얼어붙은 채 미끄러지므로, 그 전에 대기 상태로 넘깁니다.")]
    [SerializeField, Min(0f)] private float _stillSpeed = 0.15f;

    [Tooltip("발 움직임 배율입니다. 1보다 크면 이동 속도는 그대로 두고 다리만 더 빨리 "
        + "움직입니다 — 발이 실제 이동보다 앞서 구르므로 완전한 일치에서는 조금 벗어납니다.")]
    [SerializeField, Min(0.1f)] private float _footSpeedScale = 1f;

    [Tooltip("켜면 상한을 무시하고 이동 속도에 <b>정확히</b> 맞춥니다. 발이 지면에 딱 "
        + "붙지만, 다리가 짧은 캐릭터는 배속이 20배를 넘어 잔상처럼 보일 수 있습니다. "
        + "끄면 아래 상한에서 자르고 그만큼 미끄러집니다.")]
    [SerializeField] private bool _matchMovementExactly = true;

    [Tooltip("정확히 맞추기를 끈 경우의 재생 속도 상한입니다. 너무 올리면 다리가 "
        + "잔상으로 보여 오히려 떨리는 것처럼 됩니다.")]
    [SerializeField, Min(1f)] private float _maximumPlaybackSpeed = 6.0f;

    private Animator _animator;
    private Rigidbody _body;

    /// <summary>플레이어는 Rigidbody가 아니라 CharacterController로 움직입니다. 둘 다
    /// 받아야 NPC와 조종 캐릭터에 같은 컴포넌트를 쓸 수 있습니다.</summary>
    private CharacterController _controller;

    /// <summary>걷기 상태에만 거는 배속 파라미터입니다. 이게 있으면
    /// <see cref="Animator.speed"/> 대신 이걸 씁니다 — 전체 속도를 건드리면 상체 동작
    /// (들기·그리기)까지 같이 빨라집니다.</summary>
    private const string WalkSpeedParameter = "WalkSpeedMultiplier";

    private bool _hasWalkParameter;

    /// <summary>한 번이라도 움직임의 주인을 찾은 적이 있는지입니다.</summary>
    private bool _hadOwner;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        RebindOwner();

        foreach (AnimatorControllerParameter parameter in _animator.parameters)
        {
            if (parameter.name == WalkSpeedParameter)
            {
                _hasWalkParameter = true;
                break;
            }
        }
    }

    private void Apply(float playbackSpeed)
    {
        if (_hasWalkParameter)
        {
            _animator.SetFloat(WalkSpeedParameter, playbackSpeed);
        }
        else
        {
            _animator.speed = playbackSpeed;
        }
    }

    /// <summary>
    /// 움직임을 읽어 올 주인을 (다시) 찾습니다.
    /// </summary>
    /// <remarks>
    /// <b>부모가 바뀔 수 있습니다.</b> 스킨 교체는 캐릭터를 새로 만들지 않고 외형 계층만
    /// 다른 부모 밑으로 옮깁니다(<see cref="CharacterSkinSwapper"/>). 이 컴포넌트는 외형
    /// 쪽에 붙어 있어 함께 옮겨지는데, <c>Awake</c> 때 잡아 둔 참조는 <b>옮기기 전 부모</b>
    /// — 즉 곧 파괴되는 원본 프리팹의 루트 — 를 가리킵니다.
    ///
    /// 그 참조가 죽으면 속도를 0으로 읽고, 걷기 배속이 0이 되어 <b>걸음이 0프레임에
    /// 얼어붙습니다</b>. 애니메이터는 정상이고 파라미터도 흐르는데 발만 멈추는, 원인을
    /// 찾기 어려운 모양으로 나타납니다.
    /// </remarks>
    public void RebindOwner()
    {
        _body = GetComponentInParent<Rigidbody>();
        _controller = GetComponentInParent<CharacterController>();
        _hadOwner = _body != null || _controller != null;
    }

    /// <summary>수평 이동 속도(m/s)입니다. 점프·낙하는 걸음걸이와 무관하므로 뺍니다.</summary>
    private float HorizontalSpeed()
    {
        // 옮겨진 뒤 아무도 알려 주지 않았더라도 스스로 회복합니다.
        //
        // <b>주인이 있었는데 사라진 경우만</b> 다시 찾습니다. 처음부터 없는 모델(장식용
        // 등)에서는 매 프레임 계층을 훑게 되므로, 그 경우는 건너뜁니다.
        if (_hadOwner && _body == null && _controller == null) RebindOwner();

        Vector3 velocity;
        if (_body != null) velocity = _body.linearVelocity;
        else if (_controller != null) velocity = _controller.velocity;
        else return 0f;

        velocity.y = 0f;
        return velocity.magnitude;
    }

    /// <summary>스포너가 캐릭터마다 다른 보폭을 넘겨줍니다.</summary>
    public void Configure(float authoredSpeed)
    {
        _authoredSpeed = Mathf.Max(0.01f, authoredSpeed);
    }

    private void Update()
    {
        if (_animator == null || (_body == null && _controller == null))
        {
            return;
        }

        float speed = HorizontalSpeed();

        if (speed <= _stillSpeed)
        {
            // 멈춰 있을 때는 대기 애니메이션이 정상 속도로 돌아야 합니다.
            Apply(1f);
            return;
        }

        // 발이 지면에 붙으려면 재생 배속 = 이동 속도 ÷ 한 주기 보폭이어야 합니다.
        // 이 식이 곧 "일체화"이고, 상한은 그걸 포기하는 대신 보기 좋게 자르는 장치입니다.
        float exact = speed / _authoredSpeed * _footSpeedScale;
        Apply(_matchMovementExactly ? exact : Mathf.Min(exact, _maximumPlaybackSpeed));
    }
}
