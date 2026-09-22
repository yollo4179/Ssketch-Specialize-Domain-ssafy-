using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 지나가는 사람 쪽에서 풀이 눕고, 지나가면 천천히 일어섭니다.
/// </summary>
/// <remarks>
/// <para>
/// <b>왜 필요한가.</b> 풀을 아무리 많이 깔아도 뻣뻣하게 서 있으면 바닥에 붙은 무늬로
/// 보입니다. 사람이 지나갈 때 눕는 것 하나로 "저기 누가 지나간다"가 화면에 드러나고,
/// 풀숲이 통과할 수 있는 공간이라는 것도 알게 됩니다.
/// </para>
/// <para>
/// <b>셰이더 대신 트랜스폼을 씁니다.</b> 풀이 벤더(Synty) 재질을 그대로 쓰고 있어서,
/// 정점을 미는 셰이더로 가려면 재질을 전부 갈아야 합니다. 대신 <b>지금 사람 곁에 있는
/// 몇 포기만</b> 눕힙니다 — 반경 안에 드는 것은 보통 수십 개라, 1,000포기가 깔려 있어도
/// 매 프레임 만지는 것은 그중 일부입니다.
/// </para>
/// <para>
/// <b>격자에 미리 담아 둡니다.</b> 매 프레임 전체를 훑으면 포기 수에 비례해 비용이
/// 늘어납니다. 시작할 때 한 번 격자에 넣어 두면, 사람 주변 아홉 칸만 보면 됩니다.
/// </para>
/// <para>
/// 일어서는 중인 포기만 따로 들고 있다가 제자리에 닿으면 목록에서 뺍니다. 가만히 서
/// 있는 풀은 아무 비용도 쓰지 않습니다.
/// </para>
/// </remarks>
[DisallowMultipleComponent]
public sealed class GrassSway : MonoBehaviour
{
    [Tooltip("이 거리 안에 들어온 사람이 풀을 눕힙니다(m).")]
    [SerializeField] private float _radius = 1.35f;

    [Tooltip("가장 가까이 붙었을 때 눕는 각도입니다.")]
    [SerializeField] private float _maxBendDegrees = 55f;

    [Tooltip("눕는 속도입니다. 클수록 즉각 반응합니다.")]
    [SerializeField] private float _bendSpeed = 14f;

    [Tooltip("다시 일어서는 속도입니다. 눕는 것보다 느려야 지나간 자국이 남아 보입니다.")]
    [SerializeField] private float _recoverSpeed = 2.6f;

    [Tooltip("사람 목록을 다시 찾는 주기(초). 매 프레임 찾으면 낭비입니다.")]
    [SerializeField] private float _rescanSeconds = 0.5f;

    /// <summary>
    /// 사람을 <see cref="CharacterRig"/> 로 찾습니다. <b>한때 <c>CharacterController</c>
    /// 였는데, 그러면 화면마다 다른 사람만 풀을 눕혔습니다.</b>
    /// </summary>
    /// <remarks>
    /// <c>CharacterController</c> 는 <b>지금 이 클라이언트가 직접 움직이는</b> 캐릭터에만
    /// 켜져 있습니다. 원격 캐릭터는 스폰할 때 꺼 버립니다
    /// (<c>HostAuthorityCharacterSpawner.StripLocalOnlyComponents</c> — 켜 두면 로컬
    /// 플레이어와 서로 밀어내 둘 다 떨립니다).
    ///
    /// 그래서 켜져 있는 컨트롤러의 수가 <b>자리마다 달랐습니다</b>.
    /// <list type="bullet">
    ///   <item>게스트 화면 — 자기 것 하나뿐.</item>
    ///   <item>호스트 화면 — 자기 것 <b>과 모든 게스트의 권위 캐릭터</b>
    ///         (<c>HostAuthoritativeCharacter</c> 가 <c>CharacterMotor</c> 를 요구하므로
    ///         컨트롤러가 살아 있습니다).</item>
    /// </list>
    ///
    /// 그 결과가 "게스트가 밟으면 둘 다 보이는데, 호스트가 밟으면 호스트만 보인다" 였습니다.
    /// 풀이 눕는 것은 <b>연출</b>이므로 판정 부품이 아니라 <b>모든 화면에 반드시 있는</b>
    /// 것을 기준으로 삼아야 합니다. <see cref="CharacterRig"/> 는 로컬·원격·권위 캐릭터가
    /// 같은 프리팹에서 나와 셋 다 갖고 있고, 원격 스폰이 없으면 아예 실패시킵니다.
    /// </remarks>
    private CharacterRig[] _walkers;

    /// <summary>격자 한 칸의 크기(m)입니다. 반경보다 커야 아홉 칸으로 충분합니다.</summary>
    private const float CellSize = 2f;

    private readonly Dictionary<Vector2Int, List<int>> _grid = new Dictionary<Vector2Int, List<int>>();
    private readonly List<int> _settling = new List<int>();
    private readonly HashSet<int> _settlingSet = new HashSet<int>();

    private Transform[] _blades;
    private Quaternion[] _rest;
    private float _nextScan;

    /// <summary>
    /// 생성기가 무리마다 다른 값을 줍니다.
    /// </summary>
    /// <remarks>
    /// 풀과 관목은 같은 각도로 눕으면 안 됩니다. 풀은 발에 밟혀 넘어가지만 관목은 가지가
    /// 스치는 정도라, 같은 55도를 주면 덤불이 통째로 쓰러져 고장처럼 보입니다.
    /// </remarks>
    public void Configure(float radius, float maxBendDegrees, float recoverSpeed)
    {
        _radius = radius;
        _maxBendDegrees = maxBendDegrees;
        _recoverSpeed = recoverSpeed;
    }

    private void Awake()
    {
        var blades = new List<Transform>();
        var rest = new List<Quaternion>();

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform blade = transform.GetChild(i);

            // 돌은 눕지 않습니다. 같은 무리에 섞여 있어도 바위가 기울면 고장으로 보입니다.
            if (blade.name.Contains("Rock")) continue;

            int index = blades.Count;
            blades.Add(blade);
            rest.Add(blade.localRotation);

            Vector2Int cell = CellOf(blade.position);
            if (!_grid.TryGetValue(cell, out List<int> bucket))
            {
                bucket = new List<int>();
                _grid.Add(cell, bucket);
            }
            bucket.Add(index);
        }

        _blades = blades.ToArray();
        _rest = rest.ToArray();
    }

    private void Update()
    {
        if (_blades == null || _blades.Length == 0) return;

        if (Time.time >= _nextScan)
        {
            // 사람은 죽거나 새로 들어오므로 주기적으로 다시 찾습니다. 파괴된 것은
            // 여기서 걸러집니다.
            _walkers = FindObjectsByType<CharacterRig>(FindObjectsSortMode.None);
            _nextScan = Time.time + _rescanSeconds;
        }

        if (_walkers != null)
        {
            foreach (CharacterRig walker in _walkers)
            {
                if (walker == null || !walker.gameObject.activeInHierarchy) continue;
                Push(walker.transform.position);
            }
        }

        Settle();
    }

    /// <summary>한 사람 주변의 풀을 눕힙니다.</summary>
    private void Push(Vector3 position)
    {
        Vector2Int center = CellOf(position);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (!_grid.TryGetValue(new Vector2Int(center.x + dx, center.y + dz), out List<int> bucket)) continue;

            foreach (int index in bucket)
            {
                Transform blade = _blades[index];
                if (blade == null) continue;

                Vector3 away = blade.position - position;
                away.y = 0f;
                float distance = away.magnitude;
                if (distance > _radius) continue;

                // 가까울수록 더 눕습니다. 발밑에서 갑자기 꺾이지 않도록 제곱으로 완만하게.
                float strength = 1f - distance / _radius;
                strength *= strength;

                // 사람에게서 멀어지는 쪽으로 넘어뜨립니다 — 밀려난 것처럼 보여야 합니다.
                Vector3 axis = Vector3.Cross(Vector3.up, away.sqrMagnitude > .0001f ? away.normalized : Vector3.forward);
                Quaternion target = Quaternion.AngleAxis(_maxBendDegrees * strength, axis) * _rest[index];
                blade.localRotation = Quaternion.Slerp(
                    blade.localRotation, ToLocal(blade, target), Time.deltaTime * _bendSpeed);

                if (_settlingSet.Add(index)) _settling.Add(index);
            }
        }
    }

    /// <summary>눕혔던 풀을 제자리로 되돌립니다.</summary>
    private void Settle()
    {
        for (int i = _settling.Count - 1; i >= 0; i--)
        {
            int index = _settling[i];
            Transform blade = _blades[index];
            if (blade == null)
            {
                _settling.RemoveAt(i);
                _settlingSet.Remove(index);
                continue;
            }

            blade.localRotation = Quaternion.Slerp(
                blade.localRotation, _rest[index], Time.deltaTime * _recoverSpeed);

            // 눈으로 구별되지 않는 각도까지 오면 목록에서 뺍니다 — 남겨 두면 가만히 선
            // 풀에도 계속 비용이 듭니다.
            if (Quaternion.Angle(blade.localRotation, _rest[index]) < .6f)
            {
                blade.localRotation = _rest[index];
                _settling.RemoveAt(i);
                _settlingSet.Remove(index);
            }
        }
    }

    /// <summary>월드 기준으로 만든 목표 각도를 이 포기의 로컬 각도로 옮깁니다.</summary>
    private Quaternion ToLocal(Transform blade, Quaternion world) =>
        blade.parent != null ? Quaternion.Inverse(blade.parent.rotation) * world : world;

    private static Vector2Int CellOf(Vector3 position) => new Vector2Int(
        Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));
}
