# WinSW 배포 사전 준비

배포 Job은 게임 서버를 WinSW로 설치하고 실행합니다. `DEPLOY_PATH`와 함께
GitLab CI/CD 변수 `WINSW_EXECUTABLE_PATH`를 필수로 등록해야 합니다. 이 값에는
Windows Runner에 고정 버전으로 설치한 WinSW x64 실행 파일의 절대 경로를
지정합니다(예: `C:\\Tools\\WinSW-x64.exe`).

Runner 실행 계정에는 Windows 서비스 생성, 삭제, 시작 및 중지 권한이 필요합니다.
`SERVER_EXECUTABLE`과 `WINDOWS_SERVICE_NAME`의 기본값은 `variables.yml`에서
관리합니다. 같은 이름의 기존 네이티브 서비스는 최초 배포 때 WinSW 서비스로
전환되며, 이후 배포에서는 WinSW 등록을 유지한 채 실행 파일과 XML 설정을
갱신합니다.

# Windows EC2 서버 CI/CD

이 파이프라인은 배포 대상 Windows 서버에서 동작하는 GitLab Runner로 C++ 서버를
빌드하고 배포합니다. MSBuild의 Release 빌드 결과물을 ZIP 아티팩트로 만든 뒤,
Runner가 로컬 배포 경로에 직접 압축 해제합니다. Docker나 OpenSSH는 필요하지
않습니다.

## 사전 준비

1. 배포 대상 Windows 서버에 `custom` 태그를 가진 GitLab Runner를 설치하고
   PowerShell Shell을 사용하도록 설정합니다.
2. Runner에 Visual Studio Build Tools와 C++ 워크로드를 설치합니다. 빌드 스크립트는
   `vswhere.exe`로 MSBuild를 찾아 솔루션을 복원하고 빌드합니다.
3. GitLab Runner 실행 계정에 `DEPLOY_PATH` 읽기·쓰기 권한을 부여합니다. Windows
   서비스를 생성, 삭제, 중지 및 시작할 수 있는 권한도 부여합니다.
4. WinSW x64 실행 파일을 Runner의 고정 경로에 배치합니다. 파이프라인이 예기치 않게
   변경되지 않도록 검증한 버전을 고정해서 사용하는 것을 권장합니다.

## GitLab CI/CD 변수

다음 변수는 GitLab의 **Settings > CI/CD > Variables**에서 등록합니다. 운영 배포에
사용되므로 Protected 변수로 지정하고 `production` 환경으로 범위를 제한하는 것을
권장합니다.

| 변수 | 타입 | 필수 여부 | 용도 |
| --- | --- | --- | --- |
| `DEPLOY_PATH` | Variable | 필수 | Runner가 접근할 수 있는 Windows 절대 배포 경로(예: `C:\\Apps\\Server`) |
| `WINSW_EXECUTABLE_PATH` | Variable | 필수 | Runner에 미리 배치한 WinSW x64 실행 파일의 Windows 절대 경로(예: `C:\\Tools\\WinSW-x64.exe`) |

나머지 설정은 `variables.yml`에서 관리합니다.

| 변수 | 현재 값 | 용도 |
| --- | --- | --- |
| `SERVER_DIR` | `Server` | 저장소 루트 기준 서버 소스 디렉터리 |
| `SERVER_SOLUTION` | `Server.slnx` | `SERVER_DIR` 기준 Visual Studio 솔루션 파일 |
| `SERVER_BUILD_CONFIG` | `Release` | MSBuild 구성 |
| `SERVER_BUILD_PLATFORM` | `x64` | MSBuild 플랫폼 |
| `SERVER_PUBLISH_DIR` | `Binary/Release` | `SERVER_DIR` 기준 ZIP에 포함할 빌드 결과 디렉터리 |
| `SERVER_ARCHIVE` | `artifacts/server.zip` | 프로젝트 작업 디렉터리 기준 생성할 ZIP 경로 |
| `SERVER_EXECUTABLE` | `Server.exe` | WinSW가 `DEPLOY_PATH`에서 실행할 서버 실행 파일 이름 |
| `WINDOWS_SERVICE_NAME` | `ssketch-service` | WinSW 실행 파일·XML 파일의 기본 이름이자 등록할 Windows 서비스 ID 및 표시 이름 |

경로나 솔루션 구성이 바뀌면 위 변수뿐 아니라 `.gitlab-ci.yml`의
`rules:changes`에 하드코딩된 `Server/**/*` 경로도 함께 수정해야 합니다.

## 빌드 흐름

1. `vswhere.exe`로 MSBuild를 찾습니다.
2. 지정한 솔루션을 `/restore`, `Release`, `x64` 설정으로 병렬 빌드합니다.
3. `SERVER_PUBLISH_DIR`의 파일을 `artifacts/server.zip`으로 압축합니다.
4. ZIP을 GitLab 아티팩트로 저장하며 보존 기간은 7일입니다.

현재 빌드 스크립트는 별도의 테스트 명령을 실행하지 않습니다.

## 배포 흐름

1. 빌드 Job의 ZIP 아티팩트를 내려받습니다.
2. `DEPLOY_PATH`가 없으면 생성합니다.
3. 같은 이름의 서비스가 실행 중이면 중지하고 최대 30초 동안 중지 상태를 기다립니다.
4. ZIP을 `DEPLOY_PATH`에 `-Force` 옵션으로 압축 해제합니다.
5. `WINSW_EXECUTABLE_PATH`의 WinSW 실행 파일을
   `DEPLOY_PATH\\<WINDOWS_SERVICE_NAME>.exe`로 복사하고 같은 기본 이름의 XML 설정을
   생성합니다. XML에는 자동 시작, 실패 시 재시작 및 로그 롤링 설정이 포함됩니다.
6. 기존 서비스가 WinSW 서비스가 아니면 기존 등록을 삭제하고 WinSW로 다시
   등록합니다. 이미 WinSW로 등록되어 있으면 현재 등록을 유지합니다.
7. WinSW로 서비스를 시작하고 최대 30초 동안 `Running` 상태가 되는지 확인합니다.

압축 해제는 기존 디렉터리에 덮어쓰는 방식입니다. 새 ZIP에 없는 기존 파일은
삭제되지 않습니다. 기존 서비스 등록을 WinSW로 전환한 이후 발생한 오류는 이전
네이티브 서비스 등록으로 자동 롤백되지 않습니다.

## Job 실행 조건

- `Server/**/*`, `.gitlab/ci/**/*` 또는 `.gitlab-ci.yml`에 변경 사항이 있을 때만 서버
  Job이 생성됩니다.
- Merge Request 파이프라인과 브랜치 파이프라인에서 빌드 Job을 실행합니다.
- 배포 Job은 기본 브랜치에서만 실행하며 빌드 아티팩트를 사용합니다.
- `resource_group: server-production`을 사용하므로 운영 배포는 한 번에 하나씩
  실행됩니다.
