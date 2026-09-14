using UnityEngine;

/// <summary>
/// 문 경첩을 회전합니다. 메인 주택은 DoorLock의 E 상호작용 상태를 따르며,
/// 이전 환경 프리팹은 기존 거리 기반 자동 열림을 유지합니다.
///
/// 문짝은 벤더 집 메쉬(House_Medieval_Small)에 통째로 붙어 있던 것을
/// <c>Tools > Third Party > 6. 오두막 문 분리</c>가 별도 메쉬로 떼어낸 것입니다. 이 컴포넌트는
/// 그 문짝을 매단 경첩(자기 자신)의 Y 회전만 건드립니다.
///
/// 상호작용(E) 대신 거리로 여는 이유는, 문이 게임 규칙에 관여하지 않는 순수 연출이기
/// 때문입니다 — <see cref="PaintingEasel"/>처럼 <c>IDrawInteractable</c>로 만들면 이젤 앞에서
/// 프롬프트가 겹치고, 그림 배달 동선에 클릭이 하나 더 끼어듭니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class HouseDoor : MonoBehaviour
{
    [Tooltip("E 키로 조작하는 DoorLock 상태를 따릅니다. 메인 주택에서 사용합니다.")]
    [SerializeField] private bool _manualInteraction;
    /// <summary>열렸을 때의 경첩 Y 각도. 음수가 집 바깥쪽입니다.</summary>
    [SerializeField] private float _openAngle = -85f;

    /// <summary>이 거리 안으로 들어오면 엽니다.</summary>
    [SerializeField] private float _openDistance = 3.5f;

    /// <summary>이 거리 밖으로 나가면 닫습니다. 여는 거리보다 넉넉해야 문턱에서
    /// 열림/닫힘이 덜덜 떨리지 않습니다.</summary>
    [SerializeField] private float _closeDistance = 4.5f;

    /// <summary>초당 회전 각도.</summary>
    [SerializeField] private float _speed = 220f;

    /// <summary>플레이어를 다시 찾기까지의 간격(초). 매 프레임 Find를 돌 이유가 없습니다.</summary>
    private const float PlayerSearchInterval = 0.5f;

    private Transform _player;
    private float _nextSearchTime;
    private bool _isOpen;
    private float _currentAngle;

    /// <summary>같은 집의 잠금장치입니다. 없으면 예전처럼 거리만 보고 열립니다.</summary>
    private DoorLock _lock;
    private bool _lockSearched;

    private void Update()
    {
        UpdateTargetState();

        float targetAngle = _isOpen ? _openAngle : 0f;
        if (Mathf.Approximately(_currentAngle, targetAngle))
        {
            return;
        }

        _currentAngle = Mathf.MoveTowards(
            _currentAngle, targetAngle, _speed * Time.deltaTime);
        transform.localRotation = Quaternion.Euler(0f, _currentAngle, 0f);
    }

    private void UpdateTargetState()
    {
        // 잠긴 문이 다가간다고 저절로 열리면 잠금장치가 아무 의미가 없습니다.
        // 이 컴포넌트는 연출이지만 규칙과 어긋나 보이면 안 됩니다.
        if (IsLockedShut())
        {
            _isOpen = false;
            return;
        }

        if (_manualInteraction)
        {
            _isOpen = _lock != null && _lock.State == eDoorLockState.Open;
            return;
        }

        if (_player == null && Time.time >= _nextSearchTime)
        {
            _nextSearchTime = Time.time + PlayerSearchInterval;

            // InGameEntryPoint가 캐릭터를 무엇으로 고르든 이 이름으로 세웁니다
            // (무기 쪽도 같은 이름으로 플레이어를 찾습니다).
            GameObject player = GameObject.Find("LocalPlayer_UnityChan");
            if (player == null)
            {
                OfflinePlayerController controller =
                    FindAnyObjectByType<OfflinePlayerController>();
                player = controller != null ? controller.gameObject : null;
            }

            _player = player != null ? player.transform : null;
        }

        if (_player == null)
        {
            _isOpen = false;
            return;
        }

        float distance = Vector3.Distance(_player.position, transform.position);
        if (!_isOpen && distance <= _openDistance)
        {
            _isOpen = true;
        }
        else if (_isOpen && distance >= _closeDistance)
        {
            _isOpen = false;
        }
    }

    /// <summary>같은 집에 잠금장치가 걸려 있는지입니다. 한 번만 찾아 캐시합니다 —
    /// 잠금장치는 밤 시작 시 설치되므로 못 찾았어도 다시 찾아 봐야 합니다.</summary>
    private bool IsLockedShut()
    {
        if (_lock == null)
        {
            if (!_lockSearched || Time.time >= _nextSearchTime)
            {
                _lock = GetComponentInParent<House>() is House house
                    ? house.GetComponentInChildren<DoorLock>()
                    : null;
                _lockSearched = true;
            }
        }

        return _lock != null && _lock.IsLocked;
    }
}
