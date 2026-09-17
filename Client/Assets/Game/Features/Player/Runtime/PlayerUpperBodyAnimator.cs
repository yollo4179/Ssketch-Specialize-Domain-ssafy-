using UnityEngine;

/// <summary>
/// 지금 무엇을 하고 있는지를 Animator의 상체 레이어에 알립니다 — 운반 / 그리기 / 아이템 들기.
///
/// <see cref="PlayerAnimatorDriver"/>와 나눠 둔 이유: 그쪽은 <b>입력</b>(이동·점프·공격)을
/// 그대로 옮기는 역할이고, 이쪽은 <b>게임 상태</b>를 읽습니다. 한 클래스에 섞으면 입력이
/// 없는 상황(가만히 서서 그림 그리는 중)을 표현할 수 없습니다.
///
/// 로컬 장착·운반 상태는 <see cref="HeldItemUtility"/>와
/// <see cref="PlayerInteractor.IsCarryingPainting"/>을 읽습니다. 원격 캐릭터는 서버에서
/// 확정된 인스턴스별 장착·운반 상태를 사용합니다. 상대 캐릭터가 로컬 플레이어의 상태를
/// 같이 읽으면 모든 참가자의 팔 자세가 동일해지는 문제가 생기므로 둘을 구분합니다.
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
    private RuntimeAnimatorController _cachedAnimatorController;
    private int _upperBodyLayer = -1;
    private bool _hasCarryingParameter;
    private bool _hasDrawingParameter;
    private bool _hasItemParameter;
    private bool _hasPickUpParameter;
    private bool _wasHolding;
    private float _pickUpRemaining;
    private bool _fullBodyWeaponMode;
    private bool _observeLocalEquipment = true;
    private bool _observeLocalCarrying = true;
    private bool _networkEquipment;
    private bool _networkCarrying;

    /// <summary>InGameEntryPoint가 캐릭터의 Animator를 넘겨줍니다.</summary>
    public void Configure(
        Animator animator,
        bool observeLocalEquipment = true,
        bool observeLocalCarrying = true)
    {
        _animator = animator;
        _observeLocalEquipment = observeLocalEquipment;
        _observeLocalCarrying = observeLocalCarrying;
        _networkEquipment = false;
        _networkCarrying = false;
        RefreshAnimatorController();
        _wasHolding = false;
        _pickUpRemaining = 0f;
        _fullBodyWeaponMode = false;
    }

    /// <summary>
    /// 2409로 확정된 원격 캐릭터의 무기 장착 상태를 적용합니다. 로컬 인스턴스는
    /// HeldItemUtility가 단일 진실이므로 이 값을 읽지 않습니다.
    /// </summary>
    public void SetNetworkEquipment(bool equipped)
    {
        _networkEquipment = equipped;
    }

    /// <summary>
    /// 서버가 확정한 원격 캐릭터의 그림 운반 상태를 적용합니다.
    /// 로컬 캐릭터는 <see cref="PlayerInteractor.IsCarryingPainting"/>을 계속 사용합니다.
    /// </summary>
    public void SetNetworkCarrying(bool carrying)
    {
        _networkCarrying = carrying;
    }

    /// <summary>
    /// 이미 <see cref="Configure"/>를 받은 적이 있는지입니다.
    /// </summary>
    /// <remarks>
    /// 설정을 받지 않은 동안은 <c>Update</c>가 곧바로 되돌아가 <b>아무것도 하지 않습니다</b>.
    /// 대기방 무대는 이 컴포넌트를 일부러 켜지 않습니다 — 대기방에는 들 아이템도 옮길
    /// 그림도 없기 때문입니다. 외형을 갈아입히는 쪽이 그 사실을 모르고
    /// <see cref="Configure"/>를 불러 버리면 잠자던 것이 깨어나므로, 깨우지 않고
    /// 갈아끼우기만 할 수 있게 이 값을 내줍니다.
    /// </remarks>
    public bool IsConfigured => _animator != null;

    /// <summary>
    /// 보고 있던 Animator만 새 것으로 갈아끼웁니다.
    /// </summary>
    /// <remarks>
    /// 외형을 교체하면 Animator 가 새 것이 되지만, <b>무엇을 관찰할지</b>(로컬 장비·운반
    /// 대 네트워크 확정)는 이 컴포넌트를 세운 쪽이 정한 것이라 그대로 둡니다.
    /// <see cref="Configure"/>를 다시 부르면 그 선택이 기본값으로 덮여, 원격 캐릭터가
    /// 남의 장비 대신 <b>내</b> 장비를 보게 되는 식으로 어긋납니다.
    ///
    /// 컨트롤러는 캐릭터마다 다르므로 레이어·파라미터 캐시는 비웁니다.
    /// </remarks>
    public void RebindAnimator(Animator animator)
    {
        _animator = animator;
        RefreshAnimatorController();
        _wasHolding = false;
        _pickUpRemaining = 0f;
    }

    /// <summary>Animator Controller 교체 뒤 캐시된 UpperBody 레이어 번호를 무효화합니다.</summary>
    public void RefreshAnimatorController()
    {
        _cachedAnimatorController = null;
        _upperBodyLayer = -1;
        _hasCarryingParameter = false;
        _hasDrawingParameter = false;
        _hasItemParameter = false;
        _hasPickUpParameter = false;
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
        if (_animator == null)
        {
            return;
        }

        RefreshAnimatorControllerIfChanged();
        if (_cachedAnimatorController == null)
        {
            return;
        }

        bool drawing = PaintingEasel.AnyPaintingActive;
        bool carrying = _observeLocalCarrying
            ? PlayerInteractor.IsCarryingPainting
            : _networkCarrying;
        bool hasEquipment = _observeLocalEquipment
            ? HeldItemUtility.IsEquipped
            : _networkEquipment;
        bool holding = hasEquipment && !_fullBodyWeaponMode;

        // 우선순위: 그림 그리는 중 > 무언가 옮기는 중 > 아이템 든 상태.
        // 겹칠 수 있어서(그림을 든 채 이젤 앞에 서는 등) 여기서 한 번 정리해 두면
        // 애니메이터 전이가 서로를 밀어내며 떨리는 것을 막습니다.
        if (_hasDrawingParameter)
            _animator.SetBool(DrawingHash, drawing);
        if (_hasCarryingParameter)
            _animator.SetBool(CarryingHash, !drawing && carrying);
        if (_hasItemParameter)
            _animator.SetBool(HasItemHash, !drawing && !carrying && holding);

        // 손에 없던 것이 생긴 <b>그 순간</b>이 "집었다"입니다. 다른 시스템에 이벤트를
        // 새로 뚫지 않고 여기서 변화를 봅니다.
        bool nowHolding = holding || carrying;
        if (nowHolding && !_wasHolding && _hasPickUpParameter)
        {
            _animator.SetTrigger(PickUpHash);
            _pickUpRemaining = PickUpSeconds;
        }
        _wasHolding = nowHolding;
        _pickUpRemaining = Mathf.Max(0f, _pickUpRemaining - Time.deltaTime);

        bool hasUpperBodyState =
            (drawing && _hasDrawingParameter) ||
            (carrying && _hasCarryingParameter) ||
            (holding && _hasItemParameter) ||
            (_pickUpRemaining > 0f && _hasPickUpParameter);
        UpdateLayerWeight(hasUpperBodyState);
    }

    private void RefreshAnimatorControllerIfChanged()
    {
        RuntimeAnimatorController controller = _animator.runtimeAnimatorController;
        if (ReferenceEquals(_cachedAnimatorController, controller))
        {
            return;
        }

        _cachedAnimatorController = controller;
        _upperBodyLayer = controller != null ? _animator.GetLayerIndex("UpperBody") : -1;
        _hasCarryingParameter = false;
        _hasDrawingParameter = false;
        _hasItemParameter = false;
        _hasPickUpParameter = false;

        if (controller == null)
        {
            return;
        }

        foreach (AnimatorControllerParameter parameter in _animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool)
            {
                _hasCarryingParameter |= parameter.nameHash == CarryingHash;
                _hasDrawingParameter |= parameter.nameHash == DrawingHash;
                _hasItemParameter |= parameter.nameHash == HasItemHash;
            }
            else if (parameter.type == AnimatorControllerParameterType.Trigger)
            {
                _hasPickUpParameter |= parameter.nameHash == PickUpHash;
            }
        }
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
