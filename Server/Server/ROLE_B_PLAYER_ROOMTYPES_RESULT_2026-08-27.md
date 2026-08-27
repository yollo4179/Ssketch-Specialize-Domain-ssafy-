# 역할 B Player·RoomTypes 구현 및 검증 결과 (2026-08-27)

## 0. 작업 범위

| 항목 | 결과 | 비고 |
|---|---:|---|
| `RoomTypes.h` | O | ID, invalid 값, 결과 enum, 인원 정책 정의 |
| `Player.h/.cpp` | O | 생성, 조회, 단일 Room 상태 전이 구현 |
| Room 타입 연결 | O | 임시 `uint64` Player 식별자를 `PlayerId`로 교체 |
| RoomManager 타입 연결 | O | PlayerId와 UUIDUtils 사용 |
| 빈 방 삭제 경쟁 보완 | O | 빈 Room을 Closing으로 전환 후 제거 |
| Visual Studio 프로젝트 등록 | O | 역할 B 소스·헤더 등록 |
| 역할 A Session 파일 수정 | X | 역할 경계에 따라 수정하지 않음 |

## 1. 확정 정책

- `RoomId`, `PlayerId`: `uint64`
- invalid 값: `0`
- Room 최대 인원: 6명
- Room 제목 및 비밀번호 최대 길이: 각각 20자
- Player는 현재 RoomId를 `m_nowRoomId`로 저장하고 Room 또는 Session을 소유하지 않는다.
- Player가 이미 RoomId를 보유하면 다른 Room 입장을 거절한다.
- 마지막 멤버 퇴장 후 Manager 제거를 시작할 때 Room을 Closing 상태로 전환한다.
- Closing Room은 외부 shared pointer가 남아 있어도 신규 입장을 거절한다.

## 2. 검증 기준과 결과

| ID | 검증 항목 | 합격 기준 | 결과 |
|---|---|---|---:|
| PRT-01 | Player 생성 | ID 0 거절, 유효 ID 생성 성공 | O |
| PRT-02 | 초기 상태 | current RoomId가 0 | O |
| PRT-03 | 단일 Room | 두 번째 Room 입장 거절 | O |
| PRT-04 | 잘못된 Leave | 다른 RoomId Leave에서 상태 유지 | O |
| PRT-05 | 정상 Leave | current RoomId가 0으로 복귀 | O |
| PRT-06 | 인원 하한 | maxPlayers 0 생성 거절 | O |
| PRT-07 | 인원 상한 | maxPlayers 7 생성 거절 | O |
| PRT-08 | Closing | 제거된 빈 Room의 신규 Enter 거절 | O |
| PRT-09 | UUID 소비 순서 | 잘못된 생성 요청이 UUID를 소비하지 않음 | O |
| PRT-10 | Debug 단위 테스트 | 종료 코드 0 | O |
| PRT-11 | x64 Debug 전체 빌드 | Server/DummyClient/ServerCore 성공 | O |
| PRT-12 | x64 Release 전체 빌드 | Server/DummyClient/ServerCore 성공 | O |

## 3. 실행 결과

- Debug 독립 테스트: `final_role_b_test_exit_code=0`
- x64 Debug 전체 빌드: `debug_exit_code=0`
- x64 Release 전체 빌드: `release_exit_code=0`
- 생성 산출물: `Binary/Debug/Server.exe`, `Binary/Release/Server.exe`
- 역할 B 테스트 실행 파일은 검증 후 제거했다.

## 4. 트러블슈팅

### PCH 포함 순서

- 현상: 프로젝트 등록 후 `Room.cpp`에서 C1010 발생.
- 원인: Server 프로젝트가 `pch.h` 강제 사용으로 설정됐지만 Room.cpp의 첫 include가 Room.h였다.
- 해결: Room.cpp 첫 include를 `pch.h`로 변경.
- 재검증: Debug/Release 전체 빌드 성공.

### MSBuild PATH/Path 중복

- 현상: CLI 전체 빌드에서 MSB6001과 `PATH`, `Path` 중복 예외 발생.
- 원인: 도구 실행 환경에 대소문자만 다른 경로 환경 변수가 동시에 존재했다.
- 해결: 빌드 프로세스 범위에서 경로 변수를 하나로 정규화하고 `/nr:false`로 실행.
- 코드 영향: 없음.

### Room 제거와 신규 입장 경쟁

- 기존 위험: IsEmpty 확인과 map 삭제 사이에 신규 Enter가 성공할 수 있었다.
- 해결: `TryCloseIfEmpty()`가 Room 잠금 안에서 빈 상태 확인과 Closing 전환을 함께 수행한다.
- 검증: Manager에서 제거한 뒤 외부 Room 참조의 Enter가 `RoomClosing`을 반환한다.

## 5. 남은 항목

| 항목 | 담당 | 상태 |
|---|---|---:|
| Create 실패 상세 결과 구조 | 역할 B/통합 합의 | X |
| Player와 Room 상태를 한 진입점에서 함께 변경 | 역할 B/통합 합의 | X |
| ClientSession이 Player 참조 보유 | 역할 A | X |
| Disconnect Leave cleanup | 역할 A+B 통합 | X |
| DummyClient 2개 Room 통합 테스트 | 역할 A+B 통합 | X |

### Session 명칭 기준

- 클라이언트 TCP 연결 객체의 현재 정식 명칭은 `ClientSession`이다.
- `Server.cpp`의 Listener factory와 Server 프로젝트에는 `ClientSession`이 등록되어 있다.
- `GameSession.h/.cpp`는 프로젝트에 등록되지 않은 이전 명칭의 레거시 파일이다.
- 역할 B의 Player, Room, RoomManager는 두 Session 타입에 직접 의존하지 않는다.
- GameSession 파일의 삭제·정리는 역할 A 소유 범위이므로 역할 B가 수정하지 않는다.
- 공용 전방 선언 구역에는 현재 정식 명칭인 `class ClientSession;`을 선언했다.

### Visual Studio 필터 구조

- 기존 `Main`, `Network`, `Utils` 필터와 역할 A 파일 배치는 변경하지 않는다.
- `GameObjects/Player`: Player 모델
- `GameObjects/Room`: Room, RoomTypes
- `GameObjects/Room/Manager`: RoomManager
- `GameObjects/Utils`: UUIDUtils
- `GameObjects/Test`: 독립 main 기반 Room 검증 파일이며 Server 빌드에서는 컴파일하지 않음

## 6. 캡처할 이미지

1. Solution Explorer의 Domain 필터에 Player, RoomTypes, Room, RoomManager가 보이는 화면
2. Debug와 Release 전체 빌드 성공 화면
3. 테스트 종료 코드 0 화면
4. Player 두 번째 Room 입장 거절 및 Closing Room 입장 거절 검증 코드

캡처에는 비밀번호 원문, 사용자 로컬 경로, 개인 정보를 노출하지 않는다.
