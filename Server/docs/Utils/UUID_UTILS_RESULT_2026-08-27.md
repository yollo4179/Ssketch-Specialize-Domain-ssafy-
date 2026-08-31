# UUID 발급 유틸 구현 결과 (2026-08-27)

## 0. 범위

| 항목 | 결과 |
|---|---:|
| `UUIDUtils::FetchUUID()` 선언·구현 | O |
| RoomManager ID 발급 연결 | O |
| 역할 A의 SessionId 변경 | X |
| RFC 4122 GUID 문자열 생성 | X |

## 1. 계약

- 반환 타입은 현재 RoomId 기반 타입과 같은 `uint64`다.
- `0`은 invalid 또는 ID 공간 소진을 나타내며 유효 ID로 발급하지 않는다.
- 최초 ID는 `1`이다.
- atomic compare-and-swap으로 동시에 호출해도 같은 ID를 반환하지 않는다.
- 최대 `uint64` 값을 발급한 뒤 내부 상태는 `0`에 고정되며 기존 ID를 재사용하지 않는다.
- `RoomManager::OnDestroy()`는 Room 참조를 clear하지만 UUID 발급기는 초기화하지 않는다.

## 2. 검증 기준

| ID | 항목 | 합격 기준 | 현재 |
|---|---|---|---:|
| UUID-01 | 유효값 | 반환값이 0이 아님 | O |
| UUID-02 | 연속 발급 | 두 번 발급한 값이 서로 다름 | O |
| UUID-03 | Manager 연결 | Room 생성 시 FetchUUID 반환값 사용 | O |
| UUID-04 | 재사용 방지 | OnDestroy 이후 발급기를 1로 초기화하지 않음 | O |
| UUID-05 | 동시 발급 | 8개 스레드에서 각 1,000개 발급 시 0과 중복이 없음 | O |

## 3. 트러블슈팅 및 주의점

- 이 UUID는 네트워크로 전달하기 쉬운 프로세스 로컬 숫자 ID이며 표준 GUID가 아니다.
- 서버를 재시작하면 다시 1부터 시작하므로 재시작을 넘어선 전역 유일성이 필요하면 Windows GUID 또는 영속 시퀀스가 필요하다.
- `GetUUID`는 조회처럼 보이지만 실제로 ID를 소비하므로 함수명을 `FetchUUID`로 확정했다.
- ID 공간 소진 시 0을 반환하므로 호출자는 객체 생성을 실패 처리해야 한다.

## 4. 캡처할 이미지

1. `UUIDUtils.cpp`의 atomic CAS와 0 고정 처리 부분
2. RoomManager가 `FetchUUID()`를 호출하는 부분
3. Debug 테스트의 UUID 중복·0 검사와 종료 코드 0 화면
