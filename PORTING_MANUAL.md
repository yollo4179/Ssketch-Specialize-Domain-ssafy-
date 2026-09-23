# SSketch 포팅 매뉴얼

이 문서는 새 Windows 환경에서 SSketch의 C++ 서버, 선택적 AI 서비스, Unity 클라이언트를
설정하고 실행하는 절차를 설명합니다.

## 1. 실행 구성

로컬 개발 환경은 다음 순서로 실행합니다.

1. C++ 게임 서버 실행
2. AI 그림 판정이 필요하면 `AiService` 실행
3. Unity Editor 또는 Windows 클라이언트 실행
4. 여러 클라이언트에서 방을 생성하거나 코드로 참가

기본 게임은 AI 서비스 없이 실행할 수 있습니다. 이 경우 플레이어가 제출한 평가 점수만
사용합니다.

## 2. 시스템 요구 사항

| 항목 | 요구 사항 |
|---|---|
| 운영체제 | Windows x64 |
| Git | Git 및 Git LFS |
| Unity | Unity `6000.3.22f1` |
| C++ | C++20을 지원하고 `v145` 플랫폼 도구 집합이 설치된 Visual Studio 또는 Build Tools |
| Visual Studio 워크로드 | Desktop development with C++, MSBuild, Windows SDK |
| 패키지 관리자 | vcpkg |
| Python | Python 3, AI 서비스 사용 시 필요 |

Unity 패키지를 처음 복원할 때 Unity Registry 및 GitHub에 접근할 수 있어야 합니다.

## 3. 저장소 받기

```powershell
git lfs install
git clone https://lab.ssafy.com/s15-metaverse-game-sub1/S15P21D204.git
Set-Location S15P21D204
git lfs pull
```

저장소 접근 권한이 없는 환경에서는 팀이 제공한 압축 파일을 사용하되, Git LFS 포인터가
아닌 실제 바이너리 에셋이 포함되었는지 확인합니다.

## 4. 네트워크와 포트

| 용도 | 프로토콜 | 기본값 |
|---|---|---:|
| 게임 이벤트·요청 | TCP | `10000` |
| 입력·월드 스냅샷 | UDP | `10001` |
| AI 그림 판정 | HTTP | `8765` |

다른 PC에서 서버에 접속한다면 서버 방화벽에서 TCP `10000`과 UDP `10001`의 인바운드를
허용해야 합니다. AI 서비스를 다른 PC에 공개할 때만 TCP `8765`도 허용합니다. 운영 환경에서
AI 포트를 인터넷에 직접 노출하지 마십시오.

## 5. C++ 서버

### 5.1 vcpkg 준비

서버는 vcpkg manifest의 `spdlog`를 사용합니다. vcpkg 설치 경로를 `VCPKG_ROOT`로
등록하고 의존성을 복원합니다.

```powershell
$env:VCPKG_ROOT = "C:\path\to\vcpkg"
& "$env:VCPKG_ROOT\vcpkg.exe" install `
  --x-manifest-root=".\Server" `
  --triplet=x64-windows
```

영구 등록이 필요하면 Windows 사용자 환경 변수에 `VCPKG_ROOT`를 추가합니다. 경로에는
`vcpkg.exe`와 `scripts/buildsystems/msbuild/`가 모두 있어야 합니다.

### 5.2 서버 빌드

저장소의 CI 빌드 스크립트를 로컬에서도 같은 설정으로 실행할 수 있습니다.

```powershell
$env:CI_PROJECT_DIR = (Get-Location).Path
$env:SERVER_DIR = "Server"
$env:SERVER_SOLUTION = "Server.slnx"
$env:SERVER_BUILD_CONFIG = "Release"
$env:SERVER_BUILD_PLATFORM = "x64"
$env:SERVER_PUBLISH_DIR = "Binary/Release"
$env:SERVER_ARCHIVE = "artifacts/server.zip"

.\.gitlab\ci\build-server.ps1
```

빌드가 완료되면 다음 결과물이 생성됩니다.

```text
Server/Binary/Release/Server.exe
artifacts/server.zip
```

Visual Studio에서 직접 빌드하려면 `Server/Server.slnx`를 열고 `Release | x64` 구성에서
`Server` 프로젝트를 빌드합니다. vcpkg의 MSBuild 통합이 적용되어 있어야 합니다.

### 5.3 Vivox 환경 변수

음성 채팅 토큰을 발급하려면 서버 프로세스에 다음 값을 전달해야 합니다.

| 변수 | 설명 |
|---|---|
| `VIVOX_ISSUER` | Vivox 애플리케이션 issuer |
| `VIVOX_REALM` | Vivox realm |
| `VIVOX_SIGNING_KEY` | 서버에서만 보관하는 서명 키 |
| `VIVOX_TOKEN_TTL_SEC` | 토큰 유효 시간, 기본 예시는 `90`초 |

개발용 PowerShell 세션에서는 다음처럼 설정합니다. 실제 값은 저장소나 문서에 기록하지
마십시오.

```powershell
$env:VIVOX_ISSUER = "<issuer>"
$env:VIVOX_REALM = "<realm>"
$env:VIVOX_SIGNING_KEY = "<server-only-secret>"
$env:VIVOX_TOKEN_TTL_SEC = "90"
```

값이 없더라도 게임 서버는 실행되지만 Vivox 토큰 발급 기능은 비활성화됩니다.
`.env.server.example`은 필요한 변수의 견본이며, 서버 실행 파일이 `.env` 파일을 자동으로
읽지는 않습니다.

### 5.4 서버 실행

서버는 현재 작업 디렉터리를 기준으로 로그 디렉터리를 만듭니다. 실행 파일이 있는 위치로
이동한 뒤 실행하는 것을 권장합니다.

```powershell
Set-Location .\Server\Binary\Release
.\Server.exe
```

콘솔에 `server_started`와 `tcp_port=10000 udp_port=10001`이 출력되면 접속 준비가 끝난
것입니다. 실행 로그는 작업 디렉터리 아래 `Utils/logs/`에 기록됩니다.

## 6. AI 그림 판정 서비스 — 선택 사항

`AiService`는 외부 비전 모델의 키를 Unity 빌드와 분리하는 HTTP 프록시입니다. Python
표준 라이브러리만 사용하므로 별도 패키지 설치가 필요하지 않습니다.

### 6.1 설정 파일 만들기

```powershell
Copy-Item .\AiService\.env.example .\AiService\.env
```

외부 호출을 사용하려면 `AiService/.env`에 다음 중 하나를 설정합니다.

```dotenv
GMS_KEY=발급받은-키
```

또는 키가 저장소 밖의 파일에 있다면 다음 방식을 권장합니다.

```dotenv
GMS_KEY_FILE=C:\secure\gms-key.txt
```

외부 API를 호출하지 않고 연결만 확인하려면 다음 값을 사용합니다.

```dotenv
AI_MOCK=1
```

`.env`와 키 파일은 커밋하지 마십시오.

### 6.2 실행 및 상태 확인

```powershell
python .\AiService\server.py
```

다른 PowerShell 창에서 상태를 확인합니다.

```powershell
Invoke-RestMethod http://127.0.0.1:8765/healthz
```

기본 바인딩은 `127.0.0.1:8765`입니다. 다른 PC의 클라이언트가 접근해야 할 때는
`AI_HOST=0.0.0.0`으로 변경하고 신뢰할 수 있는 내부 네트워크에서만 포트를 엽니다.

AI 판정 설정 에셋은 기본 저장소에 포함되지 않으며 기능도 기본 비활성입니다. 프록시 자체는
`Client/Assets/Game/Tools/Runtime/ArtworkEvaluationProbe.cs`를 사용하는 개발용 Probe에서
시험할 수 있습니다. Project 창의 `Create > Game > AI > Artwork Evaluation Config`로 설정
에셋을 만든 뒤 Probe의 Config 필드에 연결하고 프록시 주소와 활성화 여부를 지정합니다.

## 7. Unity 클라이언트

### 7.1 프로젝트 열기

1. Unity Hub에 Unity `6000.3.22f1`을 설치합니다.
2. Unity Hub에서 저장소의 `Client/` 폴더를 프로젝트로 추가합니다.
3. 프로젝트를 열고 패키지 복원과 스크립트 컴파일이 끝날 때까지 기다립니다.
4. Console에 컴파일 오류가 없는지 확인합니다.

Unity 버전을 임의로 업그레이드하면 패키지와 직렬화된 에셋이 함께 변경될 수 있으므로,
포팅 검증에는 반드시 지정 버전을 사용합니다.

### 7.2 서버 접속 정보

다음 에셋을 Inspector에서 엽니다.

```text
Client/Assets/Game/App/Config/ProjectConfig.asset
```

로컬 실행의 기본값은 다음과 같습니다.

| 필드 | 값 |
|---|---|
| Server Host | `127.0.0.1` |
| TCP Server Port | `10000` |
| UDP Server Port | `10001` |

서버가 다른 PC에 있다면 `Server Host`를 해당 서버의 사설 IP 또는 도메인으로 변경합니다.
클라이언트와 서버의 TCP·UDP 포트는 반드시 일치해야 합니다.

### 7.3 Editor에서 실행

제품 진입 씬을 열고 Play Mode를 시작합니다.

```text
Client/Assets/Game/App/Scenes/StartScene.unity
```

기본 씬 흐름은 다음과 같습니다.

```text
Start → Loading → Lobby → WaitingRoom → InGame → Ending
```

### 7.4 Windows 빌드

1. Unity 메뉴에서 `File > Build Profiles`를 엽니다.
2. Windows 플랫폼을 선택합니다.
3. Architecture를 `Intel 64-bit`로 설정합니다.
4. 등록된 씬이 아래 순서로 활성화되어 있는지 확인합니다.
5. 원하는 빈 출력 디렉터리를 선택해 빌드합니다.

```text
Assets/Game/App/Scenes/StartScene.unity
Assets/Game/App/Scenes/LoadingScene.unity
Assets/Game/App/Scenes/LobbyScene.unity
Assets/Game/App/Scenes/WaitingRoomScene.unity
Assets/Game/App/Scenes/InGameScene.unity
Assets/Game/App/Scenes/EndingScene.unity
```

다중 접속 시험은 서버를 한 번 실행한 상태에서 Windows 빌드 여러 개를 실행하거나,
Editor 한 개와 Windows 빌드를 함께 실행해 진행할 수 있습니다. 각 클라이언트는 서로 다른
닉네임을 사용해야 구분하기 쉽습니다.

## 8. 로컬 실행 점검

아래 순서로 최소 동작을 확인합니다.

1. 서버 콘솔에 `server_started`가 출력되는지 확인합니다.
2. 첫 번째 클라이언트에서 닉네임을 만들고 방을 생성합니다.
3. 두 번째 클라이언트에서 방 목록 또는 6자리 코드로 참가합니다.
4. 대기방에서 준비 상태, 채팅과 스킨 변경이 동기화되는지 확인합니다.
5. 게임 시작 후 양쪽에서 이동이 보이고 UDP 관련 거부 로그가 없는지 확인합니다.
6. 낮에 그린 스트로크가 다른 클라이언트에 보이는지 확인합니다.
7. 밤의 아이템·그림 운반 상태와 아침 평가 결과가 일치하는지 확인합니다.
8. Vivox를 설정했다면 같은 음성 채널에 참가하는지 확인합니다.

## 9. CI/CD 배포

GitLab 파이프라인은 서버 관련 파일이 변경된 경우 다음 작업을 수행합니다.

1. `Server.slnx`를 `Release | x64`로 빌드
2. `Server/Binary/Release`를 `artifacts/server.zip`으로 압축
3. 기본 브랜치에서 WinSW Windows 서비스로 배포

배포 Runner에는 Visual Studio Build Tools, vcpkg, WinSW와 Windows 서비스 관리 권한이
필요합니다. 운영 값은 GitLab의 Protected CI/CD Variable로 등록하며 저장소에 커밋하지
않습니다.

| 필수 변수 | 용도 |
|---|---|
| `DEPLOY_PATH` | 서버 압축을 해제할 Windows 절대 경로 |
| `WINSW_EXECUTABLE_PATH` | 고정 버전 WinSW x64 실행 파일 경로 |
| `VIVOX_ISSUER` | 배포 서버의 Vivox issuer |
| `VIVOX_REALM` | 배포 서버의 Vivox realm |
| `VIVOX_SIGNING_KEY` | 배포 서버의 Vivox 서명 키 |
| `VIVOX_TOKEN_TTL_SEC` | Vivox 토큰 유효 시간 |

기본 Windows 서비스 이름은 `ssketch-service`입니다. 배포 스크립트는 서비스를 중지하고
아티팩트를 덮어쓴 뒤 환경 변수를 등록하고 서비스를 다시 시작합니다.

## 10. 문제 해결

### `spdlog`를 찾지 못함

- `VCPKG_ROOT`가 현재 PowerShell과 빌드 계정에 설정되어 있는지 확인합니다.
- `vcpkg install --x-manifest-root=.\Server --triplet=x64-windows`를 다시 실행합니다.
- `VCPKG_ROOT/scripts/buildsystems/msbuild/vcpkg.props`와 `vcpkg.targets`가 존재하는지
  확인합니다.

### `v145` 플랫폼 도구 집합을 찾지 못함

Visual Studio Installer에서 프로젝트가 요구하는 MSVC v145 도구 집합과 Windows SDK를
설치합니다. 다른 도구 집합으로 프로젝트 파일을 일괄 변경하면 팀 환경 및 CI와 달라지므로
먼저 동일한 도구를 설치하는 것이 안전합니다.

### 클라이언트가 서버에 접속하지 못함

- 서버 프로세스가 실행 중인지 확인합니다.
- `ProjectConfig.asset`의 주소와 TCP `10000` 포트를 확인합니다.
- 다른 PC 접속이라면 `127.0.0.1` 대신 서버 주소를 사용합니다.
- Windows 방화벽과 공유기·클라우드 보안 그룹의 TCP 규칙을 확인합니다.

### 캐릭터가 움직이지 않거나 순간 이동함

- UDP `10001`이 양방향으로 허용되어 있는지 확인합니다.
- 클라이언트의 UDP 포트가 `10001`인지 확인합니다.
- 서버의 `Utils/logs/host-authority.log`에서 endpoint binding 거부 또는 snapshot stall을
  확인합니다.

### 음성 채팅이 연결되지 않음

- 서버에 네 Vivox 환경 변수가 모두 전달됐는지 확인합니다.
- 클라이언트 `ProjectConfig.asset`의 Vivox Server, Domain, Issuer가 같은 애플리케이션을
  가리키는지 확인합니다.
- 서명 키는 클라이언트가 아니라 서버에만 두어야 합니다.

### AI 서비스가 `503`을 반환함

- `AiService/.env`에 `GMS_KEY` 또는 유효한 `GMS_KEY_FILE`이 있는지 확인합니다.
- 키 없이 시험하려면 `AI_MOCK=1`로 변경한 뒤 서비스를 다시 시작합니다.
- `/healthz` 응답에서 mock과 key 보유 상태를 확인합니다.

### Unity에서 에셋이 깨지거나 분홍색으로 보임

- `git lfs pull`을 실행하고 LFS 포인터 파일이 실제 바이너리로 내려왔는지 확인합니다.
- Unity `6000.3.22f1`과 URP 패키지 복원이 완료됐는지 확인합니다.
- 유료 원본 팩 전체는 저장소에 없을 수 있습니다. 게임에서 실제 사용하는 반출본은
  `Client/Assets/ThirdPartyUsed/`를 기준으로 확인합니다.
