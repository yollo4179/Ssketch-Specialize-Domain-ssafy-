# 역할 B Room 헤더 선언 결과 (2026-08-27)

## 0. 작업 범위

| 항목 | 수행 여부 | 비고 |
|---|---:|---|
| `Room.h` 선언 정리 | O | Room 상태, 조회, 입장, 퇴장 계약 선언 |
| `RoomManager.h` 선언 정리 | O | 생성, 조회, 삭제, ID 발급 계약 선언 |
| 함수 본문 구현 | O | 필요한 getter, 정책 변경, 입장·퇴장 구현 |
| `Room.cpp`, `RoomManager.cpp` 구현 | O | Create/Find/Remove/OnDestroy 포함 |
| 역할 A의 Session 계층 수정 | X | 역할 A 영역 보호 |
| 신규 `Player.h`, `RoomTypes.h` 작성 | O | 정식 ID·상태 타입과 Player 모델 구현 |
| Room 문자열 검증 구현 | O | `Room.cpp`에 제목·비밀번호 검증 및 변경 구현 |
| Debug 전용 독립 테스트 | O | `Server/Test/RoomValidationTest.cpp`의 `main()`으로 분리 |

## 1. 작성한 선언

### Room

- RoomId, 제목, 최대 인원, 공개 여부, 비밀번호, 방장 ID, 입장 순서가 보존되는 Player ID 목록을 상태로 선언했다.
- 생성 경로를 `CreateRoom` 정적 함수와 private 생성자로 제한했다.
- 조회 함수는 상태를 직접 노출하지 않고 값 또는 스냅샷을 반환하도록 선언했다.
- 입장 결과는 성공, 잘못된 Player, 중복 입장, 정원 초과, 비밀번호 불일치를 구분한다.
- 퇴장 결과는 성공, 잘못된 Player, 미입장을 구분한다.
- 방 제목과 비밀번호 변경 API를 선언하고, 빈 제목·제목 초과·필수 비밀번호 누락·비밀번호 초과 오류를 구분한다.
- 제목과 비밀번호 최대 길이는 각각 20자로 확정해 `static constexpr` 상수로 정의했다.
- 방 제목은 한글·영문 대소문자·숫자·공백을 허용한다.
- 비밀번호는 공백을 제외한 출력 가능한 ASCII 문자만 허용한다.
- 변경 검증 실패 시 기존 방 제목과 비밀번호를 유지한다.
- 복사 생성과 복사 대입을 금지했다.
- 멤버, 방장, 인원 조회 및 변경 보호용 `Mutex`를 선언했다.

### RoomManager

- 기존 공유 싱글톤 매크로를 유지했다.
- Room 생성, RoomId 조회, 일반 삭제, 빈 방 조건부 삭제, Room 수 조회를 선언했다.
- Room 저장소와 다음 RoomId를 동일한 Manager 잠금 경계에 두었다.
- Room은 전방 선언만 사용하여 헤더 의존성을 줄였다.
- 복사 생성과 복사 대입을 금지했다.

## 2. 설계 판단

- 현재 `PlayerId` 공통 별칭이 완성되지 않았고 `pch.h`에는 불완전한 class 전방 선언만 있다. 두 헤더를 독립적으로 정리하기 위해 Player 식별 값은 임시로 기반 타입인 `uint64`로 선언했다.
- `Player` 객체나 `ClientSession`의 shared pointer는 Room에 저장하지 않는다. 역할 B 계약의 순환 소유 방지 원칙을 따른다.
- 비밀번호 getter는 제공하지 않는다. 비밀번호는 Room 내부 입장 검증에만 사용한다.
- `RemoveRoomIfEmpty`는 마지막 Leave와 새 Join 사이의 경쟁을 줄이기 위해 삭제 직전 빈 상태를 다시 확인하는 구현 지점이다.
- 모든 함수 본문은 후속 `.cpp` 병합을 위해 의도적으로 작성하지 않았다.

## 3. 검증 기준 및 결과

| 검증 ID | 기준 | 결과 | 근거 |
|---|---|---:|---|
| RH-01 | 두 헤더에 `#pragma once`가 존재한다 | O | 파일 첫 선언 확인 |
| RH-02 | 미완성 멤버 선언과 누락된 세미콜론이 없다 | O | 헤더 정적 검토 |
| RH-03 | 함수 본문과 inline getter가 없다 | O | 모든 함수가 선언으로 종료 |
| RH-04 | Room이 Session 또는 ClientSession에 의존하지 않는다 | O | 관련 include와 멤버 없음 |
| RH-05 | Room이 Player 객체를 강하게 소유하지 않는다 | O | Player ID 값만 저장 |
| RH-06 | 비밀번호 원문을 반환하는 API가 없다 | O | getter 미제공 |
| RH-07 | 중복 입장, 정원 초과, 비밀번호 오류가 구분된다 | O | `JoinResult` 항목 확인 |
| RH-08 | 방장 승계를 구현할 입장 순서가 보존된다 | O | `vector<uint64>` 선언 |
| RH-09 | Manager 조회·삽입·삭제용 잠금이 있다 | O | `m_lock` 선언 |
| RH-10 | MSVC C++20 헤더 문법 검사가 성공한다 | O | `Room.cpp`, 강제 포함한 `RoomManager.h` 모두 `/Zs` 통과 |
| RH-11 | 실제 컴파일과 링크가 성공한다 | O | x64 Debug/Release 전체 솔루션 빌드 성공 |
| RH-12 | 비밀번호 변경 결과가 구분된다 | O | `ChangePassword`, `SettingResult` 선언 |
| RH-13 | 제목·비밀번호 길이 초과 결과가 구분된다 | O | 최대 20자, 21자부터 `RoomTitleTooLong` 또는 `PasswordTooLong` |
| RH-14 | 방 제목 허용 문자가 검사된다 | O | 한글·영문 대소문자·숫자·공백 외 입력 거절 |
| RH-15 | 비밀번호 허용 문자가 검사된다 | O | `!`부터 `~`까지 출력 가능한 ASCII만 허용 |
| RH-16 | 검증 실패가 기존 값을 변경하지 않는다 | O | 검증 성공 후에만 잠금 및 대입 수행 |
| RH-17 | 테스트 검증 코드가 Release에서 제외된다 | O | `main()` 내부 검증 구간을 `_DEBUG`로 보호 |
| RH-18 | Debug 독립 테스트가 성공한다 | O | 문자열, Room 정책, 참조 카운트 검증 후 프로세스 종료 코드 0 |
| RH-19 | `OnDestroy`가 Manager 소유 참조를 해제한다 | O | clear 전 use_count 2, clear 후 외부 참조만 남아 1 |
| RH-20 | RoomManager가 공통 UUID 발급기를 사용한다 | O | `UUIDUtils::FetchUUID()` 연결 |
| RH-21 | UUID 병렬 발급 결과가 중복되지 않는다 | O | 8개 스레드 × 1,000개 검사 |

X는 실패가 아니라 후속 구현·병합 전 미검증 상태다.

### 실행 검증 기록

- 실행일: 2026-08-27
- 컴파일러: Visual Studio 18 Insiders MSVC 14.51.36231 x64
- 언어 표준: C++20
- 검증 방식: 목적 파일과 실행 파일을 만들지 않는 `/Zs` 문법 검사
- `Room.h` 결과: O
- `RoomManager.h` 결과: O
- 링크 결과: O — x64 Debug/Release Server.exe 생성 확인
- 경고: 기존 `Server/pch.h`, `ServerCore/CorePch.h`, `ServerCore/Macros.h`에서 C4819/C4828 발생
- 신규 두 헤더 관련 오류: 없음
- Room 문자열 검증 실행 테스트: O — Debug CRT(`/MDd`)로 빌드 후 종료 코드 `0`
- 참조 카운트 기준: Manager map + 테스트 지역 변수에서 2, `OnDestroy()` 후 지역 변수만 남아 1, 마지막 reset 후 weak pointer 만료

## 4. 후속 구현 시 검증 항목

1. 유효한 생성 요청에서 RoomId가 1부터 중복 없이 발급되는지 확인한다.
2. 생성자는 첫 멤버이자 방장으로 한 번만 등록되는지 확인한다.
3. 중복 입장, 정원 초과, 비밀번호 불일치 때 상태가 바뀌지 않는지 확인한다.
4. 방장 퇴장 시 가장 먼저 입장한 잔존 Player로 방장이 승계되는지 확인한다.
5. 마지막 퇴장 후에만 `RemoveRoomIfEmpty`가 Room을 제거하는지 확인한다.
6. Manager 잠금을 잡은 상태로 Room의 입장·퇴장 로직을 실행하지 않는지 확인한다.
7. 제목과 비밀번호가 각각 20자일 때 성공하고 21자일 때 해당 `TooLong` 결과가 반환되는지 확인한다.
8. 비공개 방의 비밀번호를 빈 문자열로 변경하면 `PasswordRequired`가 반환되고 기존 비밀번호가 유지되는지 확인한다.
9. 방 제목에 한글과 숫자를 넣으면 성공하고 특수문자는 `InvalidRoomTitleCharacter`가 반환되는지 확인한다.
10. 비밀번호에 한글, 공백, 특수문자를 넣으면 `InvalidPasswordCharacter`가 반환되는지 확인한다.
11. 공개 방의 비밀번호 변경 시 `PublicRoomPasswordNotAllowed`가 반환되는지 확인한다.

### Debug 테스트 실행 계약

- 테스트 파일: `Server/Test/RoomValidationTest.cpp`
- 진입점: 독립 `main()`
- 성공: 프로세스 종료 코드 `0`
- 실패: 실패한 검증 순서에 해당하는 종료 코드 `1~31`
- Debug 빌드: 제목과 비밀번호 검증 사례 실행
- Release 빌드: 검증 구간을 실행하지 않고 종료 코드 `0` 반환
- 서버 실행 파일의 기존 `main()`과 충돌하지 않도록 Server 프로젝트에는 직접 등록하지 않고 별도 테스트 실행 파일로 빌드한다.

## 5. 트러블슈팅 포인트

### PlayerId 공통 타입 미완성

- 현상: `Server/pch.h`의 `class PlayerId;`는 64비트 식별자 별칭 정의가 아니다.
- 현재 대응: 헤더에서는 `uint64`를 Player 식별 값으로 사용했다.
- 병합 시 조치: `RoomTypes.h`에 `using PlayerId = uint64;`를 확정한 뒤 Room API와 멤버를 `PlayerId`로 일괄 교체한다.
- 주의: class 전방 선언과 같은 이름의 using 별칭은 함께 둘 수 없다.

### 문자열 글자 수 계산 기준

- 확정값: 방 제목과 비밀번호는 각각 최대 20자다.
- 현재 문자열 타입: Windows의 `std::wstring`을 사용한다.
- 계산 기준: 허용 문자를 ASCII로 제한했으므로 `std::wstring::size()`의 한 요소가 한 글자와 일치한다.
- 병합 시 조치: 20자와 21자 경계 테스트에 영문 대문자, 소문자, 혼합 입력을 포함한다.
- 한글, 이모지, 결합 문자는 허용 문자 검증에서 거절한다.
- 오류 원자성: 길이 검증 실패 시 기존 제목과 비밀번호를 변경하지 않는다.

### 구현 없는 선언의 링크 오류

- 현상: 현재 함수는 선언만 있으므로 호출 코드를 먼저 연결하면 unresolved external symbol이 발생한다.
- 조치: `Room.cpp`, `RoomManager.cpp` 병합과 프로젝트 파일 등록을 같은 검증 단위로 처리한다.

### 기존 공통 헤더 인코딩 경고

- 현상: MSVC 문법 검사에서 기존 공통 헤더에 C4819와 C4828이 발생했다.
- 영향: 이번 Room 헤더 선언은 오류 없이 통과했지만 개발자별 코드페이지에 따라 한글 주석이 손상될 수 있다.
- 역할 경계: `CorePch.h`와 `Macros.h`는 역할 A도 사용하는 공통 영역이므로 이번 작업에서 수정하지 않았다.
- 캡처: 빌드 출력에서 경고 코드와 대상 파일명만 보이도록 촬영하고 로컬 사용자 경로는 가린다.

### Debug CRT 링크 오류

- 최초 현상: `_DEBUG`만 정의한 수동 테스트 빌드에서 `_CrtDbgReport` 관련 LNK2019/LNK2001이 발생했다.
- 원인: 공통 헤더의 Debug 메모리 검사 매크로는 활성화됐지만 컴파일 명령이 Debug CRT를 사용하지 않았다.
- 해결: 테스트 빌드에 `/MDd`를 적용했다.
- 재검증: 링크 성공 및 테스트 종료 코드 `0` 확인.

### 빈 방 삭제 경쟁

- 현상: `IsEmpty` 확인 후 삭제 사이에 새 입장이 발생할 수 있다.
- 조치: `RemoveRoomIfEmpty` 구현에서 동일 Room 조회와 빈 상태를 삭제 직전에 재검증한다.

## 6. 캡처할 이미지

1. Visual Studio에서 `Room.h`의 public API와 private 상태가 함께 보이는 화면
2. `RoomManager.h`의 Create/Find/Remove 선언과 Room 컨테이너가 함께 보이는 화면
3. 이 문서의 RH-01~RH-21 검증 표가 보이는 화면
4. 후속 구현 후 x64 Debug 빌드 성공 화면과 Room 정책 테스트 결과 화면

캡처에는 private Room 비밀번호 원문, 로컬 사용자 경로, 개인 정보를 포함하지 않는다.
