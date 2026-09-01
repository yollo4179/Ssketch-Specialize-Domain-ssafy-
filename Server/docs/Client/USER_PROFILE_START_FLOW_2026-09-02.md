# 시작 화면 사용자 프로필 흐름

## 결정 사항

- 로컬 게스트 프로필은 애플리케이션 루트 기준 `json/userProfils.json`에 저장한다.
- 파일명 `userProfils.json`은 현재 합의한 철자를 그대로 사용한다.
- 프로필에는 닉네임만 저장한다. 서버가 로그인할 때 발급하는 `PlayerId`는 저장하지 않는다.
- `UserProfileManager`가 JSON 읽기, 닉네임 검증, 저장, 메모리 상태 변경을 전담한다.
- 일반 기능은 `IReadOnlyUserProfile`만 참조해 닉네임을 직접 변경할 수 없다.
- 방 생성과 방 참가는 별도 닉네임 입력란을 사용하지 않고 현재 프로필 닉네임으로 로그인한다.

## 저장 위치와 형식

| 실행 환경 | 경로 |
|---|---|
| Unity Editor | `Client/json/userProfils.json` |
| Windows 빌드 | `<실행 파일 폴더>/json/userProfils.json` |

최초 실행 시 파일과 `json` 폴더가 없어도 정상이다. 유효한 닉네임을 처음 저장할 때 폴더와 파일을 생성한다. 로컬 사용자 데이터이므로 이 파일은 `Client/.gitignore`에서 제외한다.

```json
{
  "version": 1,
  "nickname": "슥캐칭"
}
```

파일이 없거나 JSON이 손상됐거나 닉네임이 규칙에 맞지 않으면 빈 프로필로 취급한다.

## 전역 소유권

```text
AppCompositionRoot
  └─ UserProfileManager 생성 및 Initialize
       ├─ LocalProfileStore: JSON 읽기/쓰기
       ├─ IReadOnlyUserProfile: 읽기 전용 상태 공개
       └─ ChangeNickname: 검증 후 저장하고 Changed 발행

AppServices
  ├─ UserProfile: 일반 기능용 IReadOnlyUserProfile
  └─ UserProfileManager: 프로필 편집 진입점용 관리자
```

`private IReadOnlyUserProfile _userProfile;`은 실제 `UserProfileManager`를 읽기 전용 인터페이스로 참조하는 필드다. `private`이므로 해당 클래스 내부에서만 접근할 수 있고, 인터페이스에 setter와 변경 메서드가 없으므로 이 참조를 통해서는 프로필을 수정할 수 없다. 이는 필드 재대입을 금지하는 C# `readonly` 키워드와는 다른 개념이다.

`Nickname`에는 setter가 없다. 저장이 성공한 뒤에만 메모리 상태를 바꾸므로 파일 쓰기 실패 시 화면과 파일의 값이 서로 달라지지 않는다.

## 시작 화면 상태

| 상태 | 안내 문구 | 닉네임 버튼 | 방 생성/방 참가 | 나가기 |
|---|---|---|---|---|
| 닉네임 없음 | 표시하지 않음 | 활성, `닉네임 생성` | 비활성 | 활성 |
| 닉네임 있음 | 좌상단 반투명 검은 박스에 노란색 40pt `<닉네임>님, 어서 오세요!` | 활성, `닉네임 변경` | 활성 | 활성 |

닉네임이 없을 때 모든 기능 버튼을 막되, 프로필을 만들 수 있는 닉네임 버튼과 프로그램을 종료할 수 있는 나가기 버튼은 유지한다.

메인 메뉴 버튼 순서는 `닉네임 생성/변경`, `방 생성`, `방 참가`, `나가기`다. 시작 화면의 모든 버튼은 마우스를 올렸을 때 기본 상태보다 밝아지는 동일한 Color Tint 규칙을 사용한다.

## UI 자식 바인딩

시작 화면에 고정으로 존재하는 `WelcomeBox`, `WelcomeLabel`, 버튼, 패널과 입력 필드는 씬 Hierarchy에 배치하고 `UIBase.Bind<T>()`의 enum 이름 기반 바인딩으로 캐싱한다. 고정 인사말을 코드에서 `new GameObject` 또는 `Instantiate`로 생성하지 않는다.

방 개수만큼 늘어나는 `UI_StartRoomRow`는 예외다. 실행 중 개수가 바뀌는 반복 행이므로 `UIBase`의 고정 자식 바인딩 대상이 아니며, 방 목록을 받을 때 생성한다.

## 처리 순서

### 앱 초기화

1. `AppCompositionRoot`가 `UserProfileManager`를 만든다.
2. `Initialize()`가 `json/userProfils.json`을 읽는다.
3. `AppServices.UserProfile`로 읽기 전용 프로필을 공개한다.
4. 시작 화면이 현재 닉네임을 받아 인사말과 버튼 상태를 갱신한다.

### 닉네임 생성 또는 변경

1. 사용자가 `닉네임 생성` 또는 `닉네임 변경`을 누른다.
2. 기존 닉네임 입력 패널에서 값을 입력한다.
3. `UserProfileManager.ChangeNickname()`이 문자 수, UTF-8 길이, 제어 문자를 검증한다.
4. 검증된 값을 JSON에 저장한다.
5. `Changed` 이벤트를 통해 시작 화면을 갱신한다.

### 방 생성과 방 참가

1. 시작 화면은 방 생성/참가 요청에 닉네임 입력값을 포함하지 않는다.
2. `MainMenuEntryPoint`가 `IReadOnlyUserProfile.Nickname`을 읽는다.
3. `LoginService.LoginAsync()`가 그 닉네임으로 서버 로그인을 수행한다.
4. 로그인 성공 후 방 생성 요청 또는 방 목록 조회/방 참가를 수행한다.

로그인 패킷과 서버 세션의 상세 흐름은 [로그인 TCP 패킷 페이로드 흐름](../LOGIN_TCP_PAYLOAD_FLOW.md), 문자열과 Room 패킷 계약은 [클라이언트 Lobby/WaitingRoom 데이터 계약](../Packets/CLIENT_ROOM_DATA_CONTRACT_2026-08-28.md)을 따른다.

## 테스트 범위

`UserProfileManagerTests`가 다음을 검사한다.

- 파일이 없을 때 빈 프로필로 초기화
- 닉네임 trim, JSON 저장, 재초기화 복원
- 잘못된 닉네임 거부
- 동일 닉네임 재입력 시 중복 변경 이벤트 방지
- 읽기 전용 계약에 setter가 없음
- 손상된 JSON을 빈 프로필로 처리

서버 저장소에는 `DummyClient/Test/Room/RoomCreateTest.cpp` 기반의 로그인 후 방 생성 실통신 테스트가 있다. 이는 실행 중인 서버가 필요한 수동 통합 테스트이며, 방 참가까지 검증하는 대응 테스트는 현재 없다.

## Unity에서 최종 확인할 항목

1. `json/userProfils.json`이 없는 상태로 시작하면 방 생성/방 참가 버튼이 비활성인지 확인한다.
2. 닉네임 저장 후 파일 경로와 JSON 내용을 확인한다.
3. 시작 씬 재진입 또는 앱 재실행 후 인사말과 활성 버튼이 복원되는지 확인한다.
4. 닉네임 변경 후 방 생성과 방 참가 로그인에 새 닉네임이 사용되는지 확인한다.
5. Test Runner의 EditMode에서 `UserProfileManagerTests`를 실행한다.
