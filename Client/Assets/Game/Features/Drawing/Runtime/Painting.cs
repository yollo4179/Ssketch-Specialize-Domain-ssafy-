using UnityEngine;

/// <summary>
/// 완성된 그림을 실제로 들고 옮길 수 있는 오브젝트로 표현합니다. CanvasPainter.FinishPainting이
/// 이젤의 CanvasFrame/Canvas를 떼어내 이 오브젝트로 만들고, 이젤에는 새 빈 캔버스를 세웁니다.
///
/// 싱글 로컬 플레이어 프로토타입이므로 "누가 들고 있는가"는 추적하지 않고,
/// "소유자가 아닌 누군가에게 들려 있는가"만 <see cref="StolenHoldSeconds"/>로 누적합니다.
/// 실제 멀티플레이 붙을 때는 소유자 비교를 PlayerId 기반으로 바꿔야 합니다.
/// </summary>
[RequireComponent(typeof(Rigidbody), typeof(CarryableObject))]
public sealed class Painting : MonoBehaviour
{
    [SerializeField] private string _ownerLabel = "Player";

    /// <summary>
    /// 이 그림의 원장 ID입니다. 0이면 아직 원장에 등록되지 않은 상태입니다.
    ///
    /// <b>이 컴포넌트는 더 이상 소유권·배치의 진실을 들고 있지 않습니다.</b> 진실은
    /// <see cref="PaintingAuthorityService.Ledger"/>의 <see cref="PaintingRecord"/>에
    /// 있고, 아래 속성들은 그것을 씬 오브젝트로 풀어 주는 <b>파생값</b>입니다.
    /// 예전에는 소유자가 문자열이고 집이 House 컴포넌트 참조라 네트워크로 나갈 수
    /// 없었습니다 (CHS-028).
    /// </summary>
    public uint PaintingId { get; private set; }

    /// <summary>콘텐츠 Canvas ID입니다. 계약상 <see cref="PaintingId"/>와 별개 값입니다.</summary>
    public uint CanvasId { get; private set; }

    /// <summary>이 그림이 만들어진 라운드입니다(화면 표기와 같은 1부터 시작).</summary>
    public int RoundNumber { get; private set; }

    /// <summary>
    /// 라운드가 끝나 게임플레이 월드에서 빠진 과거 그림인지입니다. 보관 그림은 오브젝트와
    /// 캔버스 데이터를 그대로 유지하지만 운반·편집·물리·네트워크 갱신에는 참여하지 않습니다.
    /// </summary>
    public bool IsArchived { get; private set; }

    /// <summary>원장 레코드입니다. 등록 전이면 null입니다.</summary>
    public PaintingRecord Record =>
        PaintingId == 0 ? null : PaintingAuthorityService.Ledger.Find(PaintingId);

    /// <summary>
    /// 그린 사람의 라벨입니다. 원장에 등록돼 있으면 원장의 창작자를 따르고, 아직
    /// 등록 전이면 직렬화된 값을 씁니다 — 프리팹으로 놓인 그림이 부트스트랩보다 먼저
    /// Awake될 수 있기 때문입니다.
    /// </summary>
    public string OwnerLabel
    {
        get
        {
            PaintingRecord record = Record;
            if (record == null)
            {
                return _ownerLabel;
            }

            string label = PaintingActors.LabelOf(record.CreatorActorId);
            return string.IsNullOrEmpty(label) ? _ownerLabel : label;
        }
    }

    /// <summary>지금 이 그림이 걸려 있는 House입니다. 들려 있거나 떨어져 있으면 null입니다.</summary>
    public House CurrentHouse
    {
        get
        {
            PaintingRecord record = Record;
            if (record == null || record.State != ePaintingState.InHome)
            {
                return null;
            }

            return House.FindByOwner(PaintingActors.LabelOf(record.LastSecuredHouseId));
        }
    }

    /// <summary>이 그림이 마지막으로 놓여 있던 House입니다. 들어 올리면
    /// <see cref="CurrentHouse"/>는 비워지지만 이 값은 남습니다 — 완전판 §7.1(2)이
    /// "밤 페이즈 종료 시 바닥에 떨어진 그림은 마지막으로 있던 집의 주인에게" 귀속된다고
    /// 정했기 때문에, 들고 도망치다 떨군 그림의 소유자를 판정하려면 이 기록이 필요합니다.</summary>
    public House LastHouse
    {
        get
        {
            PaintingRecord record = Record;
            return record == null
                ? null
                : House.FindByOwner(PaintingActors.LabelOf(record.LastSecuredHouseId));
        }
    }

    /// <summary>소유자가 아닌 누군가에게 들려 있던 누적 시간(초)입니다. House에 안전하게
    /// 배달되면 0으로 초기화됩니다 (CHS-021, 판정 기준 2초).</summary>
    public float StolenHoldSeconds => Record?.StolenHoldSeconds ?? 0f;

    // 떨어질 때의 물리 감각을 한곳에서 조절하기 위한 값들입니다. CreateFromCanvas가
    // static이라 SerializeField를 쓸 수 없어 const로 둡니다.
    private const float DropMass = 3f;
    private const float DropLinearDamping = 0.05f;

    // 얇은 액자는 관성 텐서가 축마다 크게 달라서, 폭발처럼 큰 토크를 받으면 축이 계속
    // 바뀌며 요동칩니다(중간축 불안정). 텐서를 균일하게 덮어써 공처럼 예측 가능하게
    // 돌게 하고, 최대 각속도와 감쇠로 과회전을 눌러 줍니다.
    private const float DropAngularDamping = 1.2f;
    private const float DropInertia = 1f;
    private const float MaxAngularVelocity = 6f;

    /// <summary>이젤에서 튀어나올 때의 회전입니다. 손으로 놓을 때는 걸지 않습니다 -
    /// 플레이어가 수직으로 들고 있으므로 그대로 수직으로 떨어져야 자연스럽습니다.</summary>
    private const float EjectTumbleSpin = 1.2f;

    /// <summary>그림 면(로컬 +Z)이 위나 아래를 얼마나 향해야 "누웠다"고 볼지 기준입니다.</summary>
    private const float LyingFlatThreshold = 0.7f;
    private const float SettleDelaySeconds = 0.25f;
    /// <summary>넘어뜨릴 때 무게중심보다 얼마나 위를 미는지(m)와 그 세기(m/s)입니다.
    /// 무게중심에 각속도를 대입하는 방식은 바닥 접촉이 상쇄해 버려서 듣지 않습니다.</summary>
    private const float TopplePushHeight = 0.45f;
    private const float TopplePush = 0.5f;

    /// <summary>이미 이 정도로 돌고 있으면 넘어뜨리는 보정을 걸지 않습니다(sqrMagnitude).</summary>
    private const float AlreadySpinningThreshold = 1f;

    /// <summary>외력에 튕겨 나간 뒤 집이 다시 붙잡지 않는 시간(초)입니다. 배달 존이
    /// 반경 4m로 넓어서, 이 유예가 없으면 날아가려는 순간 제자리로 빨려 들어갑니다.</summary>
    private const float HouseCaptureBlockSeconds = 1.5f;

    private float _houseCaptureBlockedUntil;

    /// <summary>방금 외력을 받아 아직 집이 다시 붙잡으면 안 되는 상태인지입니다.</summary>
    public bool IsHouseCaptureBlocked => Time.time < _houseCaptureBlockedUntil;

    private CarryableObject _carryable;
    private Rigidbody _body;
    private Collider[] _colliders;
    private float _uprightSeconds;

    /// <summary>평가 기둥이 네트워크 월드 위치보다 우선해 화면 위치를 소유하는 동안 true.</summary>
    public bool HasPresentationOverride { get; private set; }

    private void Awake() => EnsureInitialized();

    /// <summary>
    /// 부품 참조를 잡고 원장에 등록합니다. 멱등이라 여러 번 불러도 됩니다.
    /// </summary>
    /// <remarks>
    /// <b>Awake 만 믿지 않습니다.</b> 이 값들이 <c>Awake</c> 에서만 채워지던 동안,
    /// <c>Awake</c> 가 돌지 않는 경로에서는 <see cref="_colliders"/> 가 null 이라
    /// <see cref="ApplyEvaluationPlacement"/> 의 콜라이더 끄기가 통째로 건너뛰어지고
    /// <see cref="PaintingId"/> 도 0 으로 남았습니다. 둘 다 <b>조용히</b> 어긋나는
    /// 종류입니다 — 위치는 제대로 옮겨지니 화면상 정상으로 보이고, 실제로는 평가 중인
    /// 그림을 집어 기둥에서 떼어낼 수 있었습니다.
    ///
    /// 그래서 <see cref="CreateFromCanvas"/> 가 부품을 다 붙인 뒤 여기를 직접
    /// 부릅니다. 만드는 쪽이 이미 무엇을 붙였는지 알고 있으니, 생명주기가 언제
    /// 돌았는지에 기대지 않는 편이 낫습니다.
    /// </remarks>
    private void EnsureInitialized()
    {
        _carryable = GetComponent<CarryableObject>();
        _body = GetComponent<Rigidbody>();
        _colliders = GetComponents<Collider>();
        EnsureRegistered();
    }

    /// <summary>
    /// 원장에 등록되어 있는지 확인하고, 없으면 등록합니다. 멱등입니다.
    ///
    /// 창작자 ID를 나중에 한 번 더 맞추는 이유는 실행 순서 때문입니다 — 프리팹으로 놓인
    /// 그림은 <see cref="PhaseController"/>가 참가자 목록을 만들기 전에 Awake될 수 있고,
    /// 그때는 라벨이 ID로 풀리지 않아 0이 됩니다. 0인 채로 두면 <b>자기 그림이 남의
    /// 것으로 판정</b>되어 들 때마다 절도 홀드가 걸립니다.
    /// </summary>
    public void EnsureRegistered()
    {
        PaintingLedger ledger = PaintingAuthorityService.Ledger;

        if (PaintingId == 0)
        {
            PaintingRecord created = ledger.Register(PaintingActors.IdOf(_ownerLabel));
            PaintingId = created.PaintingId;
            CanvasId = created.CanvasId;
            return;
        }

        PaintingRecord record = ledger.Find(PaintingId);
        if (record != null && record.CreatorActorId == 0)
        {
            ledger.ResolveCreator(PaintingId, PaintingActors.IdOf(_ownerLabel));
        }
    }

    /// <summary>바닥에 닿는 순간 세워져 있으면 그대로 넘어뜨립니다.
    ///
    /// 그림의 접지면은 0.92m x 0.05m로 선이 아니라 '면'이라서, 수직으로 떨어지면 세워둔
    /// 책처럼 안정적으로 섭니다 — 물리적으로 스스로 넘어질 이유가 없고, 이게 "바닥에
    /// 꽂힌 것처럼" 보이는 정체입니다. 그래서 능동적으로 밀어 넘어뜨려야 하며, 접촉
    /// 시점에 바로 처리해야 서 있는 순간이 눈에 보이지 않습니다.
    ///
    /// 이미 충분히 돌고 있으면(폭발에 날아가는 중 등) 건드리지 않고 물리에 맡깁니다.</summary>
    private void OnCollisionEnter(Collision collision)
    {
        if (!IsFreeFalling() || IsLyingFlat())
        {
            return;
        }

        if (_body.angularVelocity.sqrMagnitude > AlreadySpinningThreshold)
        {
            return;
        }

        ToppleOver();
    }

    /// <summary>접촉이 유지되는 동안 계속 확인합니다. 한 번의 밀기로 안 넘어가도 다음
    /// 프레임에 다시 밀어, 세워진 채 멈춰 있는 시간을 없앱니다. 기울기 시작해 회전이
    /// 붙으면 위 조건에 걸려 스스로 멈추므로 계속 밀리지는 않습니다.</summary>
    private void OnCollisionStay(Collision collision)
    {
        if (!IsFreeFalling() || IsLyingFlat())
        {
            return;
        }

        if (_body.angularVelocity.sqrMagnitude > AlreadySpinningThreshold)
        {
            return;
        }

        ToppleOver();
    }

    /// <summary>접촉 판정이 놓친 경우를 위한 안전망입니다. 세워진 채 거의 멈춰 있으면
    /// 잠시 뒤 넘어뜨립니다 — 모서리로 서거나 다른 물체에 기댄 경우가 여기 걸립니다.</summary>
    private void FixedUpdate()
    {
        if (!IsFreeFalling() || IsLyingFlat())
        {
            _uprightSeconds = 0f;
            return;
        }

        bool isNearlyStill = _body.linearVelocity.sqrMagnitude < 0.09f
            && _body.angularVelocity.sqrMagnitude < 0.09f;
        if (!isNearlyStill)
        {
            _uprightSeconds = 0f;
            return;
        }

        _uprightSeconds += Time.fixedDeltaTime;
        if (_uprightSeconds < SettleDelaySeconds)
        {
            return;
        }

        _uprightSeconds = 0f;
        ToppleOver();
    }

    private bool IsFreeFalling()
    {
        return _body != null
            && !_body.isKinematic
            && (_carryable == null || !_carryable.IsHeld);
    }

    /// <summary>그림 면(로컬 +Z)이 위나 아래를 향하고 있으면 누운 것으로 봅니다.</summary>
    private bool IsLyingFlat()
    {
        return Mathf.Abs(Vector3.Dot(transform.forward, Vector3.up)) > LyingFlatThreshold;
    }

    /// <summary>세워진 그림을 넘어뜨립니다.
    ///
    /// 무게중심 기준으로 각속도를 대입하면, 회전이 반대쪽 바닥 모서리를 땅으로 밀어넣어
    /// 접촉 해석이 그 회전을 거의 상쇄해 버립니다(필요 에너지의 9배를 줘도 안 넘어갔던
    /// 이유). 책을 밀어 넘어뜨리듯 무게중심보다 위를 수평으로 밀어야 바닥 모서리가 축이
    /// 되어 자연스럽게 넘어갑니다.</summary>
    private void ToppleOver()
    {
        Vector3 pushPoint = _body.worldCenterOfMass + Vector3.up * TopplePushHeight;
        _body.AddForceAtPosition(
            ToppleDirection() * TopplePush, pushPoint, ForceMode.VelocityChange);
    }

    /// <summary>그림 면이 하늘을 향한 채 눕도록 미는 수평 방향입니다. 윗부분을 그림
    /// 뒤쪽으로 밀면 면이 위로 젖혀집니다 — 바닥에 떨어진 그림도 누구 것인지 알아볼 수
    /// 있어야 하기 때문입니다.</summary>
    private Vector3 ToppleDirection()
    {
        Vector3 direction = Vector3.ProjectOnPlane(-transform.forward, Vector3.up);
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.right;
    }

    /// <summary>그림 면이 하늘을 향하도록 눕히는 회전축입니다. 바닥에 떨어진 그림도
    /// 누구 것인지 알아볼 수 있어야 하기 때문입니다.
    ///
    /// forward와 up의 외적이라 항상 수평축이고, 어느 방향으로 기울어 있든(밑변으로 섰든
    /// 옆모서리로 섰든) 올바른 축이 나옵니다. 고정된 right 축을 쓰면 옆모서리로 선
    /// 경우에 수직축이 잡혀 넘어지는 대신 제자리에서 도는 문제가 있었습니다.</summary>
    private static Vector3 ToppleAxis(Transform target)
    {
        Vector3 axis = Vector3.Cross(target.forward, Vector3.up);
        return axis.sqrMagnitude > 0.0001f ? axis.normalized : target.right;
    }

    private void Update()
    {
        // 훔친 상태로 들고 있던 시간은 원장이 셉니다. 검거 판정(CHS-021)의 근거라서
        // 표현 계층이 따로 세면 확정 값과 어긋납니다. "누가 들고 있는가"도 원장이 알고
        // 있으므로 여기서는 흐른 시간만 넘깁니다.
        //
        // 예전에는 "들고 있는 사람 = 로컬 플레이어"로 단정하고 _ownerLabel과 비교했는데,
        // 멀티에서는 성립하지 않는 가정이었습니다.
        if (PaintingId != 0)
        {
            PaintingAuthorityService.Ledger.AccumulateStolenHold(PaintingId, Time.deltaTime);
        }
    }

    /// <summary>폭발이나 총격 같은 외력이 닿았을 때 호출합니다.
    ///
    /// 집에 전시된 그림은 House.ReceivePainting이 isKinematic으로 고정해 두는데, 폭발
    /// 처리(RocketProjectile/NukeStrike/HitscanGun)는 kinematic 물체를 그냥 건너뛰기
    /// 때문에 벽에 걸린 그림은 폭발을 완전히 무시했습니다. 여기서 물리로 되돌려 실제로
    /// 날아갈 수 있게 합니다.
    ///
    /// Rigidbody가 그림이 아니거나 들고 있는 중이면 아무 일도 하지 않으므로,
    /// 호출부는 타입 검사 없이 그냥 부르면 됩니다.</summary>
    public static void KnockLoose(Rigidbody body)
    {
        if (body == null)
        {
            return;
        }

        Painting painting = body.GetComponent<Painting>();
        if (painting != null)
        {
            painting.KnockLooseInternal();
        }
    }

    private void KnockLooseInternal()
    {
        // 들고 있는 그림은 PlayerInteractor의 기절/낙하 처리가 담당합니다.
        if (_body == null || (_carryable != null && _carryable.IsHeld))
        {
            return;
        }

        // 외력에 날아간 그림은 더 이상 집에 걸려 있지 않습니다. 플레이어 명령이 아니라
        // 물리 결과이므로 요청 경로가 아니라 원장에 직접 반영합니다 — 와이어가 붙으면
        // 호스트가 판정해 내려보내는 값이 됩니다.
        if (PaintingId != 0)
        {
            PaintingAuthorityService.Ledger.KnockLoose(PaintingId);
        }

        _houseCaptureBlockedUntil = Time.time + HouseCaptureBlockSeconds;

        if (_body.isKinematic)
        {
            _body.isKinematic = false;
        }
    }

    /// <summary>창작자를 지정합니다. 원장에 이미 등록돼 있으면 창작자도 함께 맞춥니다.</summary>
    public void SetOwnerLabel(string ownerLabel)
    {
        _ownerLabel = ownerLabel;

        // 채우기가 아니라 덮어쓰기입니다. CreateFromCanvas가 AddComponent(=Awake에서
        // 등록) 뒤에 이걸 부르므로, 등록 시점 값은 프리팹 기본값("Player")입니다.
        if (PaintingId != 0)
        {
            PaintingAuthorityService.Ledger.AssignCreator(
                PaintingId, PaintingActors.IdOf(ownerLabel));
        }
    }

    /// <summary>
    /// 확정된 배치를 씬에 반영합니다. <b>여기서 상태를 바꾸지 않습니다</b> —
    /// 상태는 원장이 확정했고 이 메서드는 그 결과를 화면에 옮길 뿐입니다.
    ///
    /// 예전 <c>SetHouse</c>는 이 자리에서 소유·집·누적시간을 직접 고쳤습니다.
    /// 그러면 호스트가 "그 배치는 거부됐다"고 답해도 화면은 이미 옮겨진 뒤입니다.
    /// </summary>
    public void ApplyConfirmedPlacement(Transform displaySlot)
    {
        if (displaySlot == null || HasPresentationOverride)
        {
            return;
        }

        if (_body != null)
        {
            // 이미 다른 집에 전시(=kinematic) 중이던 그림을 옮겨 받는 경우가 있습니다
            // (도둑질, 낮 종료 자동 회수). kinematic 상태에서 속도를 대입하면 Unity가
            // 경고를 찍으므로 아직 물리로 움직이는 중일 때만 정지시킵니다.
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            _body.isKinematic = true;
        }

        transform.SetPositionAndRotation(displaySlot.position, displaySlot.rotation);
    }

    /// <summary>생성된 그림을 해당 라운드에 귀속시킵니다. 같은 값의 재적용은 안전합니다.</summary>
    public void AssignRound(int roundNumber)
    {
        if (roundNumber < 1)
            throw new System.ArgumentOutOfRangeException(nameof(roundNumber));
        if (RoundNumber != 0 && RoundNumber != roundNumber)
            throw new System.InvalidOperationException(
                $"그림 {PaintingId}는 이미 {RoundNumber}라운드에 귀속되어 있습니다.");

        RoundNumber = roundNumber;
        gameObject.name = $"Painting R{roundNumber} ({OwnerLabel})";
    }

    /// <summary>
    /// 완전히 끝난 라운드의 그림을 비활성 보관합니다. 텍스처·스트로크·평가 데이터와
    /// GameObject identity는 남기고 현재 월드에서만 숨깁니다.
    /// </summary>
    public void Archive(int roundNumber)
    {
        if (IsArchived) return;
        AssignRound(roundNumber);

        PaintingTouchUp touchUp = GetComponent<PaintingTouchUp>();
        if (touchUp != null) touchUp.ForceFinishIfTouchingUp();

        foreach (PlayerInteractor interactor in
            FindObjectsByType<PlayerInteractor>(FindObjectsSortMode.None))
        {
            if (interactor != null) interactor.ReleasePaintingForPresentation(this);
        }

        transform.SetParent(null, true);
        if (_carryable != null)
        {
            _carryable.IsHeld = false;
            _carryable.enabled = false;
        }

        if (_body != null)
        {
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _body.isKinematic = true;
            _body.detectCollisions = false;
        }

        if (_colliders != null)
            foreach (Collider collider in _colliders)
                if (collider != null) collider.enabled = false;

        CanvasPainter painter = GetComponent<CanvasPainter>();
        if (painter != null) painter.enabled = false;
        if (touchUp != null) touchUp.enabled = false;

        // 과거 캔버스를 다시 전시해도 같은 owner의 새 라운드 원장이 덮어쓰지 못하게 합니다.
        foreach (NetworkCanvasBinding binding in GetComponentsInChildren<NetworkCanvasBinding>(true))
            binding.enabled = false;

        HasPresentationOverride = true;
        IsArchived = true;
        enabled = false;
        gameObject.SetActive(false);
    }

    /// <summary>보관 그림을 읽기 전용 전시 위치에 다시 보여 줍니다.</summary>
    public void ShowArchived(Transform displaySlot)
    {
        if (!IsArchived || displaySlot == null) return;
        transform.SetParent(null, true);
        transform.SetPositionAndRotation(displaySlot.position, displaySlot.rotation);
        gameObject.SetActive(true);
    }

    /// <summary>다시 전시하던 보관 그림을 숨깁니다.</summary>
    public void HideArchived()
    {
        if (IsArchived) gameObject.SetActive(false);
    }

    /// <summary>
    /// 밤에 사용한 동일한 그림을 평가 슬롯으로 옮깁니다. 소유권 원장은 밤 종료 값으로
    /// 유지하고, 평가가 끝날 때까지 늦게 도착한 2409가 집으로 되돌리지 못하게 합니다.
    /// </summary>
    public void ApplyEvaluationPlacement(Transform displaySlot)
    {
        if (displaySlot == null) return;

        PaintingTouchUp touchUp = GetComponent<PaintingTouchUp>();
        if (touchUp != null) touchUp.ForceFinishIfTouchingUp();

        foreach (PlayerInteractor interactor in
            FindObjectsByType<PlayerInteractor>(FindObjectsSortMode.None))
        {
            if (interactor != null) interactor.ReleasePaintingForPresentation(this);
        }

        transform.SetParent(null, true);
        if (_carryable != null) _carryable.IsHeld = false;
        if (_body != null)
        {
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _body.isKinematic = true;
            _body.detectCollisions = false;
        }

        if (_colliders != null)
            foreach (Collider collider in _colliders)
                if (collider != null) collider.enabled = false;

        HasPresentationOverride = true;
        transform.SetPositionAndRotation(displaySlot.position, displaySlot.rotation);
    }

    /// <summary>
    /// canvasFrame/canvas를 현재 부모에서 떼어내 새 Painting 루트로 옮기고, 이젤에서
    /// 튀어나오는 듯한 작은 임펄스를 줍니다.
    /// </summary>
    public static Painting CreateFromCanvas(
        Transform canvasFrame,
        Transform canvas,
        string ownerLabel,
        bool enableLocalTouchUp = true)
    {
        GameObject root = new GameObject($"Painting ({ownerLabel})");
        root.transform.SetPositionAndRotation(canvasFrame.position, canvasFrame.rotation);

        canvasFrame.SetParent(root.transform, true);
        canvas.SetParent(root.transform, true);

        Rigidbody rb = root.AddComponent<Rigidbody>();

        // 예전에는 X/Z 회전을 잠가 두었다(집에 세워 두려는 의도로 보인다). 그러면 그림이
        // 물리적으로 절대 넘어질 수 없어서, 어떻게 떨어지든 밑변으로 착지해 바닥에 꽂힌
        // 것처럼 보였다. 집에 전시할 때는 House.ReceivePainting이 isKinematic으로 만들고
        // 위치/회전을 직접 지정하므로, 이 제약이 없어도 항상 똑바로 세워진다.
        rb.mass = DropMass;
        rb.linearDamping = DropLinearDamping;
        rb.angularDamping = DropAngularDamping;
        rb.maxAngularVelocity = MaxAngularVelocity;

        BoxCollider collider = root.AddComponent<BoxCollider>();

        // 이젤에서는 CanvasFrame이 CanvasPivot 기준 (0, 0.62, 0)에 있지만, 여기서는 루트를
        // 프레임의 "중심"에 만든 뒤(SetPositionAndRotation(canvasFrame.position, ...))
        // worldPositionStays로 떼어 오므로 프레임의 로컬 위치가 (0,0,0)이 됩니다.
        // 그런데 콜라이더 중심은 이젤 시절 값인 0.62를 그대로 쓰고 있어서, 콜라이더가
        // 그림보다 0.62m(= 높이의 절반) 위에 떠 있었습니다. 그 결과 콜라이더가 바닥에
        // 닿았을 때 그림은 이미 중심까지 땅에 박힌 것처럼 보였습니다.
        collider.center = Vector3.zero;
        collider.size = new Vector3(0.92f, 1.16f, 0.05f);

        // 콜라이더가 붙은 뒤에 텐서를 균일하게 덮어씁니다. 자동 계산에 맡기면 얇은 판
        // 특유의 축별 편차 때문에 폭발에 맞았을 때 축이 계속 바뀌며 요동칩니다.
        // 명시적으로 넣으면 Unity가 자동 계산을 멈추고 이 값을 씁니다.
        rb.inertiaTensor = Vector3.one * DropInertia;
        rb.inertiaTensorRotation = Quaternion.identity;

        root.AddComponent<CarryableObject>();
        Painting painting = root.AddComponent<Painting>();

        // Awake 가 이미 돌았으면 같은 값을 다시 넣을 뿐이고(멱등), 돌지 않았으면
        // 여기서 채웁니다. 부품을 붙인 쪽이 여기라 순서를 확실히 알 수 있습니다.
        painting.EnsureInitialized();
        painting.SetOwnerLabel(ownerLabel);

        // 밤 보강(PaintingTouchUp)이 낮의 이젤과 같은 붓질을 그대로 재사용하도록,
        // 떼어낸 캔버스를 가리키는 CanvasPainter를 그림 자체에 붙여 둡니다.
        if (enableLocalTouchUp)
        {
            CanvasPainter canvasPainter = root.AddComponent<CanvasPainter>();
            canvasPainter.SetCanvas(canvas);
            root.AddComponent<PaintingTouchUp>();
        }

        // AddForce(ForceMode.VelocityChange)는 같은 프레임에 AddComponent된 Rigidbody에는
        // 조용히 적용되지 않는다(네이티브 physics body가 아직 등록 전) — 그 결과 이젤에서
        // "튀어나오는" 임펄스가 실제로는 한 번도 걸리지 않아, 그림이 캔버스 자리에서 그대로
        // 수직으로만 떨어져 이젤 바로 밑 바닥에 처박히는 것처럼 보였다. linearVelocity를
        // 직접 대입하면 같은 프레임에도 즉시 반영된다.
        rb.linearVelocity = canvasFrame.forward * 1.2f + Vector3.up * 1.5f;

        // 이젤에서 튀어나오는 순간에만 약한 회전을 겁니다. 손으로 놓을 때는 걸지
        // 않습니다 - 수직으로 들고 있던 그림은 수직으로 떨어져야 자연스럽고, 착지
        // 순간에 OnCollisionEnter가 넘어뜨려 줍니다.
        rb.angularVelocity = ToppleAxis(canvasFrame) * EjectTumbleSpin
            + Vector3.up * Random.Range(-0.5f, 0.5f);

        return painting;
    }
}
