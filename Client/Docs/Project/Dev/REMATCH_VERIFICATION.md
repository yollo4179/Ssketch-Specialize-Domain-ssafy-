# 엔딩에서 대기실 복귀 후 재경기 검증

## 발견 및 수정

2026-09-17 로컬 서버 연결로 첫 경기 3라운드를 완료했다. 정상 종료 후 EndingScene에서 대기실 복귀 핸들러를 실행했고, 같은 방에서 실제 시작 버튼 핸들러가 요청을 수락했다.

그러나 두 번째 InGameScene 생성 시 새 GameLoopStart보다 먼저 이전 경기의 Finished 스냅샷을 재생해 엔딩으로 되돌아갔다. 이후 호스트 시뮬레이션이 없어 서버는 두 번째 경기를 HostStalled로 종료했다.

- `GameLoopClientService`: Room.GameStarted에서 이전 경기 스냅샷·최종 점수·전환 준비 재시도를 초기화한다. 대기실의 씬 전환 구독자보다 먼저 앱 서비스가 구독하므로 새 씬이 이전 종료를 재생하지 않는다.
- `RoomService`: 종료 시 서버의 ResetMatchState와 같이 참가자의 준비 상태도 false로 되돌린다. 이미 Waiting이면 중복 종료를 무시해 새 준비 상태를 덮어쓰지 않는다.

## 자동 테스트

- Unity EditMode: RoomServiceTests + GameLoopClientServiceTests **14/14 통과**.
- 새 회귀 검사: 종료→같은 방 유지→재시작, 준비 상태 해제와 중복 종료, 새 씬 요청 전에 이전 Finished/최종 점수 초기화, 다음 loop 정상 수신.
- 서버 도메인 테스트 **9개 그룹 통과**. 자세한 범위는 `Server/docs/REMATCH_VERIFICATION_2026-09-17.md`에 기록했다.

## 실제 재생 범위

수정 후 재검증 **통과**: 방 22에서 GameLoop 1의 3라운드 정상 종료 → EndingScene → ReturnToWaitingRoom 핸들러 → 같은 WaitingRoomScene → UI_WaitingRoom.TryRequestGameStart → GameLoop 2의 낮/밤/평가 진행 → 2라운드 InGameScene 유지까지 확인했다. 결과는 `PASS sameRoom=True firstLoop=1 secondLoop=2 round=2 scene=InGameScene`이다. 테스트 후 Play Mode를 종료했다.

로컬 서버와 Unity Editor 단일 클라이언트로 검증한다. 다중 클라이언트의 준비 완료 및 동시 복귀 검증은 별도 범위다. 테스트 중 기존 VoiceNotAvailable 및 DevStage MainCamera 오류가 관측되어, 전체 콘솔 무오류로 보고하지 않는다.
