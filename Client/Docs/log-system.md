# 로그 시스템 사용법

클라이언트 자체 코드의 로그는 `LogPrinter`를 사용한다.
카테고리는 `LogTag` enum으로 지정하며, 설정은
`Assets/Game/Core/Logging/LogPrinter.cs`의 `TagEnabled` 맵에서 관리한다.

## 일반 로그 활성화

모든 태그의 초기값은 `false`다. 필요한 항목만 코드에서 `true`로 변경한다.
맵은 기능별로 구분되어 있으며, 시스템 로그 그룹의 주석에는 `[Infra]`가 표시되어 있다.

```csharp
{ LogTag.Evaluation, true },
{ LogTag.GameLoop, false },
```

실행 중에도 설정할 수 있다. 변경값은 파일에 저장되지 않는다.

```csharp
LogPrinter.TagEnabled[LogTag.Evaluation] = true;
```

## 로그 출력

```csharp
LogPrinter.Log(LogTag.Evaluation, "[Evaluation] 평가 결과 수신");
LogPrinter.LogWarning("설정을 확인하세요.");
LogPrinter.LogError("처리에 실패했습니다.");
LogPrinter.LogException(exception);
```

- `Log`: 등록된 태그의 설정이 `true`일 때만 출력한다.
- `LogWarning`, `LogError`, `LogException`: 태그 없이 항상 출력한다.
- 모든 메서드는 마지막 인자로 Unity 오브젝트 참조를 전달할 수 있다.
  예: `LogPrinter.Log(LogTag.Settings, "설정 변경", this);`
- 기존 Wire·준비 패드 진단 토글이 있는 로그는 해당 토글도 활성화해야 한다.

## 새 태그 추가

`LogTag.cs`에 enum 값을 추가하고 `TagEnabled` 맵에도
`{ LogTag.NewTag, false }` 항목을 등록한다.
맵에 없는 태그로 `Log`를 호출하면 일반 로그를 생략하고
`[LogPrinter] (Tag Enabled 미등록) tag=...` 경고를 출력한다.
