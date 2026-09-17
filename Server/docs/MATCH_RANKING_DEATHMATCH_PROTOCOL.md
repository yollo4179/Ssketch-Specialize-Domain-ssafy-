# 최종 순위 및 최상위 동점 데스매치

## 서버 처리 순서

1. 마지막 라운드 평가 결과를 집계하고 기존 2301을 전송한다.
2. 누적 평가 점수로 경쟁 순위(1, 1, 3 방식)를 계산하여 2302를 전송한다.
   - 단독 1위: status=3(Final). 하위 동점은 공동 순위로 유지한다.
   - 공동 1위: status=1(AwaitingDeathmatch). 최상위 동점자 명단을 고정한다.
3. 평가 결과 표시 시간과 기존 전환 준비 절차가 끝나면:
   - 단독 1위: 기존 게임 종료 절차를 수행한다.
   - 공동 1위: GameLoopPhase=4(Deathmatch), status=2인 2302와 2904 페이즈 시작을 전송한다.
4. 현재 호스트가 2303으로 데스매치 참가자 전원의 순위를 제출한다.
5. 검증 성공 시 해당 그룹만 1..N위로 확정하고 status=3인 2302를 전송한 뒤 2901 게임 종료를 전송한다.

누적 점수는 변경하지 않는다. 최종 순위는 반드시 Rank 필드를 사용하며 점수만으로 재정렬하지 않는다.
예: 누적 점수 20,20,20,15,15에 데스매치 순서가 C,A,B이면 C=1,A=2,B=3,D=4,E=4이다.
점수 비교는 서버가 누적한 float 값의 동일성 기준이며 별도 반올림은 하지 않는다.
모두 0점인 경우에도 공동 1위 전원이 대상이다.

## 2302 S2CMatchRankingNotification

TCP, little-endian, pack(1). 총 크기는 11 + EntryCount * 13 + DeathmatchPlayerCount * 8 바이트.

| 필드 | 형식 | 설명 |
|---|---|---|
| size | uint16 | TCP 헤더 포함 전체 길이 |
| packetId | uint16 | 2302 |
| GameLoopId | uint32 | 판 식별자 |
| Status | uint8 | 1=대기, 2=데스매치 진행, 3=최종 확정 |
| EntryCount | uint8 | 전체 순위 항목 수 |
| DeathmatchPlayerCount | uint8 | 최상위 동점자 수, 단독 우승이면 0 |
| Entries | 반복 | PlayerIdentifier(uint64), TotalScore(float32), Rank(uint8) |
| DeathmatchPlayers | uint64 배열 | 고정된 데스매치 참가자 명단 |

Entries는 Rank 오름차순이다. 공동 순위 내 PlayerIdentifier 정렬은 표시 순서일 뿐 승패 기준이 아니다.
데스매치 후에도 DeathmatchPlayers는 참가 이력으로 유지되며 순서 자체는 경기 결과가 아니다.
우승자는 Status=3인 Entries의 Rank=1 항목이다. Status=1/2에서는 우승자를 표시하지 않는다.

## 2303 C2SDeathmatchResultRequest

TCP, 현재 호스트만 제출. 총 크기는 9 + PlayerCount * 8 바이트.

| 필드 | 형식 | 설명 |
|---|---|---|
| size | uint16 | TCP 헤더 포함 전체 길이 |
| packetId | uint16 | 2303 |
| GameLoopId | uint32 | 현재 판 |
| PlayerCount | uint8 | 2~6 |
| OrderedPlayers | uint64 배열 | 1위부터 최하위까지 참가자 전원 |

서버는 현재 호스트, 활성 권한, Playing 상태, 현재 GameLoopId, 진행 중인 Deathmatch 페이즈,
고정된 참가자 명단과 배열의 완전 일치를 검사한다. 누락, 중복, 비참가자, 이전 판, 조기 제출,
종료 후 재제출은 거절한다. 거절 시 game_loop 채널의 deathmatch_result_rejected를 기록한다.
승인된 최종 결과는 2302로 전원에게 전달된다.

## Client 연동 및 현재 범위

- 이번 변경은 Server에만 적용했다. 기존 Client는 2302 수신, 2303 송신 및 GameLoopPhase=4를 구현해야 한다.
- 데스매치 전투, 탈락 순서, 동시 탈락 처리, 화면 전환은 아직 구현하지 않았다.
- 서버는 현재 호스트가 판정한 완전한 순서를 검증·반영한다. 전투의 승패를 직접 시뮬레이션하지 않는다.
- 데스매치는 자동 종료 타이머가 없다. 정상 2303 수신까지 종료를 보류한다.
  기존 호스트 이탈/정지 감지에 의한 중단은 유지된다.
- 일반 참가자 이탈을 탈락 순위로 어떻게 처리할지는 후속 데스매치 규칙에서 정해야 한다.
  2303은 이탈자를 포함해 시작 시 고정된 대상 전원의 순서를 요구한다.
- 이전 페이즈의 timer callback은 revision 검사로 차단된다. 게임 재시작/중단 시 순위 상태를 초기화한다.
- 신규 패킷과 페이즈를 지원하지 않는 Client에서는 공동 1위 판이 정상 종료되지 않을 수 있다.
  서버/클라이언트 프로토콜을 함께 배포해야 한다.
