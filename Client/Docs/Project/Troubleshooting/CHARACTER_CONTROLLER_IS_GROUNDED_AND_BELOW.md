# CharacterController `isGrounded`·`CollisionFlags.Below` 트러블슈팅

- 작성일: 2026-09-08
- 대상: Unity `CharacterController`, 호스트 권위 이동 `3101~3104`
- 관련 구현: `CharacterMotor.cs`, `PredictiveCharacterMotor.cs`, `UdpService.cpp`
- 관련 증상: 약 50초 뒤 위치 동기화 중단, 호스트 공중 정지, 게스트 이동 정지

## 1. 결론

`CharacterController.isGrounded`는 캐릭터가 현재 바닥 위에 있는지를 매 순간 새로 검사하는
센서가 아니다. Unity가 관리하는 읽기 전용 값이며, **최근 `CharacterController.Move()`에서
바닥과 접촉했는지**를 나타낸다.

`CollisionFlags.Below`는 `Move()`가 반환하는 충돌 비트 중 하나로, 이번 이동 중
CharacterController 캡슐의 아래쪽이 지면에 닿았다는 뜻이다. `isGrounded`와 `Below` 모두
우리 코드가 `true`로 초기화하는 상태가 아니라 `Move()` 결과로 Unity가 갱신하는 상태다.

이 프로젝트는 한 tick의 이동을 다음처럼 두 번의 `Move()`로 나눈다.

```text
이전 tick의 수직 Move: 바닥과 충돌 → isGrounded = true
현재 tick의 수평 Move: 아래 방향 성분 없음 → isGrounded = false가 될 수 있음
중간 접지 검사: false를 읽어 수직 속도 초기화를 건너뜀
현재 tick의 수직 Move: 바닥과 충돌 → isGrounded = true
다음 tick의 수평 Move: 다시 false가 될 수 있음
```

마지막 수직 `Move()`가 접지를 다시 찾더라도, 수직 속도를 초기화하는 코드는 이미 그보다
앞에서 실행됐다. 다음 tick에서도 수평 `Move()`가 먼저 실행되므로 같은 실패가 반복됐다.

해결은 `isGrounded`에 값을 쓰는 것이 아니라 **수평 `Move()` 전에 읽은 접지 결과를 수직
속도 계산까지 보존하는 것**이다.

## 2. `Below`와 `isGrounded`의 차이

### `CollisionFlags.Below`

`CharacterController.Move()`는 `CollisionFlags`를 반환한다. 여러 방향의 충돌을 비트로
표현하며, 그중 `Below`는 아래쪽 충돌이다.

```csharp
CollisionFlags flags = controller.Move(movement);
bool hitGroundDuringThisMove = (flags & CollisionFlags.Below) != 0;
```

여기서 `Below`는 별도의 바닥 오브젝트나 레이어 이름이 아니다. **이번 `Move()`가 캡슐
아래쪽에서 충돌했음**을 나타내는 Unity 열거형 값이다.

### `CharacterController.isGrounded`

`isGrounded`는 Unity가 제공하는 읽기 전용 프로퍼티다.

```csharp
bool grounded = controller.isGrounded; // 읽기 가능
// controller.isGrounded = true;       // 대입 불가능
```

따라서 다음과 같이 이해해야 한다.

| 값 | 누가 갱신하는가 | 의미 |
|---|---|---|
| `CollisionFlags.Below` | `Move()`가 반환 | 이번 이동 중 아래쪽 충돌이 있었는가 |
| `isGrounded` | Unity | 최근 이동에서 지면에 닿았는가 |
| `_verticalVelocity` | 게임 코드 | 다음 수직 이동과 snapshot에 사용할 내부 Y 속도 |

직접 초기화해야 하는 것은 `isGrounded`가 아니라 게임 코드가 소유한
`_verticalVelocity`다.

## 3. 기존 코드가 실패한 순서

기존 권위 모터의 핵심 순서는 다음과 같았다.

```csharp
// 1. 수평 이동이 최근 충돌 결과를 갱신한다.
_controller.Move(horizontalMovement);

// 2. 수평 Move 직후 값만 검사한다.
if (_controller.isGrounded && _verticalVelocity < 0f)
{
    _verticalVelocity = _config.GroundedVelocity;
}

// 3. 접지를 놓쳤다면 중력이 기존 내부 속도에 계속 더해진다.
_verticalVelocity += _config.Gravity * deltaTime;

// 4. 여기서는 다시 바닥에 충돌할 수 있지만 속도 초기화 시점은 이미 지났다.
_controller.Move(Vector3.up * _verticalVelocity * deltaTime);
```

캐릭터의 실제 위치는 바닥 충돌로 막혀 거의 내려가지 않았다. 하지만 충돌로 이동량이
막히는 것과 `_verticalVelocity` 변수를 Unity가 자동으로 0으로 만드는 것은 별개다.
따라서 화면상 캐릭터는 바닥 위인데 내부 속도만 계속 작아졌다.

설정값이 중력 `-20m/s²`, tick rate 60Hz이면 한 tick마다 약 `-0.333m/s`가 더해진다.

```text
tick당 변화량 = -20 × (1 / 60) = 약 -0.333m/s
약 3000틱 = 약 50초
내부 Y 속도 ≈ -2 + (-0.333 × 3000) ≈ -1002m/s
```

## 4. 동기화 전체가 멈춘 이유

`CharacterMotor.CaptureState()`는 실제 위치뿐 아니라 내부 수직 속도도 snapshot에 넣는다.

```csharp
return new CharacterMotorState(
    _controller.transform.position,
    _visualRoot.eulerAngles.y,
    new Vector3(
        _lastMoveVelocity.x,
        _verticalVelocity,
        _lastMoveVelocity.z),
    _externalVelocity,
    IsGrounded,
    _isCarrying);
```

서버는 신뢰할 수 없는 UDP snapshot을 그대로 중계하지 않고 모든 속도가
`-1000~+1000` 범위의 유한한 값인지 검사한다.

```cpp
constexpr float MaximumAbsoluteVelocity = 1'000.0f;

if (!IsFiniteInRange(
        record.MotorVelocityY,
        MaximumAbsoluteVelocity))
{
    return "motor_velocity_y";
}
```

따라서 `MotorVelocityY < -1000`이 된 뒤에는 해당 3103 snapshot 전체가
`host_snapshot_malformed`로 거부됐다. UDP 전달 자체가 끊어진 것이 아니라 패킷은 서버에
도착했지만 안전 조건에 걸려 중계되지 않은 것이다.

```text
클라이언트 내부 Y 속도 발산
  → 3103의 MotorVelocityY가 -1000 미만
  → 서버 host_snapshot_malformed
  → 새 3104가 다른 클라이언트에 전달되지 않음
  → 10초 동안 정상 snapshot 없음
  → host_snapshot_stalled
  → 권위 세션 종료 및 원격 캐릭터 정지
```

로그의 `accepted_count=1500`, `last_host_tick=3000`도 이 계산과 맞는다. 호스트 시뮬레이션은
60Hz이고 snapshot은 약 30Hz이므로 3000 tick 동안 정상 snapshot 약 1500개가 전송된다.

서버의 `1000` 제한은 정상적인 방어 로직이다. 직접 원인은 클라이언트 모터의 내부 수직
속도가 실제 충돌 상태와 다르게 발산한 것이다.

### 4.1 실제 발생 로그

아래는 2026-09-08 실제 재현에서 문제를 확인한 서버 로그다. 같은 내용이 반복된 구간은
원인 판별에 필요한 첫 로그와 주기별 대표 로그만 남겼다.

```text
ClientSession Connected/SessionId: 1/SessionCount : 1
Login Success / PlayerId: 1 / Nickname:
[2026-09-08 06:34:54.735] [33168] [info] [room]
[event:room_created] "조민호2" 님이 방을 생성했습니다.
maximum_players=6 game_mode=0 is_private=0 player_id=1 room_id=1

ClientSession Connected/SessionId: 2/SessionCount : 2
[2026-09-08 06:35:16.942] [26732] [info] [room]
[event:room_joined] "조민호" 님이 입장하셨습니다.
player_count=2 player_id=2 room_id=1

[2026-09-08 06:35:16.943] [26732] [warning] [host_authority]
[event:host_snapshot_state_rejected] count=1 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:35:16.967] [33168] [warning] [host_authority]
[event:host_input_context_rejected] count=1 packet_id=3101
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:35:23.700] [33168] [warning] [host_authority]
[event:host_snapshot_state_rejected] count=3 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:35:23.701] [27304] [warning] [host_authority]
[event:host_input_context_rejected] count=3 packet_id=3101
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:14.515] [33168] [warning] [host_authority]
[event:host_snapshot_malformed] count=1 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:15.519] [34444] [warning] [host_authority]
[event:host_snapshot_malformed] count=31 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:16.518] [34444] [warning] [host_authority]
[event:host_snapshot_malformed] count=61 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:17.517] [34444] [warning] [host_authority]
[event:host_snapshot_malformed] count=91 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:17.766] [14236] [error] [host_authority]
[event:host_snapshot_stream_silent] room_id=1 silence_ms=3281
accepted_count=1500

[2026-09-08 06:36:22.795] [14236] [error] [host_authority]
[event:host_snapshot_stream_silent] room_id=1 silence_ms=8312
accepted_count=1500

[2026-09-08 06:36:23.522] [35020] [warning] [host_authority]
[event:host_snapshot_malformed] count=271 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:24.522] [34444] [warning] [host_authority]
[event:host_snapshot_malformed] count=301 packet_id=3103
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:24.809] [14236] [error] [host_authority]
[event:host_snapshot_stalled] room_id=1 host_player_id=1
world_epoch=3 authority_epoch=3 last_host_tick=3000 timeout_ms=10000

[2026-09-08 06:36:24.811] [35020] [warning] [host_authority]
[event:host_input_context_rejected] count=5 packet_id=3101
endpoint=172.30.1.1:56853 room_id=1 entity_id=1

[2026-09-08 06:36:24.887] [35020] [warning] [host_authority]
[event:host_clock_context_rejected] count=1 packet_id=9111
endpoint=127.0.0.1:58039 room_id=1 entity_id=2

[2026-09-08 06:36:25.891] [35020] [warning] [host_authority]
[event:host_clock_context_rejected] count=3 packet_id=9111
endpoint=127.0.0.1:58039 room_id=1 entity_id=2

[2026-09-08 06:37:24.120] [35020] [warning] [host_authority]
[event:host_clock_context_rejected] count=119 packet_id=9111
endpoint=127.0.0.1:58039 room_id=1 entity_id=2

[2026-09-08 06:38:43.280] [35020] [warning] [host_authority]
[event:host_clock_context_rejected] count=277 packet_id=9111
endpoint=127.0.0.1:58039 room_id=1 entity_id=2

... 06:36:24부터 06:38:43까지 같은 host_clock_context_rejected가 반복됨 ...
```

### 4.2 로그를 해석한 순서

| 시각/로그 | 의미 | 판단 |
|---|---|---|
| `06:34:54` 방 생성, `06:35:16` 입장 | 세션 두 개가 같은 `room_id=1`에 정상 연결됨 | 장애 전 TCP 방 생성·입장 경로는 정상 |
| `06:35:16`의 `state_rejected`, `context_rejected` | 참가 직후 새 epoch가 양쪽에 적용되는 짧은 경계에서 이전 context 패킷이 도착함 | 이후 정상 snapshot 1500개가 수락됐으므로 장기 정지의 직접 원인이 아님 |
| `06:36:14`의 첫 `host_snapshot_malformed` | 3103은 서버까지 도착했지만 snapshot 내부 값이 검증 조건을 벗어남 | UDP 수신 중단이 아니라 내용 검증 실패 |
| `count=1 → 31 → 61 → 91` | 약 30Hz로 들어오는 3103이 연속 거부됨 | 한 번의 유실이 아니라 호스트가 매번 잘못된 상태를 보냄 |
| `accepted_count=1500` | 마지막 정상 snapshot까지 서버가 1500개를 수락함 | 30Hz × 약 50초와 일치 |
| `last_host_tick=3000` | 마지막으로 정상 처리된 호스트 tick이 3000 부근에서 멈춤 | 60Hz × 약 50초와 일치하며 Y 속도 `-1000` 도달 계산과 일치 |
| `silence_ms=3281`, `8312` | 패킷이 아예 안 온 시간이 아니라 정상 수락된 snapshot이 더 이상 없는 시간 | malformed 연속 거부 결과 |
| `host_snapshot_stalled`, `timeout_ms=10000` | 10초 동안 정상 snapshot이 없어 서버가 권위 세션을 종료함 | 양쪽 원격 캐릭터가 마지막 정상 위치에서 멈춘 시점 |
| 이후 `host_clock_context_rejected`, `count=277` | 종료된 world/authority context로 게스트가 9111을 2분 이상 계속 보냄 | 정지 원인이 아니라 세션 종료 뒤의 2차 증상이며, 현재 수정에서는 전송을 중단함 |

당시 로그에는 어떤 필드가 범위를 벗어났는지가 없었지만, tick 수와 설정값을 코드에 대입하면
`MotorVelocityY`가 `-1000`을 넘는 시점과 일치했다. 수정된 서버는 같은 상황에서 다음처럼
실패 필드를 함께 출력하므로 이후에는 계산으로 추정하지 않아도 된다.

```text
[warning] [host_authority] [event:host_snapshot_malformed]
packet_id=3103 room_id=1 host_tick=3000 entity_id=1
invalid_field=motor_velocity_y
```

중요한 구분은 다음과 같다.

```text
host_snapshot_stream_silent = UDP 패킷이 반드시 안 왔다는 뜻이 아님
                            = 정상으로 수락할 snapshot이 일정 시간 없었다는 뜻

host_snapshot_malformed     = 서버가 3103을 실제로 수신함
                            = 내용이 안전 검증 조건에 걸려 중계를 차단함
```

## 5. 적용한 수정 코드

### 5.1 수평 Move 전 접지 보존

권위 모터는 수평 이동 직전에 접지 상태를 저장한다.

```csharp
private bool _groundedBeforeHorizontalMove;

private void MoveHorizontalWorld(
    Vector3 direction,
    Vector3 facing,
    bool isRunning,
    float deltaTime)
{
    _groundedBeforeHorizontalMove = IsGrounded;

    // 생략
    _controller.Move(
        (direction * speed + _externalVelocity) * deltaTime);
}
```

### 5.2 수평 Move 전후 값을 함께 사용

수직 이동에서는 저장한 값과 현재 값을 OR 조건으로 사용한다.

```csharp
public void MoveVertical(float deltaTime)
{
    _verticalVelocity = CalculateVerticalVelocity(
        _verticalVelocity,
        _groundedBeforeHorizontalMove,
        _controller.isGrounded,
        _config.GroundedVelocity,
        _config.Gravity,
        deltaTime);

    _groundedBeforeHorizontalMove = false;
    _controller.Move(Vector3.up * _verticalVelocity * deltaTime);
}
```

공유 계산 함수의 실제 규칙은 다음과 같다.

```csharp
public const float MaximumFallSpeed = 50f;

public static float CalculateVerticalVelocity(
    float currentVelocity,
    bool groundedBeforeHorizontalMove,
    bool groundedAfterHorizontalMove,
    float groundedVelocity,
    float gravity,
    float deltaTime)
{
    if ((groundedBeforeHorizontalMove || groundedAfterHorizontalMove) &&
        currentVelocity < 0f)
    {
        currentVelocity = groundedVelocity;
    }

    return Mathf.Max(
        currentVelocity + gravity * deltaTime,
        -MaximumFallSpeed);
}
```

이 조건의 의미는 다음과 같다.

- 수평 Move 전이나 후 중 하나라도 접지이고 Y 속도가 음수이면 접지 유지 속도로 되돌린다.
- 점프 직후 Y 속도는 양수이므로 접지 정보가 남아 있어도 점프 속도를 초기화하지 않는다.
- 전후 모두 접지가 아니면 실제 공중 상태이므로 중력을 계속 적용한다.
- 맵 이탈이나 접지 판정 실패가 계속돼도 낙하 속도는 `-50m/s` 아래로 발산하지 않는다.

`GroundedVelocity`가 `-2`이고 중력이 `-20`, 60Hz라면 접지 tick의 최종 내부 속도는 대략
`-2.333m/s`다. 작은 음수 값을 유지하는 이유는 컨트롤러를 바닥 방향으로 눌러 접지를
안정적으로 유지하기 위해서다.

### 5.3 예측 모터도 같은 계산 사용

게스트 예측 모터가 다른 규칙을 사용하면 30Hz 확정 snapshot을 받을 때마다 위치가
되감기므로 동일한 함수를 호출한다.

```csharp
bool canJump = previous.IsGrounded;

_controller.Move((horizontal + external) * deltaTime);

vertical = CharacterMotor.CalculateVerticalVelocity(
    vertical,
    canJump,
    _controller.isGrounded,
    _config.GroundedVelocity,
    _config.Gravity,
    deltaTime);

_controller.Move(Vector3.up * vertical * deltaTime);
```

여기서 `canJump`는 snapshot에서 복원한 접지 상태이면서 동시에 수평 Move 전 접지 상태다.

## 6. 왜 `isGrounded`를 직접 초기화하지 않는가

다음 처리는 Unity API상 불가능하다.

```csharp
_controller.isGrounded = true; // 컴파일되지 않음: 읽기 전용
```

가능하더라도 물리 충돌 결과를 임의로 덮으면 공중에서 점프하거나 경사면에서 잘못 접지되는
새 문제가 생긴다. 게임 코드가 해야 할 일은 다음 세 가지다.

1. `Move()`가 갱신하기 전에 필요한 접지 결과를 저장한다.
2. 저장한 접지 결과로 게임 코드 소유 상태인 `_verticalVelocity`를 보정한다.
3. 마지막 수직 `Move()`를 실행해 Unity가 다음 tick에 사용할 충돌 상태를 다시 갱신하게 한다.

즉, Unity의 읽기 전용 동작은 바꾸지 않고 두 번의 `Move()` 사이에서 필요한 정보를 잃지
않도록 호출 순서를 보완했다.

## 7. 회귀 테스트

수평 Move가 접지 결과를 지운 조건을 직접 만들어 3000 tick 이상 반복한다.

```csharp
[Test]
public void 수평_Move가_접지를_지워도_수직속도가_3000틱_동안_누적되지_않는다()
{
    float velocity = -2f;
    for (int tick = 0; tick < 3002; tick++)
    {
        velocity = CharacterMotor.CalculateVerticalVelocity(
            velocity,
            groundedBeforeHorizontalMove: true,
            groundedAfterHorizontalMove: false,
            groundedVelocity: -2f,
            gravity: -20f,
            deltaTime: 1f / 60f);
    }

    Assert.Greater(velocity, -3f);
    Assert.Less(velocity, -2f);
}
```

실제 공중 상태가 오래 지속될 때 종단속도 제한도 검증한다.

```csharp
[Test]
public void 공중_낙하속도는_종단속도를_넘지_않는다()
{
    float velocity = 0f;
    for (int tick = 0; tick < 10_000; tick++)
    {
        velocity = CharacterMotor.CalculateVerticalVelocity(
            velocity,
            groundedBeforeHorizontalMove: false,
            groundedAfterHorizontalMove: false,
            groundedVelocity: -2f,
            gravity: -20f,
            deltaTime: 1f / 60f);
    }

    Assert.AreEqual(
        -CharacterMotor.MaximumFallSpeed,
        velocity,
        0.0001f);
}
```

## 8. 재현 및 확인 기준

1. 호스트와 게스트를 같은 방에 입장시킨다.
2. 평지에서 호스트를 60초 이상 걷게 하고 점프도 반복한다.
3. 서버 로그에 `invalid_field=motor_velocity_y`와
   `host_snapshot_malformed`가 발생하지 않는지 확인한다.
4. 3000 tick 뒤에도 양쪽에서 상대 캐릭터 위치가 계속 갱신되는지 확인한다.
5. 맵 밖 낙하 조건에서는 `MotorVelocityY`가 `-50m/s`보다 작아지지 않는지 확인한다.

자동 테스트는 수직 계산과 제한을 검증한다. Unity의 실제 `CharacterController` 충돌과 두
클라이언트 네트워크 체감은 Play Mode에서 별도로 확인해야 한다.
