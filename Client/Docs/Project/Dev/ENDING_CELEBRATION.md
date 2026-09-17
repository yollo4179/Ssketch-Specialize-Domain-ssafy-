# 축제 엔딩 제작과 캐릭터 교체

## 확인 방법

- 씬: `Assets/Game/App/Scenes/EndingScene.unity`
- 일반 우승 미리보기: `Tools > Ending > Preview Golden Throne`
- 데스매치 우승 미리보기: `Tools > Ending > Preview Deathmatch Chair`
- 무대 재생성: `Tools > Ending > Build Festival Ending`

미리보기는 Editor에서만 임시 참가자와 테스트 그림을 만든다. 실제 게임 결과나 씬에 테스트 점수를 저장하지 않는다. 현재 씬의 수정이 있으면 먼저 저장해야 한다. 결과 없이 EndingScene을 직접 실행하면 가짜 우승자를 만들지 않고 안내를 보여 준다.

## 현재 구현

일반 우승은 황금 의자에 우승자 한 명, 무릎 꿇은 나머지 세 명이다. 데스매치 우승은 최종 탈락자가 의자 역할을 맡고 다른 두 명이 무릎을 꿇는다. 데스매치 탈락 기록의 마지막 참가자를 사용하며, 한 판정 틱에 여러 명이 함께 탈락한 경우에는 기존 결투 기록 순서의 마지막 사람을 사용한다.

그림은 **최종 우승자가 직접 그린 작품 중 최고 평균 평점의 작품**이다. 누적 우승 점수와 작품 평균 평점(소수점 한 자리)을 구분한다. 참가자별 최고작 텍스처를 라운드 정산 때 복사해 씬 전환에도 보존한다. 데스매치 우승자는 점수 순위 첫 번째 참가자와 달라도 그 사람의 작품을 선택한다.

카메라는 18초 동안 이동하고 마지막 구도에 정지한다. 금색·보라색·청록색 무대, 전구와 깃발, 풍선, 움직이는 꽃가루를 포함한다. 기존 대기실 복귀 버튼과 입력 잠금은 유지한다.

## 새 캐릭터 연결

현재 인게임 캐릭터 메시를 굽거나 참조하지 않는다. `PF_EndingActor.prefab`의 중립 마네킹으로 구도만 확인한다.

1. `Assets/Game/Features/Match/Prefabs/EndingCelebration/EndingCelebrationConfig.asset`을 선택한다.
2. `Character Models`를 새 스킨 목록 크기만큼 늘리고 각 **SkinId 인덱스**에 새 모델을 넣는다.
3. `Prefab`은 유효한 Humanoid Animator가 있는 **시각 전용 프리팹**을 사용한다. 플레이어 입력·네트워크·물리 로직이 붙은 전체 플레이어 프리팹은 사용하지 않는다.
4. 각 모델의 `Height`로 키를 맞추고 `Seated Offset`, `Kneeling Offset`, `Chair Offset`으로 접촉 위치를 맞춘다. 위치는 배치 슬롯의 로컬 좌표다.
5. `Pose_Seated.asset`, `Pose_Kneeling.asset`, `Pose_HumanChair.asset`에서 엉덩이 높이, 몸통과 팔·다리 방향, 고개 각도를 조정한다.

모델이 없거나 Humanoid가 아니면 마네킹을 표시한다. Humanoid 방향 기반 포즈를 공유하지만, 새 모델의 체형·관절 비율에 따른 손·발·의자 접촉은 새 모델을 받은 뒤 확인하고 보정해야 한다. 현재 캐릭터별 애니메이션 클립이나 고정 포즈 메시를 생성하지 않는다.

## 구조

- `EndingCelebrationBuilder`: 독립 무대/중립 마네킹 Prefab과 설정 에셋을 만들고 EndingScene에 연결한다.
- `EndingCelebration`: 결과를 읽어 배우를 배치하고 작품·평점을 표시하며 카메라와 꽃가루를 움직인다.
- `EndingActorView` / `EndingPoseProfile`: 모델 교체와 공유 자세를 담당한다.
- `MatchResultBuilder` / `MatchResult`: 참가자 식별자, SkinId, 최고작과 평점, 데스매치 우승자·최종 패자를 씬 사이에 전달한다.

`ProjectConfig.asset`은 서버·음성 접속 설정이며 엔딩 무대 설정 파일이 아니다. 통상 게임 진행에서 유지되는 GameInstance/SceneFlow가 엔딩을 연다. 단독 미리보기는 온라인 서비스를 새로 초기화하지 않는다.

## 검증

- EditMode: `EndingCelebrationTests`, `MatchWinnerTests`, `DuelArenaBoutTests` 총 20개 통과.
- 일반/데스매치 둘 다 4명, 황금 의자 표시 분기, 작품 선택/평점 소수점, 중복 닉네임 식별, 초기화 멱등성, 빈 결과, 현재 캐릭터 에셋 참조 없음 확인.
- 카메라 0~18초의 7개 시점, 16:9·3:2·4:3에서 작품과 평점의 화면 범위 검사 통과.
- `Client/Art/references/Ending_gold_*.png`, `Ending_duel_*.png`: 실제 무대 에셋과 임시 테스트 그림/마네킹의 렌더.
- 실제 신규 캐릭터·온라인 다중 접속은 별도 통합 검증이 필요하다.

## 2026-09-17 추가 검증 및 카탈로그 연결

황금 의자와 데스매치 의자 미리보기를 Play Mode에서 실행했다. 각각 4명 배치, Preview2 우승과 Preview1 의자 배치, 카메라 이동, 평점 표시를 확인했다. 최종 실행 오류 0. Quick Playtest 자동 접속은 미리보기 종료 시 복원한다.

병행 반영된 카탈로그 연결로 위의 초기 마네킹 전용 설명과 달리 `SkinCatalog`/`Characters`에서 모델을 찾는다. `CharacterModels`는 직접 지정 예외용이다. 새 캐릭터는 교체 후 접촉 위치와 자세를 확인해야 한다. 기존 20개 테스트 통과 기록은 카탈로그 변경 이전 결과다.
