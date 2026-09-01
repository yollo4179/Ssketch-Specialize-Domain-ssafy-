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
[RequireComponent(typeof(StunnableActor))]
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

    private StunnableActor _actor;
    private GameObject _active;

    private void Awake()
    {
        _actor = GetComponent<StunnableActor>();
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
        if (_actor.IsStunned)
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

        float scale = _actor.CurrentStunKind == StunnableActor.StunKind.Electric
            ? _electricScale
            : 1f;

        _active = CatalogWeaponFx.Spawn(
            _stunEffect, transform.position + Vector3.up * _height, Quaternion.identity, scale);

        if (_active == null)
        {
            return;
        }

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

        // 넘어져 구르는 몸을 따라 별까지 뒤집히면 기절 표시로 안 읽힙니다.
        _active.transform.position = transform.position + Vector3.up * _height;
        _active.transform.rotation = Quaternion.identity;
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
