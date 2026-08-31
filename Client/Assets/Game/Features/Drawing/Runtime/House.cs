using UnityEngine;

/// <summary>
/// 플레이어 소유의 집입니다. 전용 SphereCollider 트리거 존을 스스로 만들어(기존 벽
/// BoxCollider를 재사용하지 않음) 들려 있지 않은 Painting이 존 안에 들어오면 자동으로
/// 배달 처리합니다.
/// </summary>
public sealed class House : MonoBehaviour
{
    [SerializeField] private string _ownerLabel = "";
    [SerializeField] private Transform _displaySlot;
    [SerializeField] private float _deliveryRadius = 4f;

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
            Transform existingFlag = transform.Find("Flag");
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
        zone.center = new Vector3(0f, 1.4f, -3.1f);

        if (_displaySlot == null)
        {
            GameObject slotObject = new GameObject("PaintingDisplaySlot");
            _displaySlot = slotObject.transform;
            _displaySlot.SetParent(transform, false);
            _displaySlot.localPosition = new Vector3(0f, 1.4f, -3.1f);

            // 오두막 정면(문)은 로컬 -Z입니다(DrawingSliceBootstrap.BuildVillage가 문이
            // 마을 중심을 보도록 배치). 슬롯도 문 앞(-Z 3.1m)에 두는데, 그림의 그려진
            // 면은 그림 로컬 +Z라서 슬롯을 그대로 쓰면 그림이 집 안쪽을 보게 됩니다 —
            // 문 앞에서 다가온 사람에게는 뒷면만 보입니다. 180도 돌려 정면을 바깥으로
            // 향하게 합니다.
            _displaySlot.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        BuildFlag();
        UpdateFlagColor();
        _initialized = true;
    }

    private void OnTriggerStay(Collider other)
    {
        Painting painting = other.GetComponentInParent<Painting>();
        if (painting == null)
        {
            return;
        }

        CarryableObject carryable = painting.GetComponent<CarryableObject>();
        if (carryable != null && carryable.IsHeld)
        {
            return;
        }

        if (painting.CurrentHouse == this)
        {
            return;
        }

        // 폭발로 방금 튕겨 나간 그림은 잠시 붙잡지 않습니다. 배달 존이 반경 4m로 넓어서
        // 바로 재포획하면 날아가려는 순간 전시 위치로 빨려 들어갑니다.
        if (painting.IsHouseCaptureBlocked)
        {
            return;
        }

        ReceivePainting(painting);
    }

    public void ReceivePainting(Painting painting)
    {
        if (!_initialized)
        {
            EnsureInitialized();
        }

        painting.SetHouse(this);

        Rigidbody rb = painting.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // 이미 다른 집에 전시(=kinematic) 중이던 그림을 옮겨 받는 경우가 있다(도둑질,
            // 낮 종료 시 자동 회수). kinematic 상태에서 속도를 대입하면 Unity가 경고를
            // 찍으므로 아직 물리로 움직이는 중일 때만 정지시킨다 — PickupStunWeapon 등이
            // 쓰는 것과 같은 가드다.
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
        }

        painting.transform.SetPositionAndRotation(
            _displaySlot.position,
            _displaySlot.rotation);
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
            : _ownerLabel == MatchDirector.LocalPlayerLabel ? OwnedFlagColor
            : RivalFlagColor;

        _flagRenderer.sharedMaterial.SetColor("_BaseColor", flagColor);
    }

    private void BuildFlag()
    {
        GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pole.name = "FlagPole";
        Destroy(pole.GetComponent<Collider>());
        pole.transform.SetParent(transform, false);
        pole.transform.localPosition = new Vector3(0f, 5.4f, 2.2f);
        pole.transform.localScale = new Vector3(0.04f, 0.9f, 0.04f);
        SetRuntimeColor(pole, new Color(0.4f, 0.32f, 0.22f));

        GameObject flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
        flag.name = "Flag";
        Destroy(flag.GetComponent<Collider>());
        flag.transform.SetParent(transform, false);
        flag.transform.localPosition = new Vector3(0.18f, 6.05f, 2.2f);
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
