using UnityEngine;

/// <summary>
/// 지금 무엇을 하고 있는지를 Animator의 상체 레이어에 알립니다 — 운반 / 그리기 / 아이템 들기.
///
/// <see cref="PlayerAnimatorDriver"/>와 나눠 둔 이유: 그쪽은 <b>입력</b>(이동·점프·공격)을
/// 그대로 옮기는 역할이고, 이쪽은 <b>게임 상태</b>를 읽습니다. 한 클래스에 섞으면 입력이
/// 없는 상황(가만히 서서 그림 그리는 중)을 표현할 수 없습니다.
///
/// 세 상태 모두 이미 정적 게이트로 공개돼 있어 참조를 새로 배선할 필요가 없습니다 —
/// 싱글 프로토타입이라 그렇고, 멀티가 붙으면 플레이어별 인스턴스로 바꿔야 합니다
/// (<see cref="HeldItemUtility"/>와 같은 성격).
/// </summary>
public sealed class PlayerUpperBodyAnimator : MonoBehaviour
{
    private static readonly int CarryingHash = Animator.StringToHash("IsCarrying");
    private static readonly int DrawingHash = Animator.StringToHash("IsDrawing");
    private static readonly int HasItemHash = Animator.StringToHash("HasItem");
    private static readonly int PickUpHash = Animator.StringToHash("OnPickUp");

    /// <summary>상체 레이어가 켜지고 꺼지는 데 걸리는 시간(초)입니다. 즉시 바꾸면
    /// 팔이 순간이동합니다.</summary>
    private const float LayerBlendSeconds = 0.15f;

    /// <summary>집는 동작을 보여줄 시간(초). 클립 길이(0.54초)와 맞춥니다.</summary>
    private const float PickUpSeconds = 0.55f;

    private Animator _animator;
    private int _upperBodyLayer = -1;
    private bool _wasHolding;
    private float _pickUpRemaining;
    private bool _fullBodyWeaponMode;

    /// <summary>InGameEntryPoint가 캐릭터의 Animator를 넘겨줍니다.</summary>
    public void Configure(Animator animator)
    {
        _animator = animator;
        RefreshAnimatorController();
        _wasHolding = false;
        _pickUpRemaining = 0f;
        _fullBodyWeaponMode = false;
    }

    /// <summary>Animator Controller 교체 뒤 캐시된 UpperBody 레이어 번호를 무효화합니다.</summary>
    public void RefreshAnimatorController()
    {
        _upperBodyLayer = -1;
    }

    /// <summary>
    /// 모드 컨트롤러가 Base Layer에서 전신 공격을 재생할 때 HoldItem 상체 레이어가 팔을
    /// 덮지 않게 합니다. 그리기/운반 상태는 계속 더 높은 우선순위로 동작합니다.
    /// </summary>
    public void SetFullBodyWeaponMode(bool active)
    {
        _fullBodyWeaponMode = active;
        if (active && _animator != null && _upperBodyLayer >= 0)
        {
            _animator.SetLayerWeight(_upperBodyLayer, 0f);
        }
    }

    private void Update()
    {
        if (_animator == null || _animator.runtimeAnimatorController == null)
        {
            return;
        }

        if (_upperBodyLayer < 0)
        {
            _upperBodyLayer = _animator.GetLayerIndex("UpperBody");
        }

        bool drawing = PaintingEasel.AnyPaintingActive;
        bool carrying = PlayerInteractor.IsCarryingPainting;
        bool holding = HeldItemUtility.IsEquipped && !_fullBodyWeaponMode;

        // 우선순위: 그림 그리는 중 > 무언가 옮기는 중 > 아이템 든 상태.
        // 겹칠 수 있어서(그림을 든 채 이젤 앞에 서는 등) 여기서 한 번 정리해 두면
        // 애니메이터 전이가 서로를 밀어내며 떨리는 것을 막습니다.
        _animator.SetBool(DrawingHash, drawing);
        _animator.SetBool(CarryingHash, !drawing && carrying);
        _animator.SetBool(HasItemHash, !drawing && !carrying && holding);

        // 손에 없던 것이 생긴 <b>그 순간</b>이 "집었다"입니다. 다른 시스템에 이벤트를
        // 새로 뚫지 않고 여기서 변화를 봅니다.
        bool nowHolding = holding || carrying;
        if (nowHolding && !_wasHolding)
        {
            _animator.SetTrigger(PickUpHash);
            _pickUpRemaining = PickUpSeconds;
        }
        _wasHolding = nowHolding;
        _pickUpRemaining = Mathf.Max(0f, _pickUpRemaining - Time.deltaTime);

        UpdateLayerWeight(drawing || carrying || holding || _pickUpRemaining > 0f);
    }

    /// <summary>
    /// 상체 레이어의 가중치를 켜고 끕니다.
    ///
    /// <b>이 처리가 없으면 팔이 아예 안 움직입니다.</b> 마스크가 걸린 오버라이드 레이어는
    /// 가중치가 1이면 모션이 없는 상태(None)일 때도 팔을 기본 자세로 덮어써서, 걷기
    /// 클립의 팔 스윙이 통째로 지워집니다 — 실제로 그렇게 나왔습니다. 상체 동작이 없을
    /// 때는 가중치를 0으로 내려 기본 레이어에 팔을 돌려줍니다.
    /// </summary>
    private void UpdateLayerWeight(bool active)
    {
        if (_upperBodyLayer < 0)
        {
            return;
        }

        float target = active ? 1f : 0f;
        float current = _animator.GetLayerWeight(_upperBodyLayer);
        float step = Time.deltaTime / Mathf.Max(0.0001f, LayerBlendSeconds);
        _animator.SetLayerWeight(_upperBodyLayer, Mathf.MoveTowards(current, target, step));
    }
}
