# SSketch 포팅 매뉴얼


## 0. 제출물과 실행 구성

```text
S15P21D204/
├─ Client/                 Unity 클라이언트
├─ Server/                 C++20 IOCP 게임 서버
├─ AiService/              Python AI 그림 판정 프록시(선택)
├─ .gitlab/                GitLab CI/CD 스크립트
└─ exec/
   ├─ README.md            본 포팅 매뉴얼
   └─ database/README.md   DB 덤프 대상 없음 설명
```

실행 순서는 다음과 같습니다.

1. C++ 게임 서버 실행
2. AI 평가 기능을 시연할 때만 AI 판정 프록시 실행
3. Unity Editor 또는 Windows 클라이언트 2~4개 실행
4. 한 클라이언트가 방을 만들고 나머지가 참가한 뒤 게임 시작

## 1. 개발·빌드 환경

### 1.1 필수 제품과 버전

| 구분 | 프로젝트 기준 |
|---|---|
| OS | Windows 10/11 x64 |
| Unity Editor | **Unity 6000.3.22f1** |
| Client 언어 | C# |
| 음성 | Unity Vivox `16.11.0` |
| C++ IDE/빌드 | Visual Studio/Build Tools의 MSBuild, MSVC **v145**, Windows SDK 10 |
| C++ 표준 | C++20, Release x64 |
| C++ 패키지 | vcpkg manifest, `x64-windows`, `spdlog` |
| AI 런타임 | Python 3.10 이상 |
| AI Python 패키지 | Pillow, NumPy, ONNX Runtime |
| 형상 관리 | Git, Git LFS |

Unity Hub에서 `6000.3.22f1`을 설치합니다. Windows용 IL2CPP 빌드가 필요할 때만 해당
Build Support 모듈을 추가하면 되며, 현재 Standalone 설정은 기본 Mono 백엔드를 사용합니다. 서버를 빌드할
PC에는 Visual Studio Installer에서 **Desktop development with C++**, MSVC v145 및
Windows 10 SDK를 설치합니다. 프로젝트가 요구하는 도구 집합과 다른 버전으로 자동
retarget하지 않는 것을 권장합니다.

### 1.2 주요 Unity 패키지

필수 패키지는 `Client/Packages/manifest.json`에서 Unity가 자동 복원합니다. 주요 항목은
다음과 같습니다.

- AI Inference `2.6.1`
- AI Navigation `2.0.14`
- Input System `1.20.0`
- URP/Shader Graph `17.3.0`
- Unity Authentication `2.0.0`, Vivox `16.11.0`
- uGUI `2.0.0`, Timeline `1.8.12`, Visual Scripting `1.9.12`
- Git 패키지: `com.coplaydev.unity-mcp` (빌드 실행에 필수인 런타임 서비스는 아님)

최초 열기 시 Unity Registry와 GitHub에 접근할 수 있어야 합니다.

## 2. 저장소 clone 및 에셋 복원

```powershell
git lfs install
git clone https://github.com/yollo4179/Ssketch-Specialize-Domoin-ssafy-.git
Set-Location Ssketch-Specialize-Domoin-ssafy-
git lfs pull
```

위 명령은 GitHub 공개용 저장소를 사용합니다. 팀 GitLab 저장소와 기존 CI/CD 설정은
별도로 유지하며, GitHub에 clone하는 것만으로 GitLab Runner가 구성되지는 않습니다. `git lfs pull`을 생략하면 모델·텍스처가 LFS 포인터 상태로 남아 Unity에서
깨지거나 분홍색으로 보일 수 있습니다.

`Library/`, `Temp/`, `Logs/`, `UserSettings/`는 생성물이며 복사하지 않아도 됩니다.

## 3. 네트워크와 방화벽

| 용도 | 프로토콜 | 기본 포트 | 필수 여부 |
|---|---|---:|---|
| 게임 이벤트·방·채팅 | TCP | `10000` | 필수 |
| 이동·호스트 권위 스냅샷 | UDP | `10001` | 필수 |
| AI 그림 판정 HTTP | TCP | `8765` | AI 평가 사용 시 |
| Vivox 음성 | 외부 HTTPS/음성 트래픽 | Vivox 관리형 | 음성 사용 시 |

원격 접속에서는 서버 PC의 Windows Defender 방화벽과 AWS EC2 보안 그룹(배포 시)에
TCP `10000`, UDP `10001`을 허용합니다. AI를 원격 호출할 때만 TCP `8765`를 허용하고,
가능하면 시연자 IP로 인바운드 대상을 제한합니다.

## 4. C++ 게임 서버

### 4.1 vcpkg 준비

vcpkg를 설치하고 `VCPKG_ROOT`가 `vcpkg.exe`가 있는 폴더를 가리키게 합니다.

```powershell
$env:VCPKG_ROOT = "C:\path\to\vcpkg"
& "$env:VCPKG_ROOT\vcpkg.exe" install `
  --x-manifest-root=".\Server" `
  --triplet=x64-windows
```

vcpkg manifest에는 `spdlog` 하나가 선언되어 있으며 MSBuild 통합은
`Server/Directory.Build.props`와 `Server/Directory.Build.targets`가 담당합니다.

### 4.2 빌드

CI와 동일한 스크립트를 저장소 루트에서 실행합니다.

```powershell
$env:CI_PROJECT_DIR = (Get-Location).Path
$env:SERVER_DIR = "Server"
$env:SERVER_SOLUTION = "Server.slnx"
$env:SERVER_BUILD_CONFIG = "Release"
$env:SERVER_BUILD_PLATFORM = "x64"
$env:SERVER_PUBLISH_DIR = "Binary/Release"
$env:SERVER_ARCHIVE = "artifacts/server.zip"
$env:VCPKG_TARGET_TRIPLET = "x64-windows"

.\.gitlab\ci\build-server.ps1
```

산출물은 다음과 같습니다.

```text
Server/Binary/Release/Server.exe
artifacts/server.zip
```

또는 Visual Studio에서 `Server/Server.slnx`를 열고 `Release | x64`로 빌드합니다.

### 4.3 서버 환경 변수

게임 자체는 환경 변수 없이 실행할 수 있습니다. Vivox 토큰 발급을 사용할 때만 서버
프로세스에 아래 값을 전달합니다.

| 변수 | 필수 조건 | 설명 |
|---|---|---|
| `APP_ENV` | 선택 | 예: `production` |
| `VIVOX_ISSUER` | 음성 사용 시 | Vivox 애플리케이션 issuer |
| `VIVOX_REALM` | 음성 사용 시 | Vivox realm |
| `VIVOX_SIGNING_KEY` | 음성 사용 시 | **서버 전용 비밀키** |
| `VIVOX_TOKEN_TTL_SEC` | 선택 | 토큰 유효시간, 예시 `90`초 |

템플릿은 저장소 루트의 `.env.server.example`입니다. 단, `Server.exe`는 `.env` 파일을
자동으로 읽지 않으므로 현재 PowerShell 세션이나 Windows 서비스 환경 변수로 설정해야
합니다.

```powershell
$env:VIVOX_ISSUER = "<Vivox issuer>"
$env:VIVOX_REALM = "<Vivox realm>"
$env:VIVOX_SIGNING_KEY = "<서버 전용 signing key>"
$env:VIVOX_TOKEN_TTL_SEC = "90"
```

### 4.4 실행과 확인

```powershell
Set-Location .\Server\Binary\Release
.\Server.exe
```

콘솔에 `server_started`, `tcp_port=10000`, `udp_port=10001`이 출력되면 준비가 끝난
것입니다. 로그는 실행 작업 디렉터리 아래 `Utils/logs/`에 기록됩니다.

현재 멀티플레이 페이즈 시간의 권위는
`Server/Server/Model/Room/Services/GameLoop/GameLoopService.h`입니다.
현재 코드값은 낮(그리기) 30초, 밤 90초, 아침 평가 30초, 결과 30초이며 변경 후에는
반드시 서버를 다시 빌드해야 합니다. 클라이언트의 `PhaseConfig.asset` 수정만으로는
멀티플레이 시간이 바뀌지 않습니다.

## 5. AI 그림 판정 프록시(선택)

AI 평가는 없어도 게임이 진행되며, 이 경우 사람들의 평가 점수만 사용합니다. AI 평가를
켜면 클라이언트가 GMS에 직접 접근하지 않고 `AiService/server.py`를 호출합니다.

### 5.1 외부 서비스와 계정

| 서비스 | 용도 | 필요한 정보 | 관리 위치 |
|---|---|---|---|
| SSAFY GMS | OpenAI 호환 Vision API를 통한 그림 평가 | GMS Key와 사용 가능한 크레딧 | GMS 포털에서 발급; 서버 환경 변수로만 저장 |
| Unity Vivox | 방 단위 음성 채팅 | Vivox app의 Server, Domain, Issuer, 서버 Signing Key | Unity Dashboard/Vivox 콘솔 |
| GitLab | clone, LFS, CI/CD | 저장소 권한; 배포 시 Runner와 CI/CD Variables | GitLab 프로젝트 설정 |
| AWS EC2(현재 배포 방식) | 게임/AI Windows 서비스 호스팅 | Windows 인스턴스, 보안 그룹, 배포 Runner | AWS/GitLab 운영 계정 |

소셜 로그인, 포톤, Firebase, 별도 WAS, 관계형/NoSQL DB는 사용하지 않습니다.

### 5.2 로컬 설정

```powershell
Copy-Item .\AiService\.env.example .\AiService\.env
```

`AiService/.env`에서 필요한 값을 설정합니다.

```dotenv
# 둘 중 하나만 사용. 파일 방식 권장
GMS_KEY_FILE=C:\secure\gms-key.txt
# GMS_KEY=<발급 키>

AI_HOST=127.0.0.1
AI_PORT=8765
AI_MODEL=gpt-4.1-nano
AI_TIMEOUT_SEC=6
AI_BUDGET_SEC=12
AI_MOCK=0
AI_CLIENT_TOKEN=
AI_RATE_PER_MIN=0
AI_REQUIRE_PERSONA=0
AI_QUICKDRAW=1
```

키 없이 UI와 네트워크만 확인할 때는 `AI_MOCK=1`로 설정합니다. `.env`, GMS Key,
Vivox Signing Key는 절대 commit하지 않습니다.

### 5.3 설치·실행·상태 확인

```powershell
python -m pip install pillow numpy onnxruntime
python .\AiService\server.py
```

다른 PowerShell 창에서 확인합니다.

```powershell
Invoke-RestMethod http://127.0.0.1:8765/healthz
```

`hasKey`, `mock`, `quickdraw`, `model`을 확인합니다. 평가 API는 `POST /evaluate`이고,
`AI_CLIENT_TOKEN`을 설정했다면 클라이언트도 같은 값을 `X-SSketch-Token` 헤더로 보내야
합니다. 게임 빌드에 포함되는 토큰은 강한 비밀이 아니므로 포트 공개 범위를 함께 제한합니다.

## 6. Unity 클라이언트

### 6.1 프로젝트 열기

1. Unity Hub에서 **Add project from disk**를 선택합니다.
2. 저장소의 `Client` 폴더를 지정합니다.
3. 반드시 Unity `6000.3.22f1`로 엽니다.
4. 패키지 복원과 스크립트 컴파일이 끝날 때까지 기다립니다.
5. Console에 compile error가 없는지 확인합니다.

### 6.2 서버·Vivox 설정 파일

`Client/Assets/Game/App/Config/ProjectConfig.asset`을 Inspector에서 편집합니다.

| 필드 | clean clone 기본값 | 로컬 시연 | 원격 시연 |
|---|---:|---|---|
| Server Host | `127.0.0.1` | 그대로 사용 | 서버 공인/사설 IP 또는 도메인 |
| TCP Server Port | `10000` | 그대로 사용 | 서버와 일치 |
| UDP Server Port | `10001` | 그대로 사용 | 서버와 일치 |
| Connect Timeout | `5`초 | 그대로 사용 | 필요하면 증가 |
| Vivox Server/Domain/Issuer | 저장소에 공개 설정 포함 | 같은 Vivox 앱 값 사용 | 같은 Vivox 앱 값 사용 |

Vivox의 **Signing Key는 클라이언트 에셋에 넣지 않습니다.** 서버의 환경 변수에만 둡니다.

AI 설정 에셋은 저장소에 없어도 동작합니다. 방 생성 화면의 `인공지능 평가자`를 켜면
기본적으로 게임 서버와 같은 호스트의 TCP `8765`를 사용합니다. 별도 프록시 주소가 필요한
개발 환경에서는 `ArtworkEvaluationConfig` 에셋을 만들어 Base URL과 Client Token을
설정합니다.

### 6.3 Editor 실행

시작 씬은 다음과 같습니다.

```text
Client/Assets/Game/App/Scenes/StartScene.unity
```

빌드 씬은 아래 순서로 등록되어 있습니다.

```text
StartScene → LoadingScene → LobbyScene → WaitingRoomScene → InGameScene → EndingScene
```

StartScene을 열고 Play를 누릅니다. 동시 접속은 Windows 빌드 여러 개를 실행하거나 Editor
한 개와 Windows 빌드를 조합하는 방식을 권장합니다.

### 6.4 Windows 빌드

1. `File > Build Profiles`를 엽니다.
2. Windows 플랫폼, `Intel 64-bit`를 선택합니다.
3. 다음 여섯 씬이 위 순서대로 활성화되어 있는지 확인합니다.
4. 빈 출력 폴더를 골라 `Build`합니다.

```text
Assets/Game/App/Scenes/StartScene.unity
Assets/Game/App/Scenes/LoadingScene.unity
Assets/Game/App/Scenes/LobbyScene.unity
Assets/Game/App/Scenes/WaitingRoomScene.unity
Assets/Game/App/Scenes/InGameScene.unity
Assets/Game/App/Scenes/EndingScene.unity
```

## 7. CI/CD 배포

GitLab 파이프라인은 서버 관련 변경에 대해 `Release | x64` 빌드 후
`artifacts/server.zip`을 만들고, 기본 브랜치에서는 WinSW Windows 서비스로 배포합니다.
서비스 기본 이름은 `ssketch-service`, AI 서비스 이름은 `ssketch-ai`입니다.

### 7.1 Runner 선행 조건

- Windows GitLab Runner: `custom` 태그(빌드), `deployer` 태그(배포)
- Visual Studio Build Tools, MSVC v145, Windows SDK, vcpkg
- 배포 Runner의 관리자/Windows 서비스 관리 권한
- 고정 버전 WinSW x64 실행 파일
- AI 배포용 Python 3.10+를 모든 사용자용으로 설치하고 PATH 등록

### 7.2 GitLab CI/CD Variables

| 변수 | 대상 | 설명 |
|---|---|---|
| `DEPLOY_PATH` | 공통 | 게임 서버 압축 해제 경로 |
| `WINSW_EXECUTABLE_PATH` | 공통 | WinSW x64 실행 파일 절대 경로 |
| `VIVOX_ISSUER` | 게임 서버 | Vivox issuer |
| `VIVOX_REALM` | 게임 서버 | Vivox realm |
| `VIVOX_SIGNING_KEY` | 게임 서버 | Masked/Protected 비밀키 |
| `VIVOX_TOKEN_TTL_SEC` | 게임 서버 | 토큰 TTL |
| `GMS_KEY` | AI | Masked/Protected GMS Key |
| `AI_CLIENT_TOKEN` | AI | 클라이언트 요청 토큰 |
| `AI_DEPLOY_PATH` | AI, 선택 | 미설정 시 게임 서버 폴더 옆 `SSketchAi` |

비밀값은 GitLab의 Masked/Protected 변수로 저장합니다. 게임 서버 서비스에 전달할 변수 매핑은
`.gitlab/ci/.env.deploy`에 변수명만 작성하며 실제 값은 넣지 않습니다. 템플릿은
`.gitlab/ci/.env.deploy.example`입니다.

## 8. DB 접속 정보·주요 프로퍼티 파일

이 프로젝트는 DB를 사용하지 않습니다. 서버의 방, 세션, 플레이어, 매치, 그림, 평가 상태는
프로세스 메모리에서 관리되며 서버 재시작 시 초기화됩니다. DB 계정·접속 문자열·마이그레이션·
ERD·덤프 파일이 없는 것이 정상입니다. 상세 설명은 `exec/database/README.md`에 있습니다.

운영·포팅 시 확인할 주요 설정 파일은 다음과 같습니다.

| 파일 | 역할 | 비밀값 포함 여부 |
|---|---|---|
| `.env.server.example` | Vivox 서버 변수 예시 | 실제 비밀 없음 |
| `.gitlab/ci/variables.yml` | 비밀이 아닌 CI 기본값 | 없음 |
| `.gitlab/ci/.env.deploy.example` | GitLab 변수→서비스 변수 매핑 예시 | 없음 |
| `AiService/.env.example` | AI 프록시 환경 변수 예시 | 실제 키 없음 |
| `Client/Assets/Game/App/Config/ProjectConfig.asset` | 게임 서버 주소·포트, 공개 Vivox 설정 | Signing Key 없음 |
| `Client/Packages/manifest.json` | Unity 패키지/버전 | 없음 |
| `Client/ProjectSettings/EditorBuildSettings.asset` | 빌드 씬과 순서 | 없음 |
| `Server/vcpkg.json` | C++ 의존성 | 없음 |
| `Server/Server/Model/Room/Services/GameLoop/GameLoopService.h` | 멀티플레이 페이즈 시간 | 없음 |

## 9. 시연 시나리오

### 9.1 사전 준비

1. 서버를 실행하고 `server_started` 로그를 확인합니다.
2. AI 평가를 보여 줄 경우 AI 프록시를 실행하고 `/healthz`가 정상인지 확인합니다.
3. 같은 서버 Host/TCP/UDP 설정의 클라이언트 2~4개를 실행합니다.
4. 각 클라이언트에서 서로 다른 닉네임을 생성합니다.
5. 전체 시연을 짧게 하려면 방 생성에서 **1라운드**를 선택합니다. 현재 서버 페이즈 코드값
   기준 한 라운드는 전환 시간을 제외하고 약 180초입니다.

### 9.2 방 생성과 참가

| 순서 | 화면/실행 | 상세 동작과 확인점 |
|---:|---|---|
| 1 | 시작 화면 | 호스트가 `닉네임 생성`을 눌러 닉네임을 입력·확정합니다. 참가자도 각각 설정합니다. |
| 2 | 시작 화면 | 호스트가 `방 생성`을 클릭합니다. |
| 3 | 방 만들기 | 방 이름, `1/3/5라운드`, AI 평가자 `끄기/켜기`, `공개/비공개`를 선택합니다. 비공개면 비밀번호를 입력합니다. 정원은 4명 고정입니다. |
| 4 | 방 만들기 | `방 만들기`를 누르고 WaitingRoom으로 이동했는지 확인합니다. |
| 5 | 대기실 | 화면의 6자리 `방 코드`를 참가자에게 전달합니다. |
| 6 | 시작 화면 | 참가자는 `방 참가`에서 방 목록의 **행 전체를 클릭**하거나 방 코드로 참가합니다. 빠른 확인은 `랜덤 참가`도 가능합니다. |
| 7 | 대기실 | `Tab`으로 참가자 목록을 열어 닉네임, 방장, 준비 상태, 캐릭터를 확인합니다. 텍스트/음성 채팅도 확인합니다. |
| 8 | 대기실 월드 | 게스트는 Ready Pad에서 `E`로 준비하고, 모두 준비되면 방장이 Start Pad에서 `E`로 시작합니다. |

### 9.3 본 게임

1. **낮(그리기, 현재 30초)**
   - 공통 주제를 확인하고 각자 자신의 집/이젤로 이동합니다.
   - 이젤 앞에서 `F`로 그리기 모드에 들어가 캔버스에 그립니다.
   - 그리기 중 마우스 왼쪽 버튼으로 붓질하고 `1`~`8`로 색을 선택하며 `B`로 붓,
     `X`로 지우개를 전환합니다. UI의 굵기·Undo도 보여 줍니다.
   - 완료 상태를 확인하고 페이즈 전환 시 모든 클라이언트의 타이머·하늘이 함께 바뀌는지
     확인합니다.

2. **밤(방해·방어·그림 탈취, 현재 90초)**
   - 맵의 무기/아이템을 집어 다른 플레이어를 방해합니다.
   - `E`로 집기·상호작용, 마우스 왼쪽으로 공격/사용, 마우스 오른쪽으로 조준합니다.
   - 그림 앞에서 `F`로 보강하고, 그림을 집어 이동/탈취한 뒤 화판에 배치합니다.
   - 호스트 권위 이동과 아이템 효과가 다른 클라이언트에도 동일하게 보이는지 확인합니다.

3. **아침(익명 상호 평가, 현재 입력 30초 + 결과 30초)**
   - 마을 중앙 전시장에 참가자 그림이 익명으로 전시되는지 확인합니다.
   - 각 그림을 0~5점으로 평가하고 제출합니다.
   - AI 평가자를 켠 방이면 호스트가 AI 프록시에 그림을 보내며, 실패해도 사람 평균만으로
     정상 진행됩니다.
   - 평가 결과, 그림 소유권/점수 반영, 다음 라운드 전환을 확인합니다.

4. **종료**
   - 마지막 라운드 뒤 우승자·우승작과 최종 순위를 확인합니다.
   - `대기방으로` 또는 `메인화면으로`를 눌러 정상 이동하는지 확인합니다.

### 9.4 기본 조작 요약

| 입력 | 동작 |
|---|---|
| `W/A/S/D` | 이동 |
| `Left Shift` | 달리기 |
| `Space` | 점프 |
| 마우스 | 카메라/그리기 |
| `E` | 상호작용·집기 |
| `F` | 그리기·보강 |
| `Q` / `R` | 들 수 있는 물체 밀기/던지기 |
| 마우스 왼쪽 | 공격·아이템 사용·붓질 |
| 마우스 오른쪽 | 조준 |
| `1` / `2` | 맨손/보유 아이템 전환(그리기 중에는 색 선택) |
| `T` | 채팅 |
| `Tab` | 플레이어 목록 |
| `V` | 시점 전환 |
| `Esc` | 현재 창 닫기/메뉴 |

게임 내 설정의 `조작` 탭에서 실제 바인딩을 확인하거나 변경할 수 있습니다. QTE가 표시되면
화면에 나온 키를 순서대로 입력합니다.

## 10. 최종 점검 및 문제 해결

### 포팅 완료 체크리스트

- [ ] `git lfs pull` 완료
- [ ] Unity `6000.3.22f1`로 패키지 복원 및 compile error 없음
- [ ] `Release | x64` 서버 빌드 성공
- [ ] TCP `10000`, UDP `10001` 인바운드 허용
- [ ] 클라이언트 Host/TCP/UDP 값이 실제 서버와 일치
- [ ] 2개 이상 클라이언트의 방 생성·참가·준비·시작 성공
- [ ] 낮/밤/아침/결과/Ending 전환 확인
- [ ] Vivox 사용 시 서버 환경 변수 4종과 클라이언트 공개 설정 일치
- [ ] AI 사용 시 `/healthz` 정상, GMS 크레딧 및 `AI_CLIENT_TOKEN` 일치
- [ ] 저장소·문서·로그에 실제 비밀키가 남지 않음

### 자주 발생하는 문제

| 증상 | 확인 사항 |
|---|---|
| `spdlog`를 찾지 못함 | `VCPKG_ROOT`, `vcpkg install --x-manifest-root=.\Server --triplet=x64-windows`, MSBuild 통합 확인 |
| `v145` 도구 집합 없음 | Visual Studio Installer에서 해당 MSVC 도구와 Windows SDK 설치 |
| TCP 접속 실패 | `Server.exe` 실행, Host와 TCP `10000`, Windows/EC2 방화벽 확인 |
| 캐릭터 멈춤/순간 이동 | UDP `10001` 양방향 허용 및 클라이언트 UDP 설정 확인 |
| Vivox 연결 실패 | Server/Domain/Issuer가 같은 앱인지, 서버에 Signing Key가 있는지 확인 |
| AI `503` | `GMS_KEY`/`GMS_KEY_FILE`, GMS 크레딧, 모델의 이미지 입력 지원 여부 확인; 임시로 `AI_MOCK=1` |
| AI `401` | AI 서버와 클라이언트의 `AI_CLIENT_TOKEN` 일치 확인 |
| Unity 에셋 깨짐/분홍색 | `git lfs pull`, URP 복원, 올바른 Unity 버전 확인 |
| 멀티플레이 페이즈 시간이 안 바뀜 | `GameLoopService.h`를 수정하고 C++ 서버를 재빌드했는지 확인 |


## 11. 새 환경 검증 범위

이 문서는 프로젝트 설정과 기존 실행 절차를 기준으로 한다. 새 PC의 Unity 빌드, C++ 서버 빌드, 2~4인 실제 접속과 Vivox·AI 외부 서비스 연동은 해당 환경에서 각각 확인해야 한다. 자동 분석 도구의 테스트 통과와 실제 멀티플레이 검증을 구분한다.
