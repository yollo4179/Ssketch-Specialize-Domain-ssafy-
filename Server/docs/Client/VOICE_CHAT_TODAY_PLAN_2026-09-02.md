# Vivox 음성 채팅 오늘 작업표 (2026-09-02)

## 상태 표기

- `O(완료)`: 코드, 설정 또는 검증 산출물이 확인된 상태
- `X(미완료)`: 아직 구현·설정·검증이 끝나지 않은 상태
- Dashboard처럼 계정 권한이 필요한 작업은 실제 화면에서 활성화가 확인되어야 `O(완료)`로 변경한다.

## 오늘 목표

클라이언트가 먼저 Vivox 사용 흐름과 서버 인증 계약을 정의한다. 이후 C++ IOCP 서버는 클라이언트가 확정한 요청·응답 계약과 채널 규칙을 따라 구현할 수 있게 한다.

| 순서 | 상태 | 작업 | 완료 기준 | 산출물 |
|---:|:---:|---|---|---|
| 1 | O(완료) | Unity Dashboard 및 Vivox 패키지 설정 | Dashboard에서 Vivox 활성화 확인, Unity 패키지 설치, 패키지 해석 및 씬 실행 성공 | `Client/Packages/manifest.json`, `packages-lock.json`, 본 문서 체크리스트 |
| 2 | O(완료) | 클라이언트 음성 구조와 서버 인증 경계 정의 | Vivox SDK 래퍼, 토큰 공급 인터페이스, 상태 모델의 책임 분리 | `Client/Assets/Game/Features/VoiceChat/` |
| 3 | X(미완료) | Vivox 초기화·로그인 구현 | Unity Services/Vivox 초기화 후 게임 사용자 기준 로그인 성공 | 초기화 서비스 및 오류 처리 |
| 4 | X(미완료) | RoomId 기반 채널 참가·퇴장 구현 | 방 입장 시 해당 음성 채널 참가, 방 퇴장·변경 시 기존 채널 퇴장 | 채널명 규칙과 RoomService 연동 |
| 5 | X(미완료) | 마이크 음소거 및 참가자 UI 구현 | 음소거 상태 전환, 참가자 입·퇴장과 발화 상태 표시 | 대기방 음성 UI |
| 6 | X(미완료) | 서버 연동용 토큰 요청 계약 확정 | 클라이언트가 요구하는 필드, 오류, 만료·재요청 규칙 문서화 | `Server/docs/Packets/Voice/` 계약 문서 |
| 7 | X(미완료) | 클라이언트 자동 검증 | 채널명, 방 전환, 음소거, 토큰 요청 매핑 테스트 통과 | Unity EditMode 테스트 결과 |
| 8 | X(미완료) | 다중 클라이언트 통신 검증 | 같은 RoomId끼리만 상호 음성 확인, 다른 RoomId 격리 확인 | 수동 E2E 검증 기록 |

## 1단계 — Unity Dashboard 및 패키지 설정

| 세부 항목 | 상태 | 현재 확인 내용 / 완료 조건 |
|---:|:---:|---|
| 1-1 Unity 프로젝트 연결 확인 | O(완료) | `cloudProjectId=fadcfc8c-2a88-4123-8574-1f3076707519`, `organizationId=qkd123tkd`가 프로젝트 설정에 존재한다. |
| 1-2 Dashboard Vivox 서비스 활성화 | O(완료) | 사용자가 Vivox 설치 후 씬에서 실제 테스트 완료를 확인했다. Vivox 발급 설정도 프로젝트에 생성되어 있다. |
| 1-3 Vivox 패키지 등록 | O(완료) | `com.unity.services.vivox` 16.11.0과 `com.unity.services.authentication` 2.0.0이 등록되었다. |
| 1-4 패키지 의존성 해석 | O(완료) | `packages-lock.json`에 Vivox, Authentication, Unity Services Core 의존성이 해석되었다. |
| 1-5 Unity 씬 실행 확인 | O(완료) | 사용자가 Unity 씬에서 Vivox 동작 테스트 완료를 확인했다. 별도 BatchMode 실행은 열린 Unity 프로세스와 중복되어 종료 코드 1이므로 성공 근거에서 제외한다. |

## 2단계 — 클라이언트 음성 구조와 서버 인증 경계

| 세부 항목 | 상태 | 구현 내용 |
|---:|:---:|---|
| 2-1 음성 상태 모델 | O(완료) | Vivox SDK 타입과 분리된 `VoiceChatState`, `VoiceChatSnapshot`을 정의했다. |
| 2-2 RoomId 채널명 규칙 | O(완료) | `VoiceChannelName.FromRoomId`가 `room_voice_{RoomId}` 형식으로 생성하며 0번 방을 거부한다. |
| 2-3 Vivox SDK 경계 | O(완료) | 초기화, 로그인, 음성 전용 채널, 퇴장, 음소거를 `IVivoxSdkGateway`로 분리했다. |
| 2-4 서버 토큰 요청 경계 | O(완료) | `IVivoxAccessTokenClient`와 `VivoxAccessTokenRequest`로 C++ 서버 구현 지점을 정의했다. |
| 2-5 Vivox 토큰 공급 어댑터 | O(완료) | `ServerVivoxTokenProvider`가 게임 PlayerId와 현재 RoomId를 SDK 토큰 요청에 결합한다. |
| 2-6 앱 서비스 등록 | O(완료) | `AppServices.Vivox`를 통해 다음 단계의 초기화 서비스가 SDK 경계를 사용하도록 조립했다. |
| 2-7 컴파일 검증 | O(완료) | `dotnet build Client/Assembly-CSharp.csproj` 결과 경고 0개, 오류 0개다. |

## 클라이언트가 먼저 확정할 규칙

- Vivox 채널명은 RoomId에서 결정되는 단일 함수로 생성한다.
- 클라이언트에는 Vivox 서명 키를 저장하지 않는다.
- Vivox가 토큰을 요구하면 클라이언트 토큰 공급자가 C++ 서버 인증 API를 호출한다.
- 서버는 로그인한 GamePlayerId와 요청된 RoomId를 세션 정보로 검증한다.
- 방 변경 시 기존 음성 채널을 먼저 정리하고 새 방 채널에 참가한다.
- 서버 인증 기능이 준비되기 전에는 명확한 미지원 오류를 반환하며, 클라이언트 비밀키 방식으로 우회하지 않는다.

## 오늘 종료 조건

- 1~7번이 모두 `O(완료)`이다.
- 8번은 Dashboard 활성화와 실행 가능한 두 클라이언트 환경이 확보되면 수행하고, 여건이 없으면 차단 원인을 기록한다.
- 기능별로 분리해 검증한 뒤 한국어 커밋으로 남긴다. 사용자가 별도로 요청하기 전에는 푸시하지 않는다.
