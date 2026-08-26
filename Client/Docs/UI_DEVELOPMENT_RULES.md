# UI 개발 규칙

이 문서는 `Assets/Game` 아래에서 UI를 추가하거나 수정할 때 따라야 하는 기준이다.
현재 구현된 `UIRoot`, `UIManager`, `UIBase`, `UI_StartBG`, `UIFonts` 구조를 기준으로 한다.

## 1. 기본 원칙

- 화면별 구현과 공통 UI 시스템을 분리한다.
- UI 자식 컴포넌트는 enum 바인딩으로 찾고 캐싱한다.
- 버튼 클릭 함수는 Inspector의 `On Click()`에 등록하지 않고 코드에서 등록한다.
- 화면은 직접 씬을 전환하거나 애플리케이션을 종료하지 않고 요청 이벤트를 발생시킨다.
- 여러 화면이 함께 쓰는 폰트와 에셋은 공용 영역에서 관리한다.
- Unity 에셋을 이동하거나 이름을 변경할 때 `.meta` 파일과 GUID를 보존한다.
- 직접 작성하는 예외 메시지는 원인을 바로 알 수 있도록 한글로 작성한다.

## 2. 디렉터리 규칙

UI는 기능 또는 화면을 먼저 나누고, 그 안에서 에셋 종류를 나눈다.

```text
Assets/Game/
├─ App/
│  ├─ Runtime/
│  │  ├─ Bootstrap/       GameInstance, AppServices
│  │  └─ EntryPoints/     씬과 UI 이벤트 연결
│  └─ Scenes/             Unity 씬
├─ Shared/
│  └─ Fonts/              공용 폰트와 TMP 폰트 생성 코드
└─ UI/
   ├─ <FeatureName>/
   │  ├─ Textures/        해당 기능 전용 이미지
   │  ├─ Prefabs/         해당 기능 전용 UI 프리팹
   │  └─ Animations/      해당 기능 전용 애니메이션
   ├─ Derived/            UIBase 파생 화면 구현
   ├─ Runtime/            공통 UI 시스템
   ├─ Shared/             여러 UI 기능이 공유하는 에셋
   └─ Atlases/            Sprite Atlas
```

예를 들어 시작 화면 전용 배경은 다음 위치에 둔다.

```text
Assets/Game/UI/StartScene/Textures/start_background.png
```

하나의 화면에서만 사용하는 에셋을 전역 `Textures` 폴더에 섞지 않는다. 두 개 이상의 기능에서 실제로 재사용할 때만 `UI/Shared`로 이동한다. 파일이 한두 개뿐이면 불필요하게 하위 폴더를 늘리지 않아도 된다.

## 3. 이름 규칙

- 구체적인 UI 화면 클래스는 `UI_<화면명>` 형식을 사용한다.
- 클래스 파일명과 클래스명을 동일하게 만든다.
- 자식 GameObject 이름은 바인딩 enum 멤버 이름과 정확히 일치시킨다.
- 버튼은 `StartButton`, `SettingsButton`처럼 역할 뒤에 타입을 붙인다.
- TMP 텍스트는 `StartLabel`, `SettingsLabel`처럼 고유한 이름을 사용한다.
- 여러 자식에 `Label`, `Button` 같은 중복 이름을 사용하지 않는다.
- 이미지 파일명은 역할을 알 수 있는 영문 이름을 사용한다.

```text
권장: start_background.png
비권장: testure_startlogo.png, image1.png
```

## 4. UI 레이어 선택

모든 UI는 용도에 맞는 `UIBase` 파생 레이어를 선택한다.

| 레이어 | 용도 |
|---|---|
| `UIFixed` | HUD, 조준점, 체력바처럼 항상 고정된 UI |
| `UIWindow` | 메인 메뉴, 인벤토리, 설정처럼 열고 닫는 일반 화면 |
| `UIPopup` | 보상 알림처럼 플레이를 완전히 막지 않는 강조 화면 |
| `UIModal` | 삭제, 결제, 로그아웃 확인처럼 반드시 응답해야 하는 화면 |
| `UIToast` | 잠시 표시되고 사라지는 짧은 알림 |
| `UISystem` | 로딩과 화면 페이드처럼 항상 최상단에 있어야 하는 UI |

일반 창의 포커스와 표시 순서는 직접 `SetAsLastSibling()`으로 조작하지 않는다. `UIWindow.OnPointerDown()`이 포커스를 요청하고 `UIManager`가 Window 순서를 변경하게 한다.

드래그 기능은 화면 상속 계층에 넣지 않는다. 필요한 오브젝트에 `UIDraggable` 컴포넌트를 조립해서 사용한다.

## 5. 자식 enum 바인딩

구체적인 UI 클래스는 타입별 중첩 enum을 정의한다.

```csharp
private enum Buttons
{
    StartButton,
    SettingsButton,
    ExitButton
}

private enum Texts
{
    StartLabel,
    SettingsLabel,
    ExitLabel
}
```

`OnInitialize()`에서 먼저 바인딩하고, 그 결과를 필드에 캐싱한다.

```csharp
Bind<Button>(typeof(Buttons));
Bind<TextMeshProUGUI>(typeof(Texts));

_startButton = GetButton((int)Buttons.StartButton);
_startLabel = Get<TextMeshProUGUI>((int)Texts.StartLabel);
```

바인딩 과정은 다음과 같다.

```text
enum 멤버 이름
→ 같은 이름의 자식 GameObject 검색
→ 해당 타입의 컴포넌트 캐싱
→ GetButton() 또는 Get<T>()로 접근
```

다음 규칙을 지킨다.

- enum 순서를 바꾸면 인덱스도 바뀌므로 enum과 접근 코드를 함께 수정한다.
- enum 이름과 Hierarchy 이름은 대소문자까지 동일해야 한다.
- 바인딩 실패를 조용히 무시하지 말고 초기화 단계에서 검증한다.
- enum 바인딩을 사용하는 자식은 `[SerializeField]`로 중복 연결하지 않는다.
- 외부 객체나 다른 UI처럼 현재 UI의 자식이 아닌 참조는 `[SerializeField]` 또는 생성자/초기화 인자로 연결한다.

## 6. 초기화와 검증 순서

파생 UI의 `OnInitialize()`는 다음 순서를 따른다.

```csharp
protected override void OnInitialize()
{
    base.OnInitialize();

    Bind<Button>(typeof(Buttons));
    Bind<TextMeshProUGUI>(typeof(Texts));

    CacheBindings();
    ValidateConfiguration();
    ApplyPresentation();
    RegisterListeners();
}
```

현재 코드처럼 메서드를 나누지 않고 작성해도 실행 순서는 유지한다.

1. 기반 클래스 초기화
2. enum 바인딩
3. 필드 캐싱
4. 필수 참조 검증
5. 폰트와 텍스트 같은 표시 상태 적용
6. 이벤트 리스너 등록

필수 컴포넌트가 없으면 이후 `NullReferenceException`이 발생하도록 두지 말고 의미 있는 `InvalidOperationException`을 발생시킨다.

예외 메시지는 한글로 작성하고 실패한 대상과 원인을 함께 표시한다.

```csharp
throw new InvalidOperationException("시작 버튼 바인딩에 실패했습니다.");
```

## 7. 버튼 이벤트 연결

버튼의 Inspector `On Click()` 목록은 비워 둔다. 클릭 리스너는 초기화 코드에서 등록한다.

버튼과 포인터 이벤트를 사용하는 씬에는 `EventSystem`과 현재 Input System에 맞는 `InputSystemUIInputModule`이 반드시 존재해야 한다. 현재 프로젝트에서는 `GameInstance`가 공용 EventSystem을 생성하고 기본 UI 액션을 연결한다.

```csharp
_startButton.onClick.AddListener(OnStartClicked);
```

화면 내부 클릭 함수는 화면 요청 이벤트만 발생시킨다.

```csharp
private void OnStartClicked()
{
    StartRequested?.Invoke();
}
```

씬 전환과 애플리케이션 종료 같은 상위 동작은 EntryPoint에서 처리한다.

```text
Button 클릭
→ UI_StartBG.OnStartClicked()
→ StartRequested
→ MainMenuEntryPoint.OnStartRequested()
→ SceneManager.LoadScene()
```

등록한 리스너와 C# 이벤트는 소유 객체가 파괴될 때 반드시 해제한다.

```csharp
_startButton.onClick.RemoveListener(OnStartClicked);
_startView.StartRequested -= OnStartRequested;
```

## 8. 공용 TMP 폰트

TMP 텍스트에는 TTF를 직접 지정하는 것으로 끝내지 않는다. 원본 폰트에서 생성한 `TMP_FontAsset`을 사용한다.

```text
StartFont.ttf
→ StartFont SDF.asset
→ UIFonts가 Resources.Load
→ 각 TMP_Text에 폰트와 Material 적용
```

공용 폰트는 다음 영역에서 관리한다.

```text
Assets/Game/Shared/Fonts/
├─ UIFonts.cs
├─ Editor/CommonTmpFontAssetGenerator.cs
└─ Resources/Fonts/
   ├─ StartFont.ttf
   └─ StartFont SDF.asset
```

새 TMP 텍스트에는 다음 호출로 공용 폰트를 적용한다.

```csharp
UIFonts.TryApplyDefault(label);
```

`UIFonts`는 `BeforeSceneLoad`에서 자동 초기화되며, 초기화 전에 `Default`가 요청되어도 지연 로드한다. 외부 코드에서 `Initialize()`를 직접 호출하지 않는다.

폰트 에셋을 재생성할 때는 다음을 확인한다.

- 표시할 한글 글리프가 Font Asset Atlas에 포함되어 있는가
- TMP 컴포넌트가 `LiberationSans SDF`를 참조하고 있지 않은가
- `m_sharedMaterial`이 현재 Font Asset의 Material을 참조하는가
- 열린 씬이 삭제된 이전 Atlas 또는 Material을 메모리에 들고 있지 않은가

## 9. 이미지 참조와 GUID

씬에 고정된 이미지는 `Image` 컴포넌트에 Sprite를 직접 연결한다. 해당 UI 코드에서 불필요한 `Resources.Load<Sprite>()` 경로 문자열을 만들지 않는다.

Unity는 경로가 아니라 `.meta`의 GUID로 씬 참조를 저장한다.

```text
PNG 파일
→ .meta GUID
→ Scene 또는 Prefab의 Image 컴포넌트가 GUID 참조
```

따라서 다음 규칙을 지킨다.

- 에셋은 가능하면 Unity Project 창에서 이동하거나 이름을 변경한다.
- 파일 탐색기에서 이동한다면 원본 파일과 `.meta`를 반드시 함께 이동한다.
- `.meta`를 삭제하거나 새로 만들지 않는다.
- 이동 후 씬 또는 프리팹의 Sprite 참조가 유지되는지 확인한다.
- 동적 로딩이 실제로 필요해지기 전에는 문자열 경로 관리 시스템을 추가하지 않는다.

`UIAtlasManager`와 `AtlasHandleCache`는 현재 구현이 비어 있으므로 Atlas 로딩이 이미 동작한다고 가정하지 않는다.

## 10. UI 소유권과 정리

`GameInstance`는 앱 전체 수명의 서비스 컨테이너인 `AppServices`를 소유한다. `AppServices`는 `IDisposable`을 구현하고 자신이 소유한 서비스를 정리한다.

```text
GameInstance
└─ AppServices
   └─ UIManager
```

정리 책임은 생성하고 소유한 쪽에 둔다.

```csharp
public void Dispose()
{
    if (_disposed)
    {
        return;
    }

    _disposed = true;

    // 소유한 멤버 정리
    UI.Clear();
}
```

- `GameInstance.OnDestroy()`는 `Services.Dispose()`를 호출한다.
- `AppServices.Dispose()`는 중복 호출되어도 안전해야 한다.
- UI EntryPoint는 자신이 구독한 이벤트를 해제하고 등록한 UI를 해제한다.
- `IDisposable`은 `System` 네임스페이스가 제공하는 .NET 인터페이스다.
- 이름은 객체의 의도를 표현한다. 소유한 자원을 정리하는 표준 수명 종료 메서드는 `Shutdown()` 대신 `Dispose()`를 사용한다.

## 11. 새 UI 화면 체크리스트

- [ ] `UI_<화면명>` 형식으로 `UI/Derived`에 클래스를 만들었다.
- [ ] 용도에 맞는 `UIFixed`, `UIWindow`, `UIPopup`, `UIModal`, `UIToast`, `UISystem`을 선택했다.
- [ ] 화면별 에셋을 `UI/<FeatureName>` 아래에 배치했다.
- [ ] 타입별 중첩 enum을 정의했다.
- [ ] enum 멤버와 자식 GameObject 이름을 일치시켰다.
- [ ] `OnInitialize()`에서 Bind, 캐싱, 검증, 표시 적용, 리스너 등록 순서를 지켰다.
- [ ] Inspector의 Button `On Click()`을 비워 두었다.
- [ ] 화면은 요청 이벤트만 발생시키고 EntryPoint가 상위 동작을 처리한다.
- [ ] TMP 텍스트에 `UIFonts` 공용 폰트를 적용했다.
- [ ] 등록한 리스너와 이벤트를 파괴 시점에 해제했다.
- [ ] 이미지 이동 시 `.meta`와 GUID를 보존했다.
- [ ] 컴파일 오류와 바인딩 경고가 없는지 확인했다.
