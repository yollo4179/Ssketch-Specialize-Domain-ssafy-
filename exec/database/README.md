# DB 덤프 안내 — 해당 없음

## 결론

SSketch는 현재 관계형 DB, NoSQL DB, Redis 등 외부 데이터베이스를 사용하지 않습니다.
따라서 제출할 DB 스키마, 계정, 접속 정보, 마이그레이션 또는 최신 덤프 파일이 없습니다.
이 문서는 “DB 덤프 파일 최신본” 제출 항목이 누락된 것이 아니라 프로젝트 구조상
**덤프 대상 없음(Not Applicable)**임을 명시하기 위한 파일입니다.

## 데이터 보관 방식

- C++ 게임 서버가 방, 접속 세션, 플레이어, 매치, 그림, 평가 상태를 메모리에서 관리합니다.
- 서버 프로세스를 재시작하면 위 런타임 상태는 초기화됩니다.
- 사용자 닉네임과 클라이언트 설정은 Unity 클라이언트의 로컬 설정으로 보관됩니다.
- 서버 로그는 실행 작업 디렉터리의 `Utils/logs/`에 파일로 남지만 DB가 아닙니다.
- AI 모델 파일 `AiService/models/QuickDraw101.onnx`와 Unity ScriptableObject 에셋은 정적
  파일이며 DB가 아닙니다.

## 코드 확인 근거

- `Server/Server/Model/Room/Managers/RoomManager.*`: 인메모리 방 관리
- `Server/Server/Session/SessionManager.*`: 인메모리 접속 세션 관리
- `Server/Server/Model/Player/PlayerManager.*`: 인메모리 플레이어 관리
- `Server/Server/Model/Room/Services/GameLoop/GameLoopService.*`: 인메모리 매치 진행
- `Server/vcpkg.json`: 서버 외부 의존성은 `spdlog`뿐이며 DB 드라이버가 없음
- `Client/Packages/manifest.json`: DB SDK가 없음

향후 DB가 도입되면 이 폴더에 날짜·버전이 포함된 최신 덤프와 복원 명령, 문자셋,
DBMS 정확한 버전, 마이그레이션 순서 및 검증 쿼리를 함께 추가해야 합니다. 실제 계정과
비밀번호는 덤프나 문서가 아니라 별도 비밀 관리 수단으로 전달합니다.
