# 역할 B 첫 번째 작업 구체화: Room 도메인 API·정책 계약 확정

## 0. 문서 목적

- 작업일: 2026-08-27
- 담당: 역할 B
- 기준 문서: 루트 `IOCP_Server_Design_and_Jira_Plan.docx`
- 상위 계획: `Server/docs/ROLE_B_TODAY_PLAN_2026-08-27.md`의 Phase 0
- 관련 Jira: Story 2(Room Lifecycle), Story 3(RoomManager), Story 4의 통합 계약 부분
- 이번 작업의 성격: 구현 전 설계·합의 작업
- 코드 작성 여부: 작성하지 않음

첫 번째 작업은 `Player`, `Room`, `RoomManager`를 바로 구현하는 것이 아니라, 역할 A가 담당하는 네트워크 수명주기와 역할 B가 담당하는 Room 도메인 사이의 경계를 문서로 확정하는 것이다.

## 1. 작업 목표

다음 질문에 역할 A와 역할 B가 같은 답을 사용할 수 있도록 단일 계약을 만든다.

1. `PlayerId`와 `RoomId`는 어떤 규칙으로 발급하고 어떤 값을 invalid로 볼 것인가?
2. `Player`는 현재 방을 어떤 방식으로 나타내며, 누가 객체 수명을 소유하는가?
3. Create, Join, Leave, Disconnect cleanup에 필요한 최소 입력과 결과는 무엇인가?
4. 중복 입장, 정원 초과, 비밀번호 오류 등 실패를 어떤 의미로 구분하는가?
5. 방장 퇴장과 마지막 인원 퇴장 때 상태를 누가 어떻게 정리하는가?

## 2. 역할 범위

| 항목 | 판정 | 담당/설명 |
|---|---:|---|
| Room 도메인 식별자와 상태 의미 정의 | O | 역할 B |
| Create/Join/Leave 결과 의미 정의 | O | 역할 B가 초안을 만들고 역할 A와 공유 |
| maxPlayers, password, host 정책 정의 | O | 역할 B |
| 빈 방 판정 및 RoomManager 제거 요청 조건 정의 | O | 역할 B |
| `Session`, `ClientSession`, `Listener` 수정 | X | 역할 A 영역 |
| 패킷 번호, 직렬화 형식, 소켓 송수신 구현 | X | 역할 A 또는 통합 영역 |
| Disconnect 이벤트를 발생시키는 네트워크 처리 | X | 역할 A 영역 |
| Disconnect 이후 Room 정리 규칙 정의 | O | 역할 B 계약 영역 |

## 3. 첫 작업의 권장 결정안

아래 항목은 구현안이 아니라 역할 A와 합의할 계약 초안이다.

### 3.1 식별자

| 항목 | 권장 계약 | 검증 기준 |
|---|---|---|
| `PlayerId` | 부호 없는 64비트 정수 | 동시에 발급된 유효 ID가 중복되지 않음 |
| `RoomId` | 부호 없는 64비트 정수 | RoomManager가 생성한 유효 ID가 중복되지 않음 |
| invalid 값 | `0` | 발급기는 `0`을 반환하지 않음 |
| 최초 유효 값 | `1` | 신규 서버 실행 상태에서 첫 발급 값 확인 |
| 오버플로 | 새 객체 생성 실패로 처리 | 기존 ID를 재사용하여 충돌시키지 않음 |

근거: 현재 `ServerCore/Types.h`에 `uint64`가 정의되어 있고, 루트 설계 문서는 SessionId와 별도로 PlayerId/RoomId를 요구한다. 역할 B는 SessionId의 발급 방식이나 저장 위치를 변경하지 않는다.

### 3.2 객체 수명과 참조 방향

| 관계 | 권장 계약 |
|---|---|
| ClientSession → Player | 역할 A가 연결 기간 동안 Player의 강한 참조를 보유 |
| RoomManager → Room | RoomManager가 등록된 Room의 강한 참조를 보유 |
| Room → Player | Room은 Player 객체나 Session을 소유하지 않고 `PlayerId`만 보유 |
| Player → Room | 객체 강한 참조 대신 현재 `RoomId`만 보유 |

핵심 불변식은 Player가 Room을 강하게 소유하지 않는 것이다. 이 규칙으로 `Player ↔ Room` 순환 소유를 방지한다.

### 3.3 Player 상태

Player의 최소 도메인 상태는 다음 두 항목으로 제한한다.

- 고유한 PlayerId
- 현재 RoomId 또는 invalid RoomId

역할 B의 Player에는 nickname, socket, IOCP event, endpoint, packet buffer, ClientSession 참조를 넣지 않는다. 닉네임 표시나 채팅 요구사항이 추가되면 별도의 프로필 속성으로 확장한다.

### 3.4 CreateRoom 입력과 결과

최소 입력:

- 방 이름
- 최대 인원
- 공개/비공개 여부
- 비공개 방 비밀번호
- 생성자 PlayerId

성공 결과:

- 생성된 RoomId
- 생성자가 첫 멤버이자 방장이라는 상태

실패 결과 의미:

- 생성자 정보가 유효하지 않음
- 생성자가 이미 다른 방에 있음
- 최대 인원이 허용 범위를 벗어남
- 방 이름 정책 위반
- 비공개 방인데 비밀번호가 비어 있음
- ID 발급 또는 Room 등록 실패

주의: 방 이름 길이, 닉네임 길이, 최대 인원 상한은 루트 설계 문서에 숫자가 없다. 역할 B가 임의 확정하지 않고 프로젝트 요구사항 담당자와 숫자를 정한 뒤 계약서에 기록한다. 숫자가 정해지기 전에는 해당 항목을 완료로 판정하지 않는다.

### 3.5 JoinRoom 결과

| 결과 | 의미 | 상태 변경 허용 |
|---|---|---:|
| 성공 | 모든 검증을 통과하여 멤버가 됨 | O |
| 방 없음 | RoomManager에서 RoomId를 찾지 못함 | X |
| 이미 다른 방에 있음 | Player의 현재 RoomId가 invalid가 아님 | X |
| 중복 입장 | 같은 Room에 이미 같은 PlayerId가 있음 | X |
| 정원 초과 | 현재 인원이 maxPlayers 이상 | X |
| 비밀번호 불일치 | 비공개 방의 검증 실패 | X |
| 입력 무효 | Player 또는 식별자 상태가 유효하지 않음 | X |

실패 결과에는 비밀번호 원문, 저장된 비밀번호, 민감한 내부 상태를 포함하지 않는다. 모든 실패는 Room 멤버 수와 Player의 현재 RoomId를 변경하지 않아야 한다.

### 3.6 LeaveRoom 및 Disconnect cleanup 결과

- Leave 성공 시 Room 멤버에서 Player를 제거하고 Player의 현재 RoomId를 invalid로 바꾼다.
- 존재하지 않는 멤버의 Leave는 실패로 반환하고 다른 멤버 상태를 바꾸지 않는다.
- 방장이 나가고 멤버가 남으면 결정적인 규칙으로 새 방장을 정한다.
- 권장 방장 승계 규칙은 “입장 순서가 가장 빠른 잔존 멤버”이다. 이를 사용하려면 Room이 입장 순서를 보존해야 한다.
- 마지막 멤버가 나가면 Room은 빈 방 상태를 반환한다.
- RoomManager 제거는 빈 방 판정을 받은 뒤 별도 단계로 수행한다.
- 역할 A의 Disconnect 처리는 Player의 현재 RoomId를 확인해 역할 B의 Leave/cleanup 진입점을 한 번 호출한다.
- 중복 Disconnect 또는 중복 cleanup은 다른 Player나 Room을 손상시키지 않아야 한다.

### 3.7 잠금 책임

- RoomManager 잠금은 Room 컨테이너의 조회, 삽입, 삭제만 짧게 보호한다.
- 개별 Room의 입장·퇴장·정책 검사는 해당 Room의 동기화 경계에서 처리한다.
- RoomManager 잠금을 보유한 채 Room의 긴 처리나 외부 콜백을 실행하지 않는다.
- Room의 빈 상태 확인과 Manager 삭제 사이에는 다른 입장 요청이 끼어들 수 있으므로, 삭제 직전 동일 Room인지와 빈 상태인지 재확인하는 절차가 필요하다.
- 최소 JobQueue가 연결되기 전까지는 mutex 기반을 전제로 하며 lock-free 방식은 이번 작업에서 다루지 않는다.

### 3.8 저장 요소 타입 결정안

역할 B 구현에서 사용할 저장 타입은 다음과 같이 결정한다. 문자열은 Windows Unicode 빌드와 한글 표시를 고려해 도메인 내부에서 `std::wstring`을 사용하고, 패킷 경계에서는 UTF-8로 변환한다. 문자열 객체의 메모리 표현을 그대로 네트워크로 전송하지 않는다.

#### 공통 타입과 Player

| 저장 요소 | 권장 타입 | 결정 이유 |
|---|---|---|
| `PlayerId` | `uint64` | 공통 정수 별칭 사용, 충분한 ID 범위 확보 |
| `RoomId` | `uint64` | 공통 정수 별칭 사용, 충분한 ID 범위 확보 |
| invalid ID | 값 `0` | 유효 ID를 `1`부터 발급하여 미소속 상태 표현 |
| Player 현재 방 | `RoomId` | Room 강한 참조를 두지 않아 순환 소유 방지 |
| Player 상태 잠금 | `mutable Mutex` | 현재 방 확인과 변경을 동기화하며 const 조회도 보호 |

`Player`는 `Room` 객체를 저장하지 않는다. 따라서 Player 선언에는 Room의 완전한 타입이 필요 없으며 `RoomId`만 알면 된다.

#### Room 생성 옵션

| 저장 요소 | 권장 타입 | 결정 이유 |
|---|---|---|
| 방 이름 | `std::wstring` | 한글 방 이름 지원 |
| 최대 인원 | `uint32` | 컨테이너 크기 비교 시 명시적 범위 검사가 쉬움 |
| 비공개 여부 | `bool` | 공개/비공개 두 상태 표현 |
| 비밀번호 | `std::wstring` | 입력 문자열과 동일한 내부 인코딩 사용 |
| 생성자 | `PlayerId` | Session이나 Player 객체를 Room이 소유하지 않음 |

비밀번호는 private 방에서만 비어 있지 않도록 검증한다. 현재 단계에서는 평문 비교가 필요한 프로토타입이므로 메모리에 문자열을 보유하되, 로그·결과·캡처에는 절대 출력하지 않는다. 영속 저장이 추가되면 해시 기반 검증으로 별도 변경한다.

#### Room

| 저장 요소 | 권장 타입 | 결정 이유 |
|---|---|---|
| 방 ID | `RoomId` | Manager 조회 키와 동일한 타입 |
| 방 이름 | `std::wstring` | 생성 옵션에서 이동 또는 복사해 보관 |
| 최대 인원 | `uint32` | 방 생성 경계값 검증과 현재 인원 비교 |
| 비공개 여부 | `bool` | 비밀번호 검사 필요 여부 결정 |
| 비밀번호 | `std::wstring` | private 방 입장 검증에만 사용 |
| 방장 | `PlayerId` | Player 객체와 별도로 안정적인 식별자 사용 |
| 멤버 | `std::vector<PlayerId>` | Session·Player 객체를 소유하지 않고 입장 순서를 보존 |
| Room 잠금 | `mutable Mutex` | 멤버·방장·인원 관련 상태를 하나의 임계 구역에서 보호 |

멤버 조회는 최대 인원 상한이 작은 전제에서 선형 탐색한다. 별도 `unordered_map`과 입장 순서 컨테이너를 동시에 두면 두 저장소의 일관성을 추가로 관리해야 하므로 현재 단계에서는 사용하지 않는다. 방장 퇴장 시 멤버 vector에서 가장 앞에 남은 PlayerId를 새 방장으로 선택한다.

#### RoomManager

| 저장 요소 | 권장 타입 | 결정 이유 |
|---|---|---|
| Room 저장소 | `std::unordered_map<RoomId, std::shared_ptr<Room>>` | RoomId 기반 Create/Find/Remove 평균 O(1) |
| 다음 Room ID | `RoomId` | Manager 잠금 안에서만 발급하므로 별도 atomic 불필요 |
| Manager 잠금 | `mutable Mutex` | 저장소와 다음 ID를 같은 경계에서 보호 |

다음 Room ID의 초깃값은 `1`이다. 발급과 저장소 삽입은 Manager 잠금 범위에서 수행하고, 개별 Room의 입장·퇴장 로직은 Manager 잠금을 해제한 뒤 실행한다.

#### 결과 타입

Create, Join, Leave 실패를 `bool` 하나로 반환하지 않고 작업별 `enum class`로 구분한다. Create 성공 결과는 상태 코드와 생성된 `RoomId`를 함께 보유하고, Join 결과는 성공·방 없음·다른 방 소속·중복 입장·정원 초과·비밀번호 불일치·입력 무효를 구분한다. Leave 결과는 성공·방 없음·멤버 아님·입력 무효를 구분하며, 성공 결과에 빈 방 여부를 포함해 Manager 제거 판단에 사용한다.

### 3.9 전방 선언과 헤더 의존성

| 파일 | 전방 선언 | 완전한 타입이 필요한 위치 |
|---|---|---|
| `RoomTypes.h` | 없음 | 생성 옵션과 결과가 값 타입으로만 구성됨 |
| `Player.h` | 없음 | Room 객체를 저장하지 않고 `RoomId`만 저장 |
| `Room.h` | 없음 | 멤버도 `PlayerId` 값으로만 저장 |
| `Room.cpp` | 없음 | RoomTypes의 값 타입만 사용 |
| `RoomManager.h` | `class Room; class Player;` | `shared_ptr<Room>` 및 Create 입력 선언에 사용 |
| `RoomManager.cpp` | 없음 | Room 생성과 메서드 호출을 위해 `Room.h`, Player 접근을 위해 `Player.h` 포함 필요 |

전방 선언은 클래스에만 적용한다. `RoomId`, 생성 옵션, 결과 enum처럼 크기와 정의가 필요한 값 타입은 공통 `RoomTypes.h`를 포함한다. 전방 선언을 공용 `pch.h`에 몰아넣기보다 실제로 필요한 각 헤더 가까이에 두는 것을 권장한다.

### 3.10 Room 권장 양식: 저장 필드와 메서드

#### 저장 필드

| 접근 | 이름 | 타입 | 초기값/규칙 |
|---|---|---|---|
| private | 방 ID | `RoomId` | 생성 시 주입, 이후 변경 금지 |
| private | 방 이름 | `std::wstring` | 1~30자, 앞뒤 공백 제거 후 저장 |
| private | 최대 인원 | `uint32` | 권장 1~8, 생성 후 변경 금지 |
| private | 비공개 여부 | `bool` | 생성 후 변경 금지 |
| private | 비밀번호 | `std::wstring` | private 방에서만 저장, 외부 반환 금지 |
| private | 방장 ID | `PlayerId` | 최초 생성자, Leave 때만 승계 |
| private | 멤버 ID 목록 | `std::vector<PlayerId>` | 입장 순서 보존, 생성자를 첫 원소로 저장 |
| private | 동기화 객체 | `mutable Mutex` | 모든 멤버·방장 조회 및 변경 보호 |

#### 생성과 조회 메서드

| 권장 이름 | 반환 타입 | 규칙 |
|---|---|---|
| `Room(...)` | 해당 없음 | 모든 필수 값을 받아 완전한 Room만 생성 |
| `GetId()` | `RoomId` | 값 반환 |
| `GetName()` | `std::wstring` | 잠금 후 복사본 반환 |
| `GetMaxPlayers()` | `uint32` | 값 반환 |
| `IsPrivate()` | `bool` | 값 반환 |
| `GetHostId()` | `PlayerId` | 잠금 후 값 반환 |
| `GetPlayerCount()` | `size_t` | 잠금 후 멤버 수 반환 |
| `GetPlayerIds()` | `std::vector<PlayerId>` | 잠금 후 스냅샷 복사본 반환 |
| `IsEmpty()` | `bool` | 잠금 후 판정 |
| `Contains(PlayerId)` | `bool` | PlayerId로 잠금 후 선형 탐색 |

#### 변경 메서드

| 권장 이름 | 반환 타입 | 규칙 |
|---|---|---|
| `SetName(std::wstring)` | `bool` 또는 전용 결과 enum | 유효성 검사 성공 시에만 변경 |
| `CanEnter(PlayerId, password)` | `JoinRoomResult` | 상태를 변경하지 않고 중복·정원·비밀번호 검사 |
| `Enter(PlayerId, password)` | `JoinRoomResult` | 모든 검사 성공 시 PlayerId를 한 번만 추가 |
| `Leave(PlayerId)` | `LeaveRoomResult` | 멤버 제거, 필요하면 방장 승계, 빈 방 여부 반환 |

방 ID, 최대 인원, 공개 여부, 비밀번호, 방장, 멤버 목록에는 일반 setter를 제공하지 않는다. 이 값들은 서로 연관된 불변식을 가지므로 생성자 또는 Enter/Leave 정책 메서드를 통해서만 변경한다. 특히 비밀번호 getter도 제공하지 않고 비밀번호 일치 여부만 내부에서 판정한다.

ClientSession은 Room의 저장 필드나 메서드 인자로 사용하지 않는다. 방 패킷 전송이 필요하면 Room이 반환한 PlayerId 스냅샷을 역할 A의 세션 관리 계층이 `PlayerId -> ClientSession`으로 변환한다.

## 4. 실제 수행 순서

### Step 1. 기준선 확인 — 10분

- 루트 설계 문서의 역할 분담과 Jira Story 2/3/4를 다시 확인한다.
- `ServerCore/Types.h`, `Server/ClientSession.*`, 기존 역할 B 계획을 확인한다.
- 역할 B 파일이 아직 없고 역할 A 파일을 수정하지 않는다는 상태를 기록한다.

완료 기준:

- 기준 문서와 실제 저장소 사이의 차이가 목록으로 남아 있다.
- 수정 금지 대상인 역할 A 파일 목록이 명시되어 있다.

### Step 2. 식별자·소유권 계약 작성 — 15분

- PlayerId, RoomId 타입, invalid 값, 발급 책임을 표로 확정한다.
- ClientSession, Player, Room, RoomManager 사이의 강한 참조와 식별자 참조 방향을 확정한다.
- 순환 소유가 없는지 검토한다.

완료 기준:

- 각 객체의 생성 주체, 보유 주체, 제거 조건을 한 문장으로 설명할 수 있다.
- Player가 동시에 두 Room에 속할 수 있는 경로가 계약상 존재하지 않는다.

### Step 3. 요청·결과 계약 작성 — 20분

- CreateRoom, JoinRoom, LeaveRoom, Disconnect cleanup별 최소 입력을 적는다.
- 성공 결과와 모든 예상 실패 결과를 구분한다.
- 실패 시 상태 비변경 원칙과 비밀번호 비노출 원칙을 명시한다.

완료 기준:

- 역할 A가 결과를 패킷 응답으로 변환할 때 추가로 Room 내부를 조회할 필요가 없다.
- 같은 실패가 서로 다른 의미로 중복 정의되지 않는다.

### Step 4. 정책 숫자와 경계값 합의 — 10분

- maxPlayers 최소/최대값
- 방 이름 최소/최대 길이와 허용 문자
- 비공개 방 비밀번호 최소/최대 길이
- 방장 승계 규칙

완료 기준:

- 모든 숫자와 정책에 결정자와 근거가 기록되어 있다.
- 미합의 항목은 `TBD`로 숨기지 않고 작업 차단 항목으로 표시한다.

### Step 5. 역할 A 전달 및 승인 기록 — 5분

- 역할 A에게 입력, 결과, Disconnect cleanup 호출 시점만 전달한다.
- 역할 A가 Session 내부 구조를 바꾸도록 요구하지 않는다.
- 합의자와 합의 시각, 변경 요청을 문서에 기록한다.

완료 기준:

- 역할 A가 수정해야 할 자기 소유 파일과 역할 B가 작성할 파일이 분리되어 있다.
- 승인되지 않은 계약 항목이 명시적으로 남아 있다.

예상 소요 시간은 약 60분이다. 정책 숫자에 대한 제품 결정이 지연되면 Step 4는 별도 차단 항목으로 남긴다.

## 5. 산출물

첫 작업 종료 시 다음 문서가 있어야 한다.

1. 확정된 식별자·소유권 표
2. CreateRoom/JoinRoom/LeaveRoom/Disconnect cleanup 입력·결과 표
3. Room 정책 숫자와 방장 승계 규칙
4. 역할 A/B 파일 소유 경계
5. 미합의 사항, 결정자, 결정 기한
6. 검증 체크리스트와 캡처 목록

코드 파일, 프로젝트 파일, 역할 A 소유 파일은 이 작업의 산출물이 아니다.

## 6. 검증 기준

| 검증 ID | 검증 항목 | 합격 기준 | 현재 |
|---|---|---|---:|
| AC-01 | 역할 경계 | 역할 B 계약이 Session/Listener 내부 구현을 요구하지 않음 | O |
| AC-02 | 식별자 | PlayerId/RoomId 타입, invalid 값, 발급 책임이 한 가지로 정의됨 | O(초안) |
| AC-03 | 소유권 | Player와 Room 사이 강한 참조 순환이 없음 | O(초안) |
| AC-04 | 단일 Room 불변식 | 한 Player가 동시에 두 Room의 멤버가 될 수 없음 | O(초안) |
| AC-05 | 실패 원자성 | 모든 Join 실패에서 Room/Player 상태 변경이 금지됨 | O(초안) |
| AC-06 | 비밀번호 보호 | 로그와 결과에 비밀번호 원문을 포함하지 않음 | O(초안) |
| AC-07 | 정책 경계값 | 최대 인원과 문자열 길이 숫자가 확정됨 | O |
| AC-08 | 방장 승계 | 결정적인 승계 규칙이 구현·검증됨 | O |
| AC-09 | 빈 방 제거 | Closing 전환 후 Manager 삭제가 구현·검증됨 | O |
| AC-10 | 역할 A 승인 | 합의자와 시각이 기록됨 | X |

`O(초안)`은 문서에 권장안이 있으나 역할 A와 합의 전이라는 뜻이다. AC-01부터 AC-10까지 모두 `O`가 되어야 첫 작업을 완료로 판정한다.

## 7. 검증 및 테스트 결과

현재는 구현 전 계약 단계이므로 실행 테스트를 하지 않는다.

| 확인 항목 | 결과 | 근거 |
|---|---:|---|
| 루트 설계 문서 확인 | O | 역할 B 담당이 Player/Room/RoomManager/RoomTypes임을 확인 |
| 전체 하위 폴더 구조 확인 | O | ServerCore, Server, DummyClient, Binary, Libraries와 생성 산출물 확인 |
| 역할 B 기존 소스 존재 여부 | O | Player, Room, RoomManager, RoomTypes 구현 완료 |
| 현재 공통 정수 타입 확인 | O | `ServerCore/Types.h`에 `uint64` 정의 존재 |
| 역할 A 네트워크 골격 확인 | O | Session, Listener, ClientSession 존재 |
| API 계약 역할 A 승인 | X | 아직 공유·승인 전 |
| 구현 및 실행 테스트 | O | Debug 도메인 테스트와 x64 Debug/Release 빌드 성공 |

여기서 X는 테스트 실패가 아니라 미수행 또는 미합의 상태를 뜻한다.

## 8. 트러블슈팅 포인트

### 8.1 제품 정책 숫자가 설계 문서에 없음

- 현상: maxPlayers 상한과 문자열 길이 제한이 정의되지 않았다.
- 위험: 구현자마다 다른 상수를 사용하고 클라이언트 검증과 서버 검증이 불일치할 수 있다.
- 조치: 요구사항 결정자에게 숫자를 확인하고 계약서에 근거와 함께 기록한다.
- 완료 기준: 경계값 바로 아래, 경계값, 경계값 바로 위의 검증 사례를 만들 수 있다.

### 8.2 Disconnect와 Leave의 중복 호출

- 현상: 사용자가 Leave를 보낸 직후 연결이 끊기면 두 정리 경로가 연속 호출될 수 있다.
- 위험: 잘못된 인원 감소, 다른 방 삭제, 중복 방장 승계가 발생할 수 있다.
- 조치: cleanup을 중복 호출해도 최초 한 번만 상태가 바뀌는 계약을 둔다.
- 완료 기준: 동일 Player의 Leave 후 Disconnect에서 두 번째 호출은 상태를 바꾸지 않는다.

### 8.3 빈 방 확인과 자동 제거 사이의 경쟁

- 현상: 마지막 Leave가 빈 방을 확인한 직후 새 Join이 들어올 수 있다.
- 위험: 새 멤버가 들어온 Room을 RoomManager가 제거할 수 있다.
- 조치: 자동 제거 책임과 삭제 직전 재확인 조건을 계약으로 확정한다.
- 완료 기준: Join/Leave/Remove 동시 시나리오에서 멤버가 있는 Room이 제거되지 않는다.

### 8.4 방장 승계 기준의 비결정성

- 현상: 순서를 보장하지 않는 컨테이너의 첫 원소를 방장으로 고르면 실행마다 결과가 달라질 수 있다.
- 위험: 서버와 클라이언트의 예상 방장이 달라질 수 있다.
- 조치: 입장 순서처럼 명시적으로 보존되는 값을 기준으로 승계한다.
- 완료 기준: 동일한 입장·퇴장 순서에서 항상 동일한 PlayerId가 새 방장이 된다.

### 8.5 비밀번호 노출

- 현상: 디버그 로그나 실패 응답에 입력값 전체를 출력할 가능성이 있다.
- 위험: 콘솔 캡처와 로그 파일에 비밀번호가 남는다.
- 조치: 비밀번호는 성공 여부 판정에만 사용하고 로그·응답·캡처에서 제외한다.
- 완료 기준: 계약 검토 및 이후 테스트 로그 검색에서 비밀번호 원문이 발견되지 않는다.

## 9. 캡처해야 할 이미지

첫 작업 보고용으로 다음 두 장이면 충분하다.

1. 루트 DOCX의 역할 분담과 Jira Story 2/3이 함께 보이는 화면
2. 이 문서의 `검증 기준` 표에서 O/X 상태와 역할 A 승인 대상이 보이는 화면

구현 이후에 촬영할 빌드 성공, 입장 실패, 방장 승계, 빈 방 삭제 화면은 이번 첫 작업의 증빙에 포함하지 않는다. 캡처에는 로컬 사용자 경로, 비밀번호, 개인 정보를 노출하지 않는다.

## 10. 첫 작업 종료 조건

- AC-01부터 AC-10까지 모두 `O`로 갱신되어 있다.
- 정책 숫자와 방장 승계 규칙에 합의자와 근거가 있다.
- 역할 A는 Create/Join/Leave/Disconnect cleanup의 입력·결과 의미를 확인했다.
- 역할 B는 Session, Listener, ClientSession 파일을 수정하지 않았다.
- 다음 작업인 `Player`와 `RoomTypes` 설계를 시작할 수 있을 정도로 미정 계약이 없다.
