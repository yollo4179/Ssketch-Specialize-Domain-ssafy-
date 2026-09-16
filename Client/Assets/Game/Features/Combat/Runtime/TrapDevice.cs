using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 바닥에 설치된 함정 하나입니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>설치한 사람만 봅니다. 하지만 모든 클라이언트가 자리를 압니다.</b> 이 둘을 나누는
/// 것이 설계의 핵심입니다 — 설치는 좌클릭 공격으로 처리되고, 그 결과(2708)는 방 전체에
/// 브로드캐스트되므로 모두가 같은 자리에 논리적 함정을 만듭니다. 다만 렌더러를 소유자
/// 외에는 꺼 두어 <b>보이지 않게</b> 합니다.
/// </para>
/// <para>
/// 그래서 새 패킷이 필요하지 않습니다. 화면에만 걸리는 효과(암전)는 밟은 사람의
/// 클라이언트가 자기 자리에서 판단하고, 기절·넉백처럼 권위가 필요한 것은 호스트가
/// 판정합니다 — 섬광탄(<see cref="FlashBlast"/>)과 같은 분담입니다.
/// </para>
/// <para>
/// 설치 직후 <see cref="ArmDelaySeconds"/> 동안은 발동하지 않습니다. 설치한 사람이
/// 자기 발밑에 놓은 함정에 그대로 걸리면 쓸 수가 없습니다. 이 유예가 끝나는 시점이
/// <b>남의 눈에서 사라지는 시점</b>과 같습니다 — 보이지 않게 되는 순간이 곧 위험해지는
/// 순간이라는 규칙이 플레이어에게도 읽힙니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class TrapDevice : MonoBehaviour
{
    /// <summary>설치 후 발동하지 않는 시간(초)입니다. 남의 눈에서 사라지는 시점과 같습니다.</summary>
    public const float ArmDelaySeconds = 1f;

    /// <summary>원판의 반지름(m)입니다. 이 안에 들어오면 밟은 것으로 봅니다.</summary>
    public const float TriggerRadius = 0.9f;

    /// <summary>
    /// 원판 두께의 스케일 값입니다. 실린더 기본 높이가 2라 <b>이 값의 두 배</b>가
    /// 실제 두께(m)입니다 — 0.012 면 2.4cm 짜리 판입니다.
    /// </summary>
    private const float DiscThickness = 0.012f;

    /// <summary>
    /// 지금 살아 있는 함정 전부입니다.
    /// </summary>
    /// <remarks>
    /// 호스트의 발동 판정과 페이즈 종료 회수가 이 목록을 훑습니다. 정적으로 들고 있는
    /// 대신 <see cref="OnDestroy"/>에서 반드시 빼야 합니다 — 씬을 옮겨도 남는 목록은
    /// 이 저장소에서 반복된 사고 유형입니다.
    /// </remarks>
    private static readonly List<TrapDevice> Live = new();

    public static IReadOnlyList<TrapDevice> All => Live;

    /// <summary>설치 순서입니다. 회수는 <b>먼저 놓은 것부터</b> 걷습니다.</summary>
    private static int _nextSequence = 1;

    private eTrapKind _kind;
    private uint _ownerEntityIdentifier;
    private bool _ownedByLocalPlayer;
    private float _armAt;
    private int _sequence;
    private float _effectSeconds;
    private PoolScope _poolScope;
    private Renderer[] _renderers;
    private bool _triggered;

    public eTrapKind Kind => _kind;

    /// <summary>설치한 사람의 엔티티 번호입니다. 0이면 오프라인 설치입니다.</summary>
    public uint OwnerEntityIdentifier => _ownerEntityIdentifier;

    /// <summary>유예가 끝나 이제 발동할 수 있습니다.</summary>
    public bool IsArmed => !_triggered && Time.time >= _armAt;

    /// <summary>
    /// 발동했을 때 효과가 지속되는 시간(초)입니다.
    /// </summary>
    /// <remarks>
    /// 종류마다 카탈로그의 다른 칸에서 옵니다 — 시야 방해는 BlindSeconds, 속박은
    /// StunSeconds 입니다. 설치할 때 정해 두고 함정이 들고 다닙니다. 발동 시점에 정의를
    /// 다시 찾으면, 그 사이 설치자가 휠로 종류를 바꿨을 때 엉뚱한 값을 쓰게 됩니다.
    /// </remarks>
    public float EffectSeconds => _effectSeconds;

    /// <summary>
    /// 함정을 설치합니다.
    /// </summary>
    /// <param name="ownedByLocalPlayer">
    /// 내 화면에 보여야 하는지입니다. 남이 설치한 것은 자리만 알고 그리지 않습니다.
    /// </param>
    public static TrapDevice Install(eTrapKind kind, Vector3 position,
        uint ownerEntityIdentifier, bool ownedByLocalPlayer, float effectSeconds,
        PoolScope poolScope)
    {
        if (kind == eTrapKind.None) return null;

        GameObject host = new GameObject("Trap_" + kind);
        host.transform.position = position;

        TrapDevice trap = host.AddComponent<TrapDevice>();
        trap._kind = kind;
        trap._ownerEntityIdentifier = ownerEntityIdentifier;
        trap._ownedByLocalPlayer = ownedByLocalPlayer;
        trap._armAt = Time.time + ArmDelaySeconds;
        trap._sequence = _nextSequence++;
        trap._effectSeconds = effectSeconds;
        trap._poolScope = poolScope;
        trap.BuildDisc();
        return trap;
    }

    /// <summary>
    /// 내가 설치한 함정 중 <b>가장 먼저 놓은</b> 것입니다. 없으면 <c>null</c> 입니다.
    /// </summary>
    /// <remarks>
    /// 회수 순서를 먼저 놓은 것부터로 정한 이유가 있습니다. 나중에 놓은 것부터 걷으면
    /// 방금 설치한 것을 실수로 되돌리기 쉽고, 오래된 함정이 계속 남아 자리를 잡아먹습니다.
    /// </remarks>
    public static TrapDevice FindOldestOwned(eTrapKind kind, uint ownerEntityIdentifier)
    {
        TrapDevice oldest = null;

        for (int i = 0; i < Live.Count; i++)
        {
            TrapDevice candidate = Live[i];
            if (candidate == null || candidate._triggered) continue;
            if (candidate._kind != kind) continue;
            if (candidate._ownerEntityIdentifier != ownerEntityIdentifier) continue;

            if (oldest == null || candidate._sequence < oldest._sequence) oldest = candidate;
        }

        return oldest;
    }

    /// <summary>내가 설치해 둔 개수입니다. 남은 설치 가능 수를 세는 데 씁니다.</summary>
    public static int CountOwned(eTrapKind kind, uint ownerEntityIdentifier)
    {
        int count = 0;

        for (int i = 0; i < Live.Count; i++)
        {
            TrapDevice candidate = Live[i];
            if (candidate == null || candidate._triggered) continue;
            if (candidate._kind == kind &&
                candidate._ownerEntityIdentifier == ownerEntityIdentifier)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>페이즈가 끝나면 남은 함정을 모두 걷습니다.</summary>
    public static void RecoverAll()
    {
        for (int i = Live.Count - 1; i >= 0; i--)
        {
            if (Live[i] != null) Destroy(Live[i].gameObject);
        }
    }

    /// <summary>
    /// 발동했음을 표시하고 스스로 사라집니다.
    /// </summary>
    /// <remarks>
    /// 발동을 표시하는 것이 먼저입니다. 파괴는 프레임 끝에 일어나므로, 표시하지 않으면
    /// 같은 프레임에 판정을 도는 다른 경로가 같은 함정을 또 발동시킵니다.
    /// </remarks>
    public void Consume()
    {
        _triggered = true;
        Destroy(gameObject);
    }

    /// <summary>
    /// 발동 연출을 냅니다. 종류에 따라 낼 것이 없으면 아무 일도 하지 않습니다.
    /// </summary>
    /// <remarks>
    /// <b>로켓런처와 같은 이펙트를 씁니다.</b> 크기가 반경에서 나오므로, 함정 반경(6.5)이
    /// 로켓(4.5)보다 크면 이펙트도 자동으로 커집니다 — 따로 값을 두면 반경을 조정할 때
    /// 연출만 옛 크기로 남습니다.
    ///
    /// 무엇을 그릴지는 함정이 알고, 누구에게 적용할지는 판정하는 쪽이 압니다. 무기에서
    /// 연출과 판정을 나눠 둔 것과 같은 분담입니다.
    /// </remarks>
    public void PlayTriggerEffect()
    {
        if (_kind != eTrapKind.Explosive) return;

        Vector3 center = transform.position;
        float radius = ExplosiveRadius;

        PooledParticleEffect.Spawn(_poolScope, ePrefabId.FX_VFXIMPACT_EXPLOSION_CORE,
            center, Quaternion.identity, 0.6f, radius / 1.6f);
        PooledParticleEffect.Spawn(_poolScope, ePrefabId.FX_VFXIMPACT_EXPLOSION_RING,
            center, Quaternion.identity, 0.6f, radius / 1.1f);

        CameraShake.ShakeAt(center, 1f);
        ExplosionAudio.Play(center, 1f);
    }

    /// <summary>폭발 함정의 반경(m)입니다. 판정과 연출이 같은 값을 씁니다.</summary>
    public const float ExplosiveRadius = 6.5f;

    /// <summary>이 자리가 함정 범위 안인지입니다. 높이 차이는 너그럽게 봅니다 —
    /// 바닥에 놓인 판이라 발끝과 원점의 높이가 조금씩 다릅니다.</summary>
    public bool Covers(Vector3 worldPosition)
    {
        Vector3 delta = worldPosition - transform.position;
        if (Mathf.Abs(delta.y) > 2f) return false;

        delta.y = 0f;
        return delta.sqrMagnitude <= TriggerRadius * TriggerRadius;
    }

    private void OnEnable() => Live.Add(this);

    private void OnDisable() => Live.Remove(this);

    private void Update()
    {
        // 유예가 끝나는 순간 남의 눈에서 사라집니다. 소유자에게는 계속 보입니다.
        if (!_ownedByLocalPlayer && Time.time >= _armAt)
        {
            SetVisible(false);
        }
    }

    /// <summary>
    /// 얇은 회색 원판을 만듭니다. 종류별로 색만 다릅니다.
    /// </summary>
    /// <remarks>
    /// 외부 모델 없이 실린더 하나로 만듭니다. 이 저장소가 집·갤러리·로켓을 프리미티브로
    /// 조립해 온 방식과 같습니다 — 로우폴리 톤이라 팩 에셋들과 섞여도 어색하지 않습니다.
    /// </remarks>
    private void BuildDisc()
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Disc";
        disc.transform.SetParent(transform, false);
        disc.transform.localScale =
            new Vector3(TriggerRadius * 2f, DiscThickness, TriggerRadius * 2f);

        // 판 자체가 물리에 걸리면 밟으러 다가온 사람이 판 위로 올라서서 범위 판정이
        // 어긋납니다. 발동 판정은 거리로만 합니다.
        Collider collider = disc.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        Renderer renderer = disc.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material = WeaponModelBuilder.BuildLitMaterial(TrapKindInfo.Color(_kind));
        }

        _renderers = GetComponentsInChildren<Renderer>(true);
        SetVisible(true);
    }

    /// <summary>
    /// 보이기/숨기기입니다. 오브젝트를 끄지 않고 <b>렌더러만</b> 끕니다.
    /// </summary>
    /// <remarks>
    /// 오브젝트를 끄면 <c>Update</c>가 멈춰 발동 판정도 함께 죽습니다. 보이지 않아도
    /// 밟으면 작동해야 하므로 그릴지 여부만 바꿉니다 — 1인칭에서 내 몸을 숨기는
    /// <see cref="LocalFirstPersonVisibility"/>와 같은 수법입니다.
    /// </remarks>
    private void SetVisible(bool visible)
    {
        if (_renderers == null) return;

        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null) _renderers[i].forceRenderingOff = !visible;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = TrapKindInfo.Color(_kind);
        Gizmos.DrawWireSphere(transform.position, TriggerRadius);
    }
}
