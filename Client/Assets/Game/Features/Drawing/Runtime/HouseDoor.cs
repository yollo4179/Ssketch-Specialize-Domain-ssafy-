using UnityEngine;

/// <summary>
/// 마을 오두막의 문을 플레이어가 다가오면 열고 멀어지면 닫습니다.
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
}
