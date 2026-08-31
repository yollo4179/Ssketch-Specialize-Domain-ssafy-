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

    public string OwnerLabel => _ownerLabel;

    /// <summary>비어 있지 않은 동안 이 그림이 배달되어 있는 House입니다.</summary>
    public House CurrentHouse { get; private set; }

    /// <summary>이 그림이 마지막으로 놓여 있던 House입니다. 들어 올리면
    /// <see cref="CurrentHouse"/>는 비워지지만 이 값은 남습니다 — 완전판 §7.1(2)이
    /// "밤 페이즈 종료 시 바닥에 떨어진 그림은 마지막으로 있던 집의 주인에게" 귀속된다고
    /// 정했기 때문에, 들고 도망치다 떨군 그림의 소유자를 판정하려면 이 기록이 필요합니다.</summary>
    public House LastHouse { get; private set; }

    /// <summary>소유자가 아닌 누군가에게 들려 있던 누적 시간(초)입니다. House에 안전하게
    /// 배달되면 0으로 초기화됩니다.</summary>
    public float StolenHoldSeconds { get; private set; }

    private CarryableObject _carryable;

    private void Awake()
    {
        _carryable = GetComponent<CarryableObject>();
    }

    private void Update()
    {
        // 싱글 프로토타입이라 "들고 있는 사람 = 로컬 플레이어"로 단정한다. 멀티가 붙으면
        // 실제로 들고 있는 주체와 _ownerLabel을 비교하도록 바꿔야 한다.
        bool heldByNonOwner = _carryable != null && _carryable.IsHeld
            && _ownerLabel != MatchDirector.LocalPlayerLabel;
        if (heldByNonOwner)
        {
            StolenHoldSeconds += Time.deltaTime;
        }

        if (_carryable != null && _carryable.IsHeld && CurrentHouse != null)
        {
            CurrentHouse = null;
        }
    }

    public void SetOwnerLabel(string ownerLabel)
    {
        _ownerLabel = ownerLabel;
    }

    public void SetHouse(House house)
    {
        CurrentHouse = house;

        if (house == null)
        {
            return;
        }

        LastHouse = house;

        if (house.OwnerLabel == _ownerLabel)
        {
            StolenHoldSeconds = 0f;
        }
    }

    /// <summary>
    /// canvasFrame/canvas를 현재 부모에서 떼어내 새 Painting 루트로 옮기고, 이젤에서
    /// 튀어나오는 듯한 작은 임펄스를 줍니다.
    /// </summary>
    public static Painting CreateFromCanvas(
        Transform canvasFrame,
        Transform canvas,
        string ownerLabel)
    {
        GameObject root = new GameObject($"Painting ({ownerLabel})");
        root.transform.SetPositionAndRotation(canvasFrame.position, canvasFrame.rotation);

        canvasFrame.SetParent(root.transform, true);
        canvas.SetParent(root.transform, true);

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeRotationX
            | RigidbodyConstraints.FreezeRotationZ;

        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0.62f, 0f);
        collider.size = new Vector3(0.92f, 1.16f, 0.05f);

        root.AddComponent<CarryableObject>();
        Painting painting = root.AddComponent<Painting>();
        painting.SetOwnerLabel(ownerLabel);

        // 밤 보강(PaintingTouchUp)이 낮의 이젤과 같은 붓질을 그대로 재사용하도록,
        // 떼어낸 캔버스를 가리키는 CanvasPainter를 그림 자체에 붙여 둡니다.
        CanvasPainter canvasPainter = root.AddComponent<CanvasPainter>();
        canvasPainter.SetCanvas(canvas);
        root.AddComponent<PaintingTouchUp>();

        // AddForce(ForceMode.VelocityChange)는 같은 프레임에 AddComponent된 Rigidbody에는
        // 조용히 적용되지 않는다(네이티브 physics body가 아직 등록 전) — 그 결과 이젤에서
        // "튀어나오는" 임펄스가 실제로는 한 번도 걸리지 않아, 그림이 캔버스 자리에서 그대로
        // 수직으로만 떨어져 이젤 바로 밑 바닥에 처박히는 것처럼 보였다. linearVelocity를
        // 직접 대입하면 같은 프레임에도 즉시 반영된다.
        rb.linearVelocity = canvasFrame.forward * 1.2f + Vector3.up * 1.5f;

        return painting;
    }
}
