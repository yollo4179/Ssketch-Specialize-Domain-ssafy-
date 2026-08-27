# Room 동시성 스트레스 콘솔 결과 (2026-08-27)

## 1. 범위와 목적

- 역할 B 소유 범위인 `Room`, `RoomManager`, UUID의 동시성만 검증한다.
- `ClientSession`, IOCP, Listener의 동작은 수정하지 않는다.
- x64 Debug 서버의 기존 콘솔에 `room>` 명령 입력을 추가한다.
- Release에서는 `_DEBUG` 조건으로 콘솔 기능을 제외한다.

## 2. 구현 O/X

| 항목 | 판정 | 검증 기준 |
|---|---:|---|
| Debug 전용 콘솔 시작 | O | 서버 시작 후 `room>` 출력 |
| 현재 Room 수 조회 | O | `rooms` 입력 시 Manager 개수 출력 |
| 동시 입장 스트레스 | O | 최종 인원이 6명을 넘지 않음 |
| 입장/빈 방 삭제 경합 | O | 입장 성공 또는 Closing 거절 중 일관된 결과만 허용 |
| 테스트 후 Room 정리 | O | `rooms` 결과가 0 |
| DummyClient가 Room 패킷 직접 전송 | X | 공통 PacketHeader와 Room 패킷 계약 미확정 |
| Disconnect와 Room Leave 통합 | X | 역할 A의 ClientSession 연동 필요 |

## 3. 자동 검증 결과

독립 Debug 테스트에 Room 스트레스를 연결하여 실행했다.

| 테스트 | 입력 | 기대값 | 실제 결과 | 판정 |
|---|---:|---|---|---:|
| 동시 Join | 64 threads, 최대 6명, 방장 1명 선입장 | 성공 5, Full 59, 최종 6 | `success=5 full=59 unexpected=0 now=6 max=6` | O |
| Join/Remove 경합 | 1,000회 | 허용되지 않은 상태 0회 | `passed=1000 failed=0` | O |
| Debug 독립 테스트 | 전체 테스트 | 종료 코드 0 | `room_validation_exit_code=0` | O |
| x64 Debug 솔루션 | 전체 빌드 | 오류 0 | 성공, 기존 C4819 경고 5개 | O |
| x64 Release 솔루션 | 전체 빌드 | 오류 0 | 성공, 기존 C4819 경고 5개 | O |

## 4. 수동 콘솔 확인 순서

1. Visual Studio 구성을 `Debug`, `x64`로 선택한다.
2. `Server`를 시작 프로젝트로 실행한다.
3. 서버 CMD에서 `Server Start`, `[Room Stress Console Started]`, `room>`을 확인한다.
4. 별도 CMD 두 개에서 각각 `Binary\Debug\DummyClient.exe`를 실행한다.
5. 서버에 `ClientSession Connected` 두 줄과 `Recv :5 bytes` 두 줄이 출력되는지 확인한다.
6. 서버의 `room>`에 `stress_join 64`를 입력한다.
7. `[STRESS JOIN] PASS ... success=5 full=59 ... now=6 max=6`을 확인한다.
8. `stress_lifecycle 1000`을 입력한다.
9. `[STRESS LIFECYCLE] PASS ... passed=1000 failed=0`을 확인한다.
10. `rooms`를 입력하여 `[ROOMS] count=0`을 확인한다.

명령 `exit`는 Room 테스트 입력 스레드만 종료한다. 서버 프로세스는 Visual Studio의 디버깅 중지로 종료한다.

## 5. 현재 해석 제한

두 DummyClient는 현재 서버에 원시 `Hello` 5바이트만 보낸다. 따라서 두 연결의 accept/recv 동시 반응은 볼 수 있지만, DummyClient가 Room Join 패킷을 보내는 통합 테스트는 아니다. Room 동시성은 같은 서버 프로세스 안에서 `stress_join`, `stress_lifecycle` 명령이 별도로 발생시킨다. 역할 A가 공통 패킷 계약을 확정하면 DummyClient 명령과 Room API를 연결해야 한다.

## 6. 트러블슈팅

### 최초 컴파일 오류 C2678

- 문제: `std::getline` 결과를 `false`와 직접 비교하여 MSVC에서 입력 스트림 비교 연산자를 찾지 못했다.
- 조치: 스트림 상태를 `if (!std::getline(...))`로 검사하도록 수정했다.
- 재검증: 독립 Debug 테스트와 Debug/Release 전체 빌드가 모두 성공했다.

### 병렬 솔루션 빌드의 비진단 종료 코드 1

- 문제: `/m` 빌드가 구체적인 컴파일 진단 없이 종료 코드 1을 반환했다.
- 조치: `/m:1 /v:normal`로 재현 정보를 확보하면서 직렬 빌드했다.
- 결과: Debug 전체 빌드 오류 0, Release 전체 빌드 오류 0.
- 남은 확인: 병렬 빌드 문제가 반복되면 진단 로그를 파일로 저장해 프로젝트 간 출력 파일 경합 여부를 확인한다.

### 콘솔 출력 줄 섞임

- 가능 상황: IOCP 로그와 `room>` 프롬프트가 동시에 출력되어 같은 줄에 섞일 수 있다.
- 영향: 테스트 결과 자체에는 영향이 없지만 캡처 가독성이 낮을 수 있다.
- 대응: DummyClient 연결 로그를 먼저 확인한 다음 스트레스 명령을 입력한다.

## 7. 캡처할 화면

1. 서버 CMD에 `ClientSession Connected` 두 줄과 `Recv :5 bytes` 두 줄이 보이는 화면
2. `stress_join 64`의 PASS와 `now=6 max=6`이 함께 보이는 화면
3. `stress_lifecycle 1000`의 PASS와 `failed=0`이 보이는 화면
4. 마지막 `rooms`의 `count=0`이 보이는 화면

비밀번호 원문과 로컬 사용자 경로는 캡처하지 않는다.
