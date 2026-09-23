using UnityEngine;

/// <summary>
/// 플레이어 소유의 집입니다. 전용 SphereCollider 트리거 존을 스스로 만들어(기존 벽
/// BoxCollider를 재사용하지 않음) 들려 있지 않은 Painting이 존 안에 들어오면 자동으로
/// 배달 처리합니다.
/// </summary>
public sealed class House : MonoBehaviour, IPaintingPlacementTarget
{
    [SerializeField] private string _ownerLabel = "";
    [SerializeField] private Transform _displaySlot;
    [SerializeField] private float _deliveryRadius = 4f;

    private const string InteriorRootName = "Interior";

    /// <summary>실내 경계를 넓히는 여유(m)입니다. 벽 두께와 문턱을 감안한 값입니다.</summary>
    private const float InteriorBoundsPadding = 0.5f;

    /// <summary>실내 판정 상자의 바닥(집 로컬 y)입니다. 집 원점이 지면입니다.</summary>
    private const float FloorLocalY = -0.5f;

    private Bounds _interiorBounds;
    private bool _interiorBoundsResolved;
    private bool _hasInteriorBounds;

    [Tooltip("화판에 거는 범위. 슬롯을 중심으로 한 상자의 크기(집 로컬 기준)다.")]
    [SerializeField] private Vector3 _easelZoneSize = new Vector3(5f, 4f, 5f);

    // 아래 값들은 집 크기에 따라 달라진다. 예전엔 Small 오두막(5.4 x 7.1) 값이 코드에 박혀
    // 있어서, 큰 집으로 바꾸면 깃발이 지붕에 묻히고 전시 슬롯이 어긋났다. 기본값은 그 Small
    // 값 그대로이고 HouseDoorSplitter 가 집마다 채운다.
    //
    // 전시 슬롯만은 이제 숫자로 두지 않는다. 오두막에 실내가 생긴 뒤로 이 좌표(문 앞 바깥)가
    // 그림을 집 밖 공중에 걸었다 — 집 치수는 프리팹에 있는데 좌표만 스크립트에 남은 탓이다.
    // 지금은 실내 이젤을 재서 쓰고(TryPlaceSlotOnInteriorEasel), 아래 값은 이젤을 못 찾았을
    // 때만 쓰는 예비다.
    [Tooltip("실내 이젤을 못 찾았을 때 쓰는 예비 슬롯. 문 앞(로컬 -Z)이다.")]
    [SerializeField] private Vector3 _displaySlotLocal = new Vector3(0f, 1.4f, -3.1f);

    [Tooltip("그림을 걸 실내 이젤의 경로(집 루트 기준). 비우면 예비 슬롯을 쓴다.")]
    [SerializeField] private string _interiorEaselPath = "Interior/Furniture/Stand_Easel_Standing";

    [Tooltip("이젤에 걸 때의 미세 조정. 슬롯 기준으로 x=오른쪽, y=위, z=그림이 보는 쪽.")]
    [SerializeField] private Vector3 _easelSlotOffset = Vector3.zero;

    [Tooltip("배달 존(SphereCollider 트리거)의 중심. 보통 전시 슬롯과 같은 자리다.")]
    [SerializeField] private Vector3 _deliveryZoneCenter = new Vector3(0f, 1.4f, -3.1f);

    [Tooltip("깃대 밑동. 지붕보다 높아야 깃발이 보인다.")]
    [SerializeField] private Vector3 _flagPoleLocal = new Vector3(0f, 5.4f, 2.2f);

    /// <summary>런타임에 만드는 깃발 조각의 이름입니다. 집 높이를 재는 쪽이 이것을
    /// 빼야 하므로(<see cref="HomeMarkerBeacon"/>) 이름을 상수로 꺼내 둡니다 — 문자열을
    /// 양쪽에 따로 적으면 한쪽만 바뀌었을 때 조용히 어긋납니다.</summary>
    public const string FlagObjectName = "Flag";
    public const string FlagPoleObjectName = "FlagPole";

    private static readonly Color OwnedFlagColor = new Color(0.32f, 0.75f, 0.36f);
    private static readonly Color RivalFlagColor = new Color(0.35f, 0.48f, 0.82f);
    private static readonly Color UnownedFlagColor = new Color(0.55f, 0.55f, 0.58f);

    private Renderer _flagRenderer;
    private bool _initialized;

    public string OwnerLabel => _ownerLabel;

    private void Awake()
    {
        EnsureInitialized();
    }

    /// <summary>Awake가 아직 돌지 않았을 수 있는 모든 공개 진입점에서 먼저 호출하는
    /// 멱등 초기화입니다. bool 필드가 아니라 SphereCollider 존재 여부로 판단해
    /// 재컴파일 후에도 중복 생성되지 않게 합니다.</summary>
    private void EnsureInitialized()
    {
        if (_flagRenderer == null)
        {
            Transform existingFlag = transform.Find(FlagObjectName);
            if (existingFlag != null)
            {
                _flagRenderer = existingFlag.GetComponent<Renderer>();
            }
        }

        if (GetComponent<SphereCollider>() != null)
        {
            _initialized = true;
            return;
        }

        SphereCollider zone = gameObject.AddComponent<SphereCollider>();
        zone.isTrigger = true;
        zone.radius = _deliveryRadius;
        zone.center = _deliveryZoneCenter;

        if (_displaySlot == null)
        {
            GameObject slotObject = new GameObject("PaintingDisplaySlot");
            _displaySlot = slotObject.transform;
            _displaySlot.SetParent(transform, false);

            if (!TryPlaceSlotOnInteriorEasel(_displaySlot))
            {
                LogPrinter.LogWarning(
                    $"[House] '{_interiorEaselPath}' 를 찾지 못해 그림을 집 밖 예비 자리에 겁니다. " +
                    "오두막 프리팹에 실내 가구가 없거나 경로가 바뀐 것입니다.", this);

                _displaySlot.localPosition = _displaySlotLocal;

                // 오두막 정면(문)은 로컬 -Z입니다(DrawingSliceBootstrap.BuildVillage가 문이
                // 마을 중심을 보도록 배치). 예비 슬롯은 문 앞에 있는데, 그림의 그려진 면은
                // 그림 로컬 +Z라서 그대로 두면 그림이 집 안쪽을 보게 됩니다 — 다가온
                // 사람에게는 뒷면만 보입니다. 180도 돌려 정면을 바깥으로 향하게 합니다.
                _displaySlot.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
        }

        BuildFlag();
        UpdateFlagColor();
        _initialized = true;
    }

    /// <summary>
    /// 그림이 이 집 <b>화판 앞</b>에 와 있는지입니다.
    /// </summary>
    /// <summary>
    /// 그림이 이 집 <b>화판 존</b> 안에 있는지입니다.
    /// </summary>
    /// <remarks>
    /// <b>배달 존과 완전히 다른 자리입니다.</b> 배달 존은 문 <b>바깥</b> 앞마당
    /// (z=-5.8 ~ -7.8)에 반경 4m 로 있고, 이젤은 집 <b>안쪽</b>(-3.1, 1.2, 0.2)에
    /// 있습니다 — 둘 사이가 6.8~8.6m 라 <b>이젤에 있는 그림은 배달 존 밖</b>입니다.
    ///
    /// 그래서 거는 판정에 "집 안에 있는가"(2415 소유권)를 쓰면 <b>영영 성립하지
    /// 않습니다</b>. 이젤에 다가갈수록 조건에서 멀어집니다. 실제로 그랬습니다.
    ///
    /// 반경이 아니라 <b>상자</b>인 것은, 이젤이 구석에 있어 반경으로는 "이젤 앞"과
    /// "문 앞"이 겹치기 때문입니다. 상자는 방 모양에 맞춰 인스펙터에서 조정합니다.
    /// </remarks>
    /// <summary>슬롯 기준 상대 좌표입니다(집 로컬 축). 진단용이며 슬롯이 없으면 zero 입니다.</summary>
    public Vector3 OffsetFromDisplaySlot(Vector3 worldPosition)
    {
        if (!_initialized) EnsureInitialized();
        if (_displaySlot == null) return Vector3.zero;

        return transform.InverseTransformPoint(worldPosition) -
            transform.InverseTransformPoint(_displaySlot.position);
    }

    /// <summary>이 자리가 화판 존 안인지입니다.</summary>
    public bool IsInEaselZone(Vector3 worldPosition)
    {
        if (!_initialized) EnsureInitialized();
        if (_displaySlot == null) return false;

        Vector3 offset = OffsetFromDisplaySlot(worldPosition);
        return Mathf.Abs(offset.x) <= _easelZoneSize.x * .5f
            && Mathf.Abs(offset.y) <= _easelZoneSize.y * .5f
            && Mathf.Abs(offset.z) <= _easelZoneSize.z * .5f;
    }

    public bool IsAtDisplaySlot(Painting painting) =>
        painting != null && IsInEaselZone(painting.transform.position);

    /// <summary>
    /// 그림이 이 집에 들어왔음을 서버에 알립니다.
    /// </summary>
    /// <remarks>
    /// <b>들고 있는 그림도 알립니다.</b> <b>남의 그림을 들고 자기 집에 들어오는 것</b>이
    /// 바로 소유권이 넘어가는 순간이라, 들려 있다고 걸러 내면 훔치기 기능 자체가
    /// 없어집니다. 화면(이젤에 걸기)은 별개이고 사람이 직접 합니다.
    ///
    /// 소유권을 여기서 정하지 않습니다. 서버가 정하고 2415로 알려 줍니다.
    /// </remarks>
    private void OnTriggerEnter(Collider other)
    {
        Painting painting = other.GetComponentInParent<Painting>();
        if (painting == null) return;

        ArtworkHouseReporter.ReportEntered(this, painting);
        SecureToThisHouse(painting);
    }

    /// <summary>
    /// 이 집 구역에 들어온 그림의 <b>귀속</b>을 이 집으로 옮깁니다. 화면은 건드리지
    /// 않습니다 — 바닥에 놓인 그림은 바닥에 그대로 있습니다.
    /// </summary>
    /// <remarks>
    /// <b>서버에 보내는 것과 원장에 적는 것을 둘 다 합니다.</b> 앞줄의 2414 보고는
    /// <b>호스트만</b> 보내는데(<see cref="ArtworkHouseReporter"/>), 점수 귀속을 읽는
    /// <c>MatchDirector.LockOwnership</c> 은 각 클라이언트의 <b>로컬 원장</b>을 봅니다.
    /// 여기서 적지 않으면 게스트 화면의 점수가 영영 안 바뀝니다.
    ///
    /// 두 진실이 따로 도는 것은 알고 있는 문제입니다 — 소유권 감사 문서를 보십시오.
    /// 이 메서드는 그 구조를 고치는 것이 아니라, 귀속 시점을 <b>이젤 배치에서 집 진입으로</b>
    /// 옮기는 것까지만 합니다.
    /// </remarks>
    private void SecureToThisHouse(Painting painting)
    {
        if (!_initialized) EnsureInitialized();
        if (painting.PaintingId == 0) painting.EnsureRegistered();
        if (painting.PaintingId == 0) return;

        PaintingAuthorityService.Ledger.Secure(painting.PaintingId, HouseId);
    }

    /// <summary>그림이 이 집에서 나갔음을 알립니다.</summary>
    /// <remarks>
    /// <b>나감을 안 보내면 서버가 계속 집 안이라고 믿습니다.</b> 훔쳐 온 그림을 다시
    /// 들고 나가도 소유권이 그대로 남아, 들고 튀는 쪽이 일방적으로 이깁니다.
    /// </remarks>
    private void OnTriggerExit(Collider other)
    {
        Painting painting = other.GetComponentInParent<Painting>();
        if (painting == null) return;

        // <b>이 집에 전시된 그림이 존을 벗어나는 것은 "나감"이 아닙니다.</b>
        //
        // 배달 존은 문 앞 반경 4m 인데, ReceivePainting 은 그림을 <b>실내 이젤</b>로
        // 순간이동시킵니다(TryPlaceSlotOnInteriorEasel). 그 자리가 존 밖이면 배달하는
        // 순간 OnTriggerExit 가 나면서 서버에 "집 밖" 으로 보고됩니다 — 들어가자마자
        // 나갔다고 하는 셈이라 소유권이 넘어가지 않고, 밖에 있는 것으로 판정돼
        // 빛기둥까지 섭니다.
        //
        // 실제 로그가 그랬습니다: house=10 → house=0, house=15 → house=0 …
        if (painting.CurrentHouse == this) return;

        ArtworkHouseReporter.ReportExited(this, painting);
    }

    // <b>자동 포획(OnTriggerStay)은 없앴습니다.</b> 예전에는 배달 존 안에 놓인 그림을
    // 집이 스스로 실내 이젤로 빨아들였습니다. 그래서 집 안에서 그림을 내려놓기만 해도
    // 이젤로 순간이동했고, 훔친 그림을 현관에 버려 둘 수도 없었습니다.
    //
    // 이제 거는 것은 <b>사람이 E 로</b> 합니다 — 아래 IPaintingPlacementTarget 구현이
    // 그 자리이고, 확정은 서버를 한 바퀴 돌아 모두의 화면에서 같이 걸립니다.
    // 귀속(점수)은 이것과 무관하게 집 구역에 들어오는 순간 정해집니다
    // (<see cref="SecureToThisHouse"/>).

    // ------------------------------------------------- IPaintingPlacementTarget

    private void OnEnable() => PaintingPlacementTargets.Register(this);

    private void OnDisable() => PaintingPlacementTargets.Unregister(this);

    /// <summary>화판 앞이라고 볼 거리입니다. 배달 존(4m)보다 좁습니다 — 마당에 서서
    /// 걸리면 "화판 앞에 갔을 때"가 아닙니다.</summary>
    /// <remarks>
    /// <b>거는 조건(<see cref="IsAtDisplaySlot"/>)과 같은 값이어야 합니다.</b> 예전에는
    /// 안내 문구는 사람 기준 2.2m, 실제 걸기는 그림 기준 2.6m 으로 <b>서로 다른 것을
    /// 재고</b> 있었습니다. 그러면 문구가 떠도 안 걸리거나 그 반대가 생겨, 플레이어는
    /// 무엇이 조건인지 알 수 없습니다.
    /// </remarks>
    public float PlacementRange => Mathf.Max(_easelZoneSize.x, _easelZoneSize.z) * .5f;

    public string PlacementPromptText => "E : 화판에 걸기";

    public Transform PlacementAnchor
    {
        get
        {
            if (!_initialized) EnsureInitialized();
            return _displaySlot;
        }
    }

    /// <summary>
    /// <b>내 집의 화판에 내 그림만</b> 걸 수 있습니다.
    /// </summary>
    /// <remarks>
    /// 두 조건을 다 봅니다.
    /// <list type="bullet">
    ///   <item>이 집의 주인이 <b>나</b>여야 합니다 — 남의 집에 대신 걸어 주지 못합니다.</item>
    ///   <item>그림을 그린 사람이 <b>이 집 주인</b>이어야 합니다 — 훔쳐 온 그림을 자기
    ///         화판에 거는 것은 규칙으로 막혀 있습니다. 그 그림의 <b>점수</b>는 여전히
    ///         훔쳐 온 사람 것이지만(집 진입 시점 귀속), 걸리지는 않고 바닥에 남습니다.</item>
    /// </list>
    /// </remarks>
    public bool CanAccept(CarryableObject held, Vector3 interactorPosition)
    {
        if (held == null || string.IsNullOrEmpty(_ownerLabel)) return false;
        if (!MatchIdentity.IsLocal(_ownerLabel)) return false;

        Painting painting = held.GetComponent<Painting>();
        if (painting == null || painting.OwnerLabel != _ownerLabel) return false;

        if (!_initialized) EnsureInitialized();
        if (_displaySlot == null) return false;

        // 이미 걸려 있으면 다시 걸 것이 없습니다.
        if (painting.CurrentHouse == this && !held.IsHeld) return false;

        // <b>거는 조건과 같은 판정입니다.</b> 예전에는 문구는 사람 기준 반경, 실제
        // 걸기는 그림 기준 반경으로 서로 다른 것을 재서, 문구가 떠도 안 걸렸습니다.
        return IsInEaselZone(interactorPosition);
    }

    public void PlaceLocally(CarryableObject held)
    {
        if (held == null) return;
        Painting painting = held.GetComponent<Painting>();
        if (painting != null) ReceivePainting(painting);
    }

    /// <summary>
    /// 실내 이젤 위에 전시 슬롯을 놓습니다. 이젤이 없으면 false입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>좌표를 적지 않고 잽니다.</b> 이 파일이 이미 한 번 같은 문제로 틀렸습니다 —
    /// 집 치수는 프리팹에 있는데 슬롯 좌표는 스크립트 상수라, 오두막을 큰 것으로 바꿨을 때
    /// 슬롯만 제자리에 남아 그림이 집 밖 공중에 걸렸습니다. 이젤의 <see cref="Renderer"/>
    /// 경계를 재서 쓰면 이젤을 옮기거나 다른 프리팹으로 바꿔도 그림이 따라갑니다.
    /// </para>
    /// <para>
    /// 경계의 <b>중심</b>에 놓는 이유는 그림 루트의 피벗이 액자 중심이기 때문입니다
    /// (<see cref="Painting.CreateFromCanvas"/>가 <c>collider.center = Vector3.zero</c>로 맞춰 둡니다).
    /// 이젤 중심과 액자 중심이 만나면 캔버스가 이젤에 얹힌 높이가 됩니다.
    /// </para>
    /// <para>
    /// 그림은 <b>방 안쪽</b>을 봅니다. 이젤은 벽에 붙어 있으므로 집 중심 쪽이 곧 방
    /// 안쪽입니다 — 이젤 프리팹의 어느 축이 정면인지 몰라도 됩니다. 그림의 그려진 면은
    /// 로컬 +Z라서 <see cref="Quaternion.LookRotation"/>이 그대로 맞습니다.
    /// </para>
    /// </remarks>
    private bool TryPlaceSlotOnInteriorEasel(Transform slot)
    {
        if (string.IsNullOrEmpty(_interiorEaselPath)) return false;

        Transform easel = transform.Find(_interiorEaselPath);
        if (easel == null) return false;

        // 렌더러가 하나도 없으면 아직 안 만들어진 가구입니다. 예비 자리로 물러납니다.
        if (!TryGetRendererBounds(easel, out Bounds _)) return false;

        // 이젤이 이미 방을 보고 있으므로 그 회전을 그대로 씁니다. 그림의 그려진 면은
        // 그림 로컬 +Z 이고, 기준 캔버스도 이젤 로컬 +Z 쪽에 붙어 있습니다.
        Quaternion rotation = easel.rotation;

        slot.SetPositionAndRotation(
            easel.TransformPoint(EaselCanvasBottomLocal)
                + Vector3.up * PaintingHalfHeight
                + rotation * _easelSlotOffset,
            rotation);
        return true;
    }

    /// <summary>자식까지 포함한 Renderer 경계입니다. 하나도 없으면 false입니다.</summary>
    private static bool TryGetRendererBounds(Transform root, out Bounds bounds)
    {
        bounds = default;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        bool has = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;

            if (!has)
            {
                bounds = renderers[i].bounds;
                has = true;
                continue;
            }

            bounds.Encapsulate(renderers[i].bounds);
        }

        return has;
    }

    /// <summary>이 집의 원장 ID입니다. 주인이 없으면 0입니다.</summary>
    public uint HouseId => PaintingActors.HouseIdOf(_ownerLabel);

    /// <summary>전시 슬롯 번호입니다. 지금은 집마다 슬롯이 하나뿐입니다.</summary>
    public const uint DisplaySlotId = 1;

    /// <summary>
    /// 이젤 로컬 기준 <b>캔버스가 얹히는 자리(밑변 중앙)</b>입니다.
    /// </summary>
    /// <remarks>
    /// <b>눈으로 맞춘 값이 아니라 메쉬를 재서 얻은 값입니다.</b> 같은 팩에 캔버스가 이미
    /// 얹힌 이젤(<c>Stand_Easel_Canvas_Horizontal_Blank</c>)이 있고, 그 메쉬는 서브메쉬가
    /// 둘입니다 — 나무(<c>M_12_Brown_LPUP</c>)와 캔버스(<c>M_58_White_LPUP</c>).
    /// 나무 서브메쉬는 <c>Stand_Easel_Standing</c> 과 <b>완전히 같은 메쉬</b>(둘 다 480
    /// 삼각형, 로컬 경계 center=(0,1.11,0.02) size=(0.67,2.22,0.78))라, 캔버스 서브메쉬의
    /// 로컬 위치를 그대로 옮겨 쓸 수 있습니다. 그 캔버스의 밑변 중앙이 (0, 0.87, 0.14)
    /// 입니다.
    ///
    /// <b>예전에는 렌더러 경계의 앞면을 썼습니다</b>(<c>bounds.center + forward *
    /// (frontExtent + .06f)</c>). 그것이 그림을 이젤 <b>앞으로 0.55m</b> 밀어냈는데 실제
    /// 캔버스는 0.12m 밖에 안 나와 있어, 그림이 이젤에서 <b>반 걸음 떠 있는</b> 것처럼
    /// 보였습니다. 경계 상자는 뒷다리까지 감싸므로 캔버스 자리와 무관합니다.
    /// </remarks>
    private static readonly Vector3 EaselCanvasBottomLocal = new Vector3(0f, 0.87f, 0.14f);

    /// <summary>
    /// 그림 높이의 절반입니다. 그림의 피벗은 캔버스 <b>중심</b>이므로
    /// (<c>Painting.Create</c> 가 루트를 프레임 중심에 만듭니다), 밑변을 이젤에 얹으려면
    /// 이만큼 올려야 합니다. 콜라이더 크기 (0.92, 1.16, 0.05) 의 절반입니다.
    /// </summary>
    private const float PaintingHalfHeight = 0.58f;

    /// <summary>
    /// 그림을 이 집에 배치합니다.
    ///
    /// <b>여기서 배치를 확정하지 않습니다.</b> 원장에 요청하고, 확정된 경우에만 화면을
    /// 옮깁니다 (CHS-028, ITM-019). 예전에는 <c>painting.SetHouse(this)</c>로 이 자리에서
    /// 소유·집·누적시간을 직접 고쳤는데, 그러면 호스트가 배치를 거부해도 화면은 이미
    /// 옮겨진 뒤입니다.
    /// </summary>
    public void ReceivePainting(Painting painting)
    {
        if (!_initialized)
        {
            EnsureInitialized();
        }

        if (painting == null)
        {
            return;
        }

        painting.EnsureRegistered();

        uint houseId = HouseId;
        PaintingRecord record = painting.Record;

        // 들고 있던 사람이 놓는 경우와, 낮 종료 자동 회수처럼 주체가 없는 경우를
        // 구분합니다. 후자는 actorId 0으로 보냅니다.
        uint actorId = record != null ? record.CarrierActorId : PaintingActors.None;

        PaintingAuthorityService.Authority.RequestPlace(
            painting.PaintingId,
            actorId,
            houseId,
            DisplaySlotId,
            houseId,
            result =>
            {
                if (!result.IsSuccess)
                {
                    return;
                }

                ApplyConfirmedPainting(painting);
            });
    }

    /// <summary>서버가 이미 확정한 배치를 요청 없이 화면에만 반영합니다.</summary>
    public void ApplyConfirmedPainting(Painting painting)
    {
        if (!_initialized)
        {
            EnsureInitialized();
        }

        if (painting != null)
        {
            HousePaintingDisplay wallDisplay = GetComponent<HousePaintingDisplay>();
            if (wallDisplay != null && wallDisplay.RefreshLayout()) return;
            painting.ApplyConfirmedPlacement(_displaySlot);
        }
    }

    /// <summary>The creator's own secured painting stays on their home easel for night touch-up.</summary>
    public void ApplyConfirmedEaselPainting(Painting painting)
    {
        if (!_initialized) EnsureInitialized();
        if (painting == null || _displaySlot == null) return;
        if ((painting.transform.position - _displaySlot.position).sqrMagnitude > .000001f ||
            Quaternion.Angle(painting.transform.rotation, _displaySlot.rotation) > .01f ||
            !painting.GetComponent<Rigidbody>().isKinematic)
            painting.ApplyConfirmedPlacement(_displaySlot);
    }

    public void SetOwner(string ownerLabel)
    {
        if (!_initialized)
        {
            EnsureInitialized();
        }

        _ownerLabel = ownerLabel;
        UpdateFlagColor();
    }

    /// <summary>
    /// 이 자리가 이 집의 <b>배달 존</b>(귀속을 정하는 구역) 안인지입니다.
    /// </summary>
    /// <remarks>
    /// 화판 존(<see cref="IsInEaselZone"/>)과 다릅니다. 이쪽은 집 둘레 4m 짜리 넓은
    /// 구역으로, 훔친 그림을 "집에 가져왔다"고 판정하는 자리입니다.
    /// </remarks>
    public bool IsInDeliveryZone(Vector3 worldPosition)
    {
        if (!_initialized) EnsureInitialized();

        SphereCollider zone = GetComponent<SphereCollider>();
        if (zone == null) return false;

        Vector3 center = transform.TransformPoint(zone.center);
        float radius = zone.radius * Mathf.Max(transform.lossyScale.x,
            Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
        return (worldPosition - center).sqrMagnitude <= radius * radius;
    }

    /// <summary>
    /// 이 자리가 <b>집 실내</b>인지입니다.
    /// </summary>
    /// <remarks>
    /// <b>배달 존만으로는 집 안을 덮지 못합니다.</b> 배달 존은 문 <b>바깥</b> 앞마당에
    /// 있습니다 — 오두막은 중심 z=-7.8 에 반경 4m 라 z 가 -11.8~-3.8 이고, 실내는
    /// z 가 -3.2~+4.7 입니다. <b>겹치는 구간이 사실상 없습니다.</b> 그래서 훔친 그림을
    /// 들고 집 안으로 <b>깊이 들어갈수록 "집 밖"으로 판정</b>되어, 안쪽에 내려놓으면
    /// 소유권이 넘어오지 않고 빛기둥도 꺼지지 않았습니다.
    ///
    /// 실내 가구(<c>Interior</c>)의 렌더러 경계를 그대로 씁니다. 집을 옮기거나 다른
    /// 오두막으로 바꿔도 따라갑니다 — 좌표를 상수로 박으면 그때 어긋납니다.
    /// </remarks>
    public bool IsInsideHouse(Vector3 worldPosition)
    {
        if (!_initialized) EnsureInitialized();
        if (!TryGetInteriorBounds(out Bounds localBounds)) return false;

        return localBounds.Contains(transform.InverseTransformPoint(worldPosition));
    }

    /// <summary>
    /// 실내 경계입니다. <b>집 로컬 기준</b>이라 집을 어디에 어느 방향으로 세워도 그대로
    /// 씁니다 — 월드 AABB 로 기억해 두면 집이 회전한 채 배치될 때 어긋납니다.
    /// 한 번 재고 기억합니다.
    /// </summary>
    private bool TryGetInteriorBounds(out Bounds localBounds)
    {
        if (_interiorBoundsResolved)
        {
            localBounds = _interiorBounds;
            return _hasInteriorBounds;
        }

        _interiorBoundsResolved = true;
        _hasInteriorBounds = false;
        localBounds = default;

        Transform interior = transform.Find(InteriorRootName);
        if (interior == null) return false;

        Renderer[] renderers = interior.GetComponentsInChildren<Renderer>();
        bool has = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;

            Bounds local = renderers[i].localBounds;
            Matrix4x4 toWorld = renderers[i].localToWorldMatrix;
            Vector3 min = local.min;
            Vector3 max = local.max;

            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                point = transform.InverseTransformPoint(toWorld.MultiplyPoint3x4(point));

                if (!has)
                {
                    localBounds = new Bounds(point, Vector3.zero);
                    has = true;
                    continue;
                }

                localBounds.Encapsulate(point);
            }
        }

        if (!has) return false;

        // 벽 두께와 문턱만큼 살짝 넓힙니다. 문 안쪽에 딱 붙여 놓았을 때 경계에 걸려
        // 밖으로 판정되는 일을 막습니다.
        localBounds.Expand(InteriorBoundsPadding);

        // 아래쪽만 바닥 밑까지 늘립니다. <c>Interior</c> 는 벽·천장 껍데기라
        // 오두막에서는 바닥보다 1.2m 위에서 시작합니다 — 그대로 쓰면 <b>바닥에 놓인
        // 그림이 상자 아래로 새어</b> "집 밖"이 됩니다. 위쪽은 늘리지 않습니다.
        Vector3 boundsMin = localBounds.min;
        Vector3 boundsMax = localBounds.max;
        boundsMin.y = Mathf.Min(boundsMin.y, FloorLocalY);
        localBounds.SetMinMax(boundsMin, boundsMax);

        // 배달 존과 실내 상자 사이에 틈을 남기지 않습니다. 오두막은 존이 z=-3.79 에서
        // 끝나는데 실내는 z=-3.45 에서 시작해, <b>문턱 33cm 가 어느 쪽에도 안 들어갑니다</b>.
        // 존에서 집 쪽으로 가장 가까운 점까지 상자를 늘려 둘을 맞붙입니다 — 문이 어느
        // 방향이든 배치된 존을 따라가므로 축을 박아 넣지 않습니다.
        SphereCollider deliveryZone = GetComponent<SphereCollider>();
        if (deliveryZone != null)
        {
            Vector3 towardHouse = localBounds.center - deliveryZone.center;
            if (towardHouse.sqrMagnitude > 0.0001f)
            {
                localBounds.Encapsulate(
                    deliveryZone.center + towardHouse.normalized * deliveryZone.radius);
            }
        }

        _interiorBounds = localBounds;
        _hasInteriorBounds = true;
        return true;
    }

    /// <summary>이 자리를 품고 있는 집입니다. 앞마당(배달 존)이든 실내든 잡습니다.</summary>
    public static House FindByDeliveryZone(Vector3 worldPosition)
    {
        foreach (House house in FindObjectsByType<House>(FindObjectsSortMode.None))
        {
            if (house == null) continue;
            if (house.IsInDeliveryZone(worldPosition) || house.IsInsideHouse(worldPosition))
                return house;
        }

        return null;
    }

    public static House FindByOwner(string ownerLabel)
    {
        if (string.IsNullOrEmpty(ownerLabel))
        {
            return null;
        }

        foreach (House house in FindObjectsByType<House>(FindObjectsSortMode.None))
        {
            if (house.OwnerLabel == ownerLabel)
            {
                return house;
            }
        }

        return null;
    }

    private void UpdateFlagColor()
    {
        if (_flagRenderer == null)
        {
            return;
        }

        // 4채 모두 주인이 생겼으므로(매치 참가자 4명) "내 집"을 색으로 계속 구분해 준다 —
        // 초록 = 내 집, 파랑 = 라이벌 집, 회색 = 주인 없음(정상적으로는 안 나오는 상태).
        Color flagColor = string.IsNullOrEmpty(_ownerLabel) ? UnownedFlagColor
            : MatchIdentity.IsLocal(_ownerLabel) ? OwnedFlagColor
            : RivalFlagColor;

        _flagRenderer.sharedMaterial.SetColor("_BaseColor", flagColor);
    }

    private void BuildFlag()
    {
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = FlagPoleObjectName;
        Destroy(pole.GetComponent<Collider>());
        pole.transform.SetParent(transform, false);
        pole.transform.localPosition = _flagPoleLocal;
        pole.transform.localScale = new Vector3(0.04f, 0.9f, 0.04f);
        SetRuntimeColor(pole, new Color(0.4f, 0.32f, 0.22f));

        GameObject flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        flag.name = FlagObjectName;
        Destroy(flag.GetComponent<Collider>());
        flag.transform.SetParent(transform, false);
        flag.transform.localPosition = _flagPoleLocal + new Vector3(0.18f, 0.65f, 0f);
        flag.transform.localScale = new Vector3(0.36f, 0.24f, 0.02f);
        _flagRenderer = flag.GetComponent<Renderer>();
        SetRuntimeColor(flag, UnownedFlagColor);
    }

    private static void SetRuntimeColor(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        if (renderer == null)
        {
            return;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader);
        material.SetColor("_BaseColor", color);
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
