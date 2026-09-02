# 플레이어 카메라 개발 규칙

이 문서는 `InGameScene`의 로컬 플레이어와 카메라 구현 기준을 정의한다.

## 기본 구조

```text
InGameEntryPoint
→ UnityChan 모델 로드
→ CharacterController 기반 로컬 플레이어 생성
→ CameraTarget 생성
→ PlayerCameraController가 카메라 전략 선택
```

UnityChan 원본 에셋은 다음 위치에서 관리한다.

```text
Assets/ThirdParty/UnityChan/
├─ Resources/UnityChan/Models/
├─ 00.UnityChanShader/
└─ License/
```

외부 모델을 가져올 때 모델만 복사하지 않는다. 모델이 참조하는 Material, Texture, Shader와 라이선스도 함께 보존한다. `.meta` 파일을 함께 가져와 기존 GUID 참조를 유지한다.

## 카메라 전략

시점별 동작을 `PlayerCameraController`의 조건문에 모두 넣지 않는다. 각 시점은 `ICameraViewStrategy`를 구현한다.

```text
PlayerCameraController
└─ ICameraViewStrategy
   ├─ FirstPersonCameraStrategy
   └─ ThirdPersonCameraStrategy
```

- `PlayerCameraController`: 입력, yaw/pitch, 현재 전략과 전략 교체를 관리한다.
- `FirstPersonCameraStrategy`: 카메라를 머리 위치에 배치하고 로컬 모델을 숨긴다.
- `ThirdPersonCameraStrategy`: 플레이어 뒤에 카메라를 배치하고 SphereCast로 벽 관통을 방지한다.
- `CameraStrategyContext`: 카메라 Transform, 추적 대상, 모델 표시 제어기를 전략에 전달한다.
- `LocalFirstPersonVisibility`: 1인칭에서 자신의 모델이 시야를 가리지 않게 Renderer 표시 상태를 관리한다.

새로운 시점을 추가할 때는 `ICameraViewStrategy` 구현을 추가하고 `CameraViewMode` 매핑에 등록한다.

## 입력 규칙

현재 프로젝트는 Unity Input System을 사용한다. 신규 플레이어 코드에서 레거시 `UnityEngine.Input` API를 사용하지 않는다.

| 입력 | 동작 |
|---|---|
| `WASD` | 카메라 방향 기준 이동 |
| `Left Shift` | 달리기 |
| `Space` | 점프 |
| `Left Click` | 맨손 공격 / 아이템 사용 (커서가 풀려 있으면 먼저 다시 잠금) |
| `E` | 아이템 줍기·내려놓기, 그림 들기·놓기, 일반 상호작용 |
| `F` | 그리기(낮 이젤) / 보강(밤) |
| `Q` | 밀기 |
| `R` | **그림 소지 중: 던지기 / 아이템 소지 중: 재장전** |
| `1` | 맨손으로 전환 (아이템은 버리지 않고 보관) |
| `2` | 보관한 아이템 다시 들기 |
| `F1` | 1인칭 전략 선택 |
| `F2` | 3인칭 전략 선택 |
| `V` | 1인칭·3인칭 토글 |
| `Escape` | 마우스 커서 잠금 해제 |

`R`이 두 가지 의미를 갖는 이유: 그림을 집으면 들고 있던 아이템이 자동으로 보관되므로
(`HeldItemUtility.Holster`), **그림 소지와 아이템 소지는 동시에 성립하지 않는다.**
그래서 새 바인딩을 만들지 않고 `PlayerInteractor`에서 상황으로 나눈다.
`F`가 그림 들기에서 그리기로 바뀐 것도 같은 방식이다 — `InputActionAsset`의 바인딩
이름(`Carry`/`Throw`)은 그대로 두고 의미만 바꾼다.

입력은 `Update()`에서 읽고 카메라 Transform의 최종 배치는 `LateUpdate()`에서 수행한다.

## 초기화와 예외

씬에 고정된 참조는 직렬화하고, 런타임에 생성되는 플레이어는 `Configure()`로 의존성을 전달한다. `AddComponent()` 직후에는 `Awake()`가 먼저 실행되므로 런타임 주입이 필요한 컴포넌트가 `Awake()`에서 무조건 예외를 던지지 않게 한다.

필수 참조는 사용 전에 검증하며 직접 작성하는 예외 메시지는 한글로 작성한다.

## 씬 연결

`InGameScene`에는 `InGameEntryPoint`만 배치한다. EntryPoint가 다음 런타임 오브젝트를 조립한다.

```text
LocalPlayer_UnityChan
├─ CharacterController
├─ OfflinePlayerController
├─ LocalFirstPersonVisibility
├─ UnityChanVisual
└─ CameraTarget

Main Camera
└─ PlayerCameraController
```

테스트용 맵 Collider가 하나도 없으면 EntryPoint가 `DevelopmentGround`를 생성한다. 실제 맵 Collider가 준비되면 이 임시 바닥 생성은 제거한다.
