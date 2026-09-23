using UnityEngine;

/// <summary>
/// 기절한 동안 머리 위에 별이 돌게 합니다.
///
/// <see cref="StunnableActor"/>는 타이머와 물리 제약만 들고 있어서, 맞은 쪽이 기절했는지
/// 화면으로는 알 수 없었습니다 — 실제로 "맞아도 아무 반응이 없다"로 나타났습니다. 판정과
/// 연출을 분리해 두는 것 자체는 맞지만, 연출을 아무도 안 붙이면 없는 기능과 같습니다.
///
/// 어떤 무기가 때렸는지와 무관하게 <b>맞은 쪽</b>에 붙습니다. 그래야 무기를 하나 추가할
/// 때마다 기절 연출을 다시 짜지 않아도 됩니다.
/// </summary>
/// <remarks>
/// <b><see cref="StunnableActor"/> 를 요구하지 않습니다.</b> 예전에는
/// <c>RequireComponent</c> 로 묶여 있었는데, 그러면 표시 전용 캐릭터(게스트 화면에
/// 보이는 남의 캐릭터)에 이 컴포넌트를 붙이는 순간 <see cref="StunnableActor"/> 가,
/// 이어서 그것이 요구하는 <c>Rigidbody</c> 까지 딸려 붙습니다. 이동을
/// <c>CharacterController</c> 가 맡는 캐릭터에 Rigidbody 가 끼면 둘이 서로 위치를 밀어
/// 캐릭터가 떨립니다. 그래서 판정원이 없을 때는 <see cref="SetStunned"/> 로 바깥에서
/// 상태를 받습니다.
/// </remarks>
public sealed class StunReaction : MonoBehaviour
{
    [Tooltip("기절한 동안 재생할 이펙트입니다. 루프 파티클이어야 합니다 — 기절이 풀릴 때 "
        + "이쪽에서 없애므로, 스스로 끝나는 이펙트를 넣으면 중간에 사라집니다.")]
    [SerializeField] private GameObject _stunEffect;

    [Tooltip("이펙트를 띄울 높이(m)입니다. 캡슐 머리 위에 오도록 잡습니다.")]
    [SerializeField] private float _height = 1.8f;

    [Tooltip("감전(전기 계열 무기)일 때 이펙트를 이만큼 키웁니다. 같은 별이라도 크면 "
        + "더 세게 맞은 것으로 읽힙니다.")]
    [SerializeField] private float _electricScale = 1.4f;

    /// <summary>기절 판정을 스스로 들고 있는 대상(더미·고양이·고래)입니다. 표시 전용
    /// 캐릭터에는 없으며, 그때는 <see cref="SetStunned"/> 가 대신합니다.</summary>
    private StunnableActor _actor;
    private GameObject _active;

    /// <summary>
    /// 별이 유지해야 할 자세입니다. 프리팹이 들고 있던 회전을 그대로 씁니다.
    /// </summary>
    /// <remarks>
    /// 원이 눕혀져 있는 것은 프리팹 루트의 X -90° 입니다. 여기에 <c>Quaternion.identity</c>
    /// 를 쓰면 그 값이 지워져 <b>접시가 칼날처럼 세로로 섭니다</b>.
    /// </remarks>
    private Quaternion _uprightRotation = Quaternion.identity;

    /// <summary>바깥에서 상태를 받고 있는지입니다. 받고 있으면 그쪽이 우선입니다.</summary>
    private bool _hasExternalSource;
    private bool _externalStunned;

    /// <summary>머리 위 여유(m)입니다. 정수리에 딱 붙으면 별이 머리에 묻힙니다.</summary>
    private const float OverheadGap = .25f;

    /// <summary>렌더러를 하나도 못 찾았을 때 쓰는 높이(m)입니다.</summary>
    private const float FallbackHeight = 1.8f;

    private void Awake()
    {
        _actor = GetComponent<StunnableActor>();
    }

    /// <summary>
    /// 바깥에서 기절 여부를 넣어 줍니다. 한 번이라도 부르면 그 뒤로는
    /// <see cref="StunnableActor"/> 대신 이 값을 봅니다.
    /// </summary>
    /// <remarks>
    /// 게스트 화면의 남의 캐릭터에는 <see cref="StunnableActor"/> 가 없습니다 — 기절은
    /// 호스트가 확정해 스냅샷 플래그로 옵니다. 그 플래그를 이미 읽고 있는
    /// <see cref="PlayerAnimatorDriver.SetStunned"/> 가 여기로 넘겨 줍니다.
    /// </remarks>
    public void SetStunned(bool stunned)
    {
        _hasExternalSource = true;
        _externalStunned = stunned;
    }

    /// <summary>지금 기절 상태인지입니다.</summary>
    private bool IsStunnedNow =>
        _hasExternalSource ? _externalStunned : (_actor != null && _actor.IsStunned);

    /// <summary>
    /// 이 캐릭터에 기절 연출을 답니다. 이미 있으면 그대로 둡니다.
    /// </summary>
    /// <remarks>
    /// <b>높이를 상수로 박지 않습니다.</b> 캐릭터마다 키가 다릅니다(토끼·병아리·돼지·
    /// 유니티짱). 하나로 고정하면 작은 캐릭터는 별이 붕 뜨고 큰 캐릭터는 머리에 묻힙니다.
    /// 렌더러 경계를 재서 정수리를 찾습니다 — 스킨을 바꿔도 따라갑니다.
    ///
    /// 이펙트를 못 찾아도 조용히 넘어갑니다. 서드파티 팩이 반출되지 않은 저장소에서
    /// 기절 판정까지 같이 죽으면 안 됩니다.
    /// </remarks>
    public static StunReaction Install(GameObject character)
    {
        if (character == null) return null;

        StunReaction existing = character.GetComponent<StunReaction>();
        if (existing != null) return existing;

        StunReaction reaction = character.AddComponent<StunReaction>();
        reaction.Configure(ResolveStarsPrefab(), ResolveOverheadHeight(character));
        return reaction;
    }

    private static GameObject ResolveStarsPrefab()
    {
        GameInstance instance = GameInstance.Instance;
        PrefabFactory prefabs = instance != null && instance.Services != null
            ? instance.Services.Prefabs
            : null;

        return prefabs != null &&
            prefabs.TryGetPrefab(ePrefabId.FX_STUN_STARS, out GameObject stars)
            ? stars
            : null;
    }

    /// <summary>정수리에서 <see cref="OverheadGap"/> 만큼 위입니다(루트 기준 로컬 높이).</summary>
    private static float ResolveOverheadHeight(GameObject character)
    {
        Renderer[] renderers = character.GetComponentsInChildren<Renderer>(true);
        float top = float.NegativeInfinity;

        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];

            // 파티클·트레일은 몸이 아닙니다. 총구 화염 하나가 하늘에 있으면 별이
            // 그 높이까지 올라갑니다.
            if (renderer == null || renderer is ParticleSystemRenderer ||
                renderer is TrailRenderer || renderer is LineRenderer)
            {
                continue;
            }

            top = Mathf.Max(top, renderer.bounds.max.y);
        }

        if (float.IsNegativeInfinity(top)) return FallbackHeight;

        return Mathf.Max(
            OverheadGap, top - character.transform.position.y + OverheadGap);
    }

    /// <summary>
    /// 프리팹에 미리 붙여 두지 못하는 대상(고양이·고래처럼 서드파티 원본을 건드리지 않고
    /// 런타임에 컴포넌트를 붙이는 경우)을 위해 값을 넣어 줍니다.
    ///
    /// <paramref name="height"/>는 머리 위 높이입니다. 대상마다 키가 달라서
    /// (고양이 1m, 더미 1.65m, 고래 1.8m) 하나로 고정하면 별이 몸에 파묻히거나 붕 뜹니다.
    /// </summary>
    public void Configure(GameObject stunEffect, float height)
    {
        _stunEffect = stunEffect;
        _height = height;
    }

    private void Update()
    {
        if (IsStunnedNow)
        {
            Show();
        }
        else
        {
            Hide();
        }
    }

    /// <summary>대상이 파괴될 때 이펙트만 남는 것을 막습니다 — 자식이 아니라 별도
    /// 오브젝트로 두기 때문에 부모가 사라져도 따라 사라지지 않습니다.</summary>
    private void OnDisable()
    {
        Hide();
    }

    private void Show()
    {
        if (_active != null || _stunEffect == null)
        {
            return;
        }

        float scale = _actor != null &&
            _actor.CurrentStunKind == StunnableActor.StunKind.Electric
            ? _electricScale
            : 1f;

        // <b>프리팹이 들고 있는 자세를 그대로 씁니다.</b> 별이 도는 원은 프리팹에서
        // 이미 눕혀져 있는데(루트가 X -90°), 여기서 Quaternion.identity 로 만들면 그 값이
        // 지워져 원이 <b>세로로</b> 섭니다 — 머리 위에 접시처럼 떠야 하는 것이 칼날처럼
        // 보였습니다.
        _active = CatalogWeaponFx.Spawn(
            _stunEffect, transform.position + Vector3.up * _height,
            _stunEffect.transform.rotation, scale);

        if (_active == null)
        {
            return;
        }

        // 몸이 구르는 동안에도 이 자세로 되돌립니다(LateUpdate). 프리팹 자세를 기억해
        // 두는 이유는, 자식으로 붙은 뒤에는 부모의 회전이 섞여 원래 값을 알 수 없기
        // 때문입니다.
        _uprightRotation = _active.transform.rotation;

        // 자식으로 달아 몸이 넉백으로 날아가도 별이 따라가게 합니다. 다만 몸이 구르는
        // 동안(블라스트) 회전 제약이 풀리므로, 회전은 따라가지 않도록 매 프레임 세웁니다.
        _active.transform.SetParent(transform, true);
    }

    private void LateUpdate()
    {
        if (_active == null)
        {
            return;
        }

        // 넘어져 구르는 몸을 따라 별까지 뒤집히면 기절 표시로 안 읽힙니다. 세우는 기준은
        // 프리팹이 들고 있던 자세입니다 — identity 로 세우면 눕혀 둔 원이 도로 섭니다.
        _active.transform.position = transform.position + Vector3.up * _height;
        _active.transform.rotation = _uprightRotation;
    }

    private void Hide()
    {
        if (_active == null)
        {
            return;
        }

        Destroy(_active);
        _active = null;
    }
}
