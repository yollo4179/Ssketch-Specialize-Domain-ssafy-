# 역할 B 금일 작업 계획 (2026-08-27)

## 1. 기준 문서와 현재 상태

- 기준 문서: 루트 `IOCP_Server_Design_and_Jira_Plan.docx`
- 담당 범위: `Player`, `Room`, `RoomManager`, `RoomTypes`, 방 입장·퇴장 정책
- 현재 상태: Player, RoomTypes, Room, RoomManager, UUIDUtils 구현 및 프로젝트 등록 완료.
- 현재 서버 상태: `ServerCore`의 IOCP/Listener/Session 골격과 `Server`의 `ClientSession`만 존재한다.
- 기존 빌드 로그상 Debug/Release x64 빌드는 성공했으나, 여러 파일에서 C4819 인코딩 경고가 확인된다.

## 2. 오늘의 완료 목표

오늘의 목표는 네트워크 계층을 수정하지 않고 Lobby/Room 도메인의 독립적인 수명주기와 정책을 완성할 수 있도록 역할 B의 설계, 구현 순서, 검증 기준을 확정하는 것이다.

| 구분 | 범위 | 판정 |
|---|---|---|
| `Player` 기본 모델 및 식별자 | 역할 B | O |
| `RoomTypes`의 공통 타입·옵션·결과 정의 | 역할 B | O |
| `Room`의 입장/퇴장/정원/비밀번호/방장 정책 | 역할 B | O |
| `RoomManager`의 생성/조회/삭제/ID 발급/동기화 | 역할 B | O |
| 빈 방 자동 제거 조건과 검증 | 역할 B | O |
| 역할 B 단위 테스트 시나리오와 결과 기록 | 역할 B | O |
| `Session`, `Listener`, `ClientSession`, `SessionManager` 구현·수정 | 역할 A | X |
| 패킷 핸들러와 네트워크 수명주기 직접 구현 | 역할 A 또는 통합 | X |
| UDP, 30 Hz replication, 애니메이션 보간 | 금일 제외 | X |
| lock-free JobQueue, DB/Redis 영속화, reconnect | 금일 제외 | X |

### 2.1 역할 B 오늘 할 일 O/X 현황

| 번호 | 할 일 | 담당 | 판정 | 근거/남은 내용 |
|---:|---|---|---:|---|
| 1 | 역할 A/B 파일 소유 경계 확인 | B | O | GameObjects 필터 및 문서로 분리 |
| 2 | RoomId/PlayerId와 invalid 값 정의 | B | O | `RoomTypes.h` |
| 3 | Player 생성·조회 구현 | B | O | `Player::Create`, getter |
| 4 | Player 단일 Room 상태 전이 | B | O | 두 번째 Room 입장 거절 테스트 |
| 5 | Room shared_ptr 생성 팩토리 | B | O | private 생성자와 initializer list 검증 |
| 6 | 제목·비밀번호 20자/문자 검증 | B | O | 영문/ASCII 및 20/21자 테스트 |
| 7 | Room Enter/Leave/정원 정책 | B | O | 정상·중복·정원 초과 테스트 |
| 8 | 방장 저장·퇴장 시 승계 | B | O | 입장 순서 기준 승계 테스트 |
| 9 | RoomManager Create/Find/Remove | B | O | 컨테이너 수명주기 구현 |
| 10 | UUID 발급 및 Manager 연결 | B | O | atomic 발급, 8,000개 병렬 검증 |
| 11 | OnDestroy shared_ptr 참조 정리 | B | O | clear 전후 use_count 검증 |
| 12 | 빈 방 Closing 및 자동 제거 | B | O | 제거된 Room 재입장 거절 테스트 |
| 13 | Debug 독립 도메인 테스트 | B | O | 종료 코드 0 |
| 14 | Visual Studio 프로젝트·필터 등록 | B | O | GameObjects 하위에 역할 B 파일만 배치 |
| 15 | x64 Debug 전체 솔루션 빌드 | B | O | Server.exe 생성 |
| 16 | x64 Release 전체 솔루션 빌드 | B | O | Server.exe 생성 |
| 17 | Create 실패 상세 결과 구조 | B/통합 | X | 현재 실패는 `nullptr` 반환 |
| 18 | Player와 Room을 한 진입점에서 원자적으로 변경 | B/통합 | X | RoomManager 조정 API 미구현 |
| 19 | Room 동시 Join/Leave/Remove 스트레스 테스트 | B | O | 동시 Join 64개 및 Join/Remove 경합 1,000회 통과 |
- 완료: 17개
- 미완료: 2개
- 역할 B 진행률: **89%** (17/19)
- X는 실패가 아니라 아직 구현·통합·검증되지 않은 항목이다.

역할 A의 ClientSession 보유, 패킷 처리, Disconnect 호출과 A+B 통합 테스트는 위 역할 B 진행률에서 제외한다.

## 3. 단계별 계획

### Phase 0. 역할 A와 공유할 API 계약 확정 — X

세부 실행 문서: `Server/docs/ROLE_B_FIRST_TASK_API_CONTRACT_PLAN_2026-08-27.md`

구현 전에 아래 항목의 이름과 의미만 합의한다. 역할 A 소유 파일은 수정하지 않는다.

- 식별자: `PlayerId`, `RoomId`의 타입과 invalid 값
- 참조 관계: `Player`가 현재 `RoomId` 또는 약한 Room 참조 중 무엇을 보유할지 결정
- 생성 입력: 방 이름, 최대 인원, 공개/비공개 여부, 비밀번호, 방장 Player
- 결과 표현: 성공, 중복 입장, 정원 초과, 잘못된 비밀번호, 방 없음 등 실패 이유
- 통합 호출 계약: CreateRoom, JoinRoom, LeaveRoom, Disconnect cleanup에서 역할 A가 전달할 최소 정보

완료 기준:

- 역할 B 타입이 `Session` 또는 `ClientSession`의 내부 구현에 의존하지 않는다.
- 비밀번호 원문을 로그나 응답 결과에 싣지 않는다고 명시한다.
- 같은 Player가 동시에 두 Room의 멤버가 되지 않는 불변식을 정한다.

### Phase 1. Player와 RoomTypes 설계 — O

- `Player`의 최소 상태: PlayerId, nickname, 현재 Room 식별 정보
- 닉네임 등록 전/후 상태의 책임 경계 명시
- Room 생성 옵션과 입장 결과 타입 정의
- 소유권 순환을 피하도록 참조 정책 결정

완료 기준:

- Player 생성 후 ID와 nickname을 조회할 수 있다.
- Room 입장 전에는 현재 Room이 없고, 입장/퇴장 후 상태 전이가 명확하다.
- 네트워크 연결 해제 동작 자체는 역할 A에 남겨 둔다.

### Phase 2. Room 수명주기와 정책 설계 — X

- `CanEnter`, `Enter`, `Leave`의 책임 분리
- 최대 인원 범위와 현재 인원 검사
- private 방 비밀번호 검사
- 최초 생성자를 방장으로 지정
- 방장 퇴장 정책 확정
- 마지막 Player 퇴장 시 빈 방 판정

권장 정책:

- 중복 Player 입장을 거절한다.
- `maxPlayers`가 0이거나 허용 상한을 넘으면 방 생성을 거절한다.
- private 방은 비밀번호 일치 시에만 입장시킨다.
- 방장이 나가고 인원이 남으면 결정적인 규칙에 따라 다음 방장을 지정한다.
- Room 내부 변경은 한 경로로 제한하며, 현재 단계에서는 mutex 기반 경계를 사용한다.

완료 기준:

- 성공한 Enter만 인원수와 Player의 현재 Room 상태를 함께 변경한다.
- 실패한 Enter는 Room과 Player 상태를 전혀 변경하지 않는다.
- Leave는 존재하는 멤버만 제거하며 방장과 빈 방 상태를 일관되게 갱신한다.

### Phase 3. RoomManager 수명주기 설계 — O

- RoomId의 중복 없는 발급
- CreateRoom, FindRoom, RemoveRoom 제공
- Manager 컨테이너 접근 동기화
- 빈 Room의 자동 제거 경로 정의

컨테이너 결정:

- 기본 컨테이너는 `RoomId`를 키로 하고 Room 공유 참조를 값으로 갖는 해시 맵을 사용한다.
- 선택 이유는 Create/Find/Remove가 모두 RoomId 기반이며 평균 O(1) 조회가 가능하기 때문이다.
- RoomManager가 등록된 Room의 수명을 소유하고, Find 결과를 사용하는 동안에는 호출자가 Room 수명을 안전하게 유지한다.
- 정렬된 방 목록이 필요해져도 기본 저장소를 트리 맵으로 바꾸기보다, 목록 응답을 만들 때 별도 정렬하는 방식을 우선한다.
- Manager mutex는 해시 맵의 조회·삽입·삭제와 ID 발급 경계만 보호한다.
- Room의 Enter/Leave 같은 내부 로직은 Manager mutex를 해제한 다음 수행한다.
- ID 발급기는 충분히 큰 unsigned 정수 범위를 사용하고 invalid ID와 overflow 정책을 별도로 둔다.

완료 기준:

- 생성된 Room은 같은 ID로 조회된다.
- 제거된 Room은 조회되지 않는다.
- 존재하지 않는 Room 제거는 컨테이너를 손상시키지 않는다.
- 동시 생성에서도 RoomId가 중복되지 않는다.
- Manager lock을 잡은 채 Room의 긴 로직을 실행하지 않는다.

### Phase 4. 역할 B 자체 검증 — X

통합 전 아래 순수 도메인 시나리오를 우선 검증한다.

| 검증 항목 | 입력/행동 | 합격 기준 | 판정 |
|---|---|---|---:|
| 방 생성 | 유효한 옵션과 방장 | RoomId 발급, 방장 1명, 조회 성공 | O |
| 잘못된 정원 | 0 또는 상한 초과 | 생성 실패, Manager 변화 없음 | O |
| 정상 입장 | 빈 자리와 올바른 비밀번호 | Room 인원 +1 | O |
| Player 연동 입장 | Player와 Room 동시 변경 | 양쪽 상태가 함께 갱신 | X |
| 중복 입장 | 같은 Player 재입장 | 실패, 인원 변화 없음 | O |
| 정원 초과 | 정원이 찬 Room 입장 | 실패, 상태 변화 없음 | O |
| 비밀번호 오류 | private Room에 잘못된 값 | 실패, 비밀번호 노출 없음 | O |
| 일반 퇴장 | 비방장 Player 퇴장 | 멤버 제거, 나머지 상태 유지 | O |
| 방장 퇴장 | 인원이 남은 Room | 정해진 규칙으로 방장 승계 | O |
| 마지막 퇴장 | 마지막 Player 퇴장 | Closing 후 Manager 제거 | O |
| 동시 입장 | 정원 경계에서 64개 입장 | 성공 5, 정원 초과 59, 최종 6명 | O |
| 동시 생성 | 여러 Room 생성 | RoomId와 Manager 등록 중복 없음 | X |
| UUID 동시 발급 | 8스레드 × 1,000개 | 0과 중복 없음 | O |
| 입장/빈 방 삭제 경합 | Join과 Remove를 동시에 1,000회 | 허용된 두 결과만 발생, 실패 0회 | O |

### Phase 5. 역할 A와 통합 확인 — X

역할 B가 역할 A 파일을 직접 수정하지 않고 다음 계약만 전달한다.

- nickname 완료 후 생성된 Player를 Create/Join 요청에 전달
- Disconnect 시 역할 B의 Leave/cleanup 진입점을 호출
- Room API가 반환한 실패 이유를 패킷 결과로 변환
- 통합 시 같은 `.cpp` 파일을 두 사람이 동시에 수정하지 않음

통합 완료 기준:

- DummyClient 2개가 같은 Room에 입장하고 각각 퇴장할 수 있다.
- Disconnect된 Player가 Room에 잔존하지 않는다.
- 마지막 Player가 나간 Room이 Manager에서 제거된다.
- 역할 A 소유 파일 변경은 역할 A가 수행하고, 역할 B는 리뷰와 계약 검증만 수행한다.

## 4. 검증 및 테스트 결과 기록

### 현재 확인 결과

| 항목 | 결과 | 근거 |
|---|---|---|
| 저장소/하위 폴더 구조 확인 | O | `ServerCore`, `Server`, `DummyClient`, 빌드 산출물 확인 |
| 기준 설계 문서 확인 | O | 루트 DOCX의 역할 분담, Jira Story 2/3, 금일 Phase 확인 |
| 역할 B 기존 구현 존재 여부 | O | `Player`, `Room`, `RoomManager`, `RoomTypes`, `UUIDUtils` 구현 완료 |
| 기존 x64 Debug 빌드 이력 | O | 각 프로젝트 빌드 로그에 산출물 생성 기록 존재 |
| 기존 x64 Release 빌드 이력 | O | 각 프로젝트 빌드 로그에 산출물 생성 기록 존재 |
| 역할 B 단위 테스트 | O | Debug 독립 테스트 종료 코드 0 |
| 역할 A/B 통합 테스트 | X | ClientSession·패킷·Disconnect 연동 미구현 |

이 문서의 X는 실패 확정이 아니라 아직 구현·검증되지 않은 상태를 뜻한다. 구현 후 각 결과를 실제 명령, 실행 시각, 입력, 기대값, 실제값과 함께 갱신한다.

## 5. 트러블슈팅 포인트

### 5.1 소스 인코딩 경고 C4819

- 현상: 기존 Debug/Release 빌드 로그에서 `CorePch.h`, IOCP 관련 헤더/소스 등에 C4819가 반복된다.
- 위험: 한글 주석이나 식별자가 깨지고, 개발자별 코드 페이지 차이로 diff가 커질 수 있다.
- 역할 B 대응: 새 역할 B 문서와 향후 소스의 인코딩을 UTF-8로 통일하고, 기존 역할 A 파일은 임의로 일괄 변환하지 않는다.
- 확인 기준: 역할 B 파일 컴파일 시 C4819가 새로 발생하지 않는다.

### 5.2 Player와 Room의 순환 소유권

- 위험: 양쪽이 `shared_ptr`로 서로를 소유하면 Room 제거 후에도 객체가 해제되지 않을 수 있다.
- 대응 기준: 한쪽은 식별자 또는 `weak_ptr`를 사용하고, 소유권 방향을 문서와 API에서 고정한다.
- 확인 기준: 마지막 참조 제거 후 Room/Player 파괴 여부를 디버거 또는 누수 검사로 확인한다.

### 5.3 Room과 RoomManager의 잠금 순서

- 위험: Manager mutex를 보유한 상태에서 Room mutex를 기다리고, 반대 경로가 생기면 교착 가능성이 있다.
- 대응 기준: Manager는 컨테이너 조회·삽입·삭제만 짧게 보호하고 Room 로직은 Manager lock 밖에서 수행한다.
- 확인 기준: 반복 동시 입장/퇴장/삭제 테스트가 제한 시간 안에 종료된다.

### 5.4 실패 시 부분 상태 변경

- 위험: Room에는 Player가 추가됐지만 Player의 현재 Room 갱신이 실패하는 식의 불일치가 생길 수 있다.
- 대응 기준: 검증을 모두 마친 뒤 상태를 변경하고, 실패 경로에서는 양쪽 상태가 유지되도록 한다.
- 확인 기준: 각 실패 시나리오 전후의 Room 인원과 Player Room 상태가 동일하다.

### 5.5 현재 의도적인 메모리 누수 코드

- 현상: `Server.cpp`에 메모리 누수 검사용 동적 배열 할당이 있고 해제가 없다.
- 소유 범위: `Server.cpp`는 역할 B 전용 파일이 아니므로 역할 B가 수정하지 않는다.
- 대응: 통합 테스트 시 누수 보고가 역할 B 객체 때문인지 기존 의도적 누수 때문인지 분리해 기록한다.

## 6. 캡처해야 할 이미지

최종 보고에 다음 화면을 캡처한다.

1. Visual Studio Solution Explorer에서 역할 B 파일과 역할 A 파일의 소유 경계가 보이는 화면
2. x64 Debug 전체 빌드 성공 화면과 경고 목록 화면
3. Room 생성 후 RoomId, 방장, 현재 인원만 출력되고 비밀번호가 노출되지 않은 실행 로그
4. 정상 입장, 중복 입장 거절, 정원 초과 거절, 비밀번호 오류 결과 화면
5. 방장 퇴장 후 승계 및 마지막 퇴장 후 Room 자동 제거 결과 화면
6. 동시 입장 테스트에서 최종 인원이 maxPlayers 이하임을 보여 주는 결과 화면
7. 역할 B 객체 정리 후 누수 검사 결과 화면. 기존 `Server.cpp`의 의도적 누수는 별도 표시

캡처에는 비밀번호, 개인 정보, 로컬 사용자 경로 등 불필요한 민감 정보를 포함하지 않는다.

## 7. 금일 종료 조건

- 역할 B 범위의 파일과 API가 역할 A 코드와 분리되어 있다.
- Story 2(Room Lifecycle)와 Story 3(RoomManager)의 모든 정책이 구현 결과 문서와 연결된다.
- 정상/실패/경계/동시성 테스트 결과가 이 문서 또는 별도 검증 문서에 기록된다.
- 발견된 트러블슈팅과 재현 조건, 해결 여부, 남은 위험이 기록된다.
- 역할 A와의 통합은 합의된 API를 통해서만 진행하며 역할 A 소유 파일을 침범하지 않는다.
