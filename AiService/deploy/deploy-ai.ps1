$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

# AI 판정 프록시(AiService/server.py)를 게임 서버와 같은 Windows EC2 에 WinSW 서비스로
# 배포합니다. 게임 서버 배포(.gitlab/ci/deploy-server.ps1)와 같은 방식이며, 비밀값(GMS_KEY,
# AI_CLIENT_TOKEN)은 서비스 환경 변수로만 넘기고 로그에 찍지 않습니다.
#
# 이 파일이 .gitlab/ci/ 가 아니라 AiService/ 아래에 있는 이유: .gitlab/ci/** 가 바뀌면
# 게임 서버가 다시 빌드·배포됩니다(.gitlab-ci.yml 의 .server_changes). AI 배포만 고쳤는데
# 게임 서버가 재시작돼 진행 중인 방이 끊기지 않게 떼어 둡니다.

function Assert-RequiredEnvironmentVariable {
    param([Parameter(Mandatory)][string]$Name)
    $value = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($value)) { throw "Required CI/CD variable is missing: $Name" }
    return $value
}

function Invoke-WinSW {
    param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$Command)
    & $Executable $Command
    if ($LASTEXITCODE -ne 0) { throw "WinSW command '$Command' failed: $LASTEXITCODE" }
}

function Resolve-Python {
    # 서비스는 LocalSystem 으로 돌기 때문에 모든 사용자용으로 설치된 python.exe 가 필요합니다.
    # Microsoft Store 의 python.exe 별칭(WindowsApps)은 실제 파이썬이 아니므로 거릅니다.
    foreach ($candidate in @('python', 'py')) {
        $command = Get-Command $candidate -ErrorAction SilentlyContinue
        if ($null -eq $command -or $command.Source -like '*\WindowsApps\*') { continue }
        $arguments = if ($candidate -eq 'py') { @('-3', '-c', 'import sys; print(sys.executable)') }
                     else { @('-c', 'import sys; print(sys.executable)') }
        $resolved = (& $command.Source @arguments 2>$null | Select-Object -First 1)
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($resolved) -and
            (Test-Path -LiteralPath $resolved.Trim() -PathType Leaf)) {
            return $resolved.Trim()
        }
    }
    throw ("Python 3 was not found on this server. Install Python 3.10+ for all users " +
           "(add to PATH) and rerun the job.")
}

# 입력을 모두 검사한 뒤에 서비스를 멈춥니다.
$projectDirectory = Assert-RequiredEnvironmentVariable -Name 'CI_PROJECT_DIR'
$deployPath = Assert-RequiredEnvironmentVariable -Name 'DEPLOY_PATH'
$winSWSource = Assert-RequiredEnvironmentVariable -Name 'WINSW_EXECUTABLE_PATH'
$serviceName = Assert-RequiredEnvironmentVariable -Name 'AI_SERVICE_NAME'
$port = Assert-RequiredEnvironmentVariable -Name 'AI_PORT'
$ratePerMinute = Assert-RequiredEnvironmentVariable -Name 'AI_RATE_PER_MIN'
$gmsKey = Assert-RequiredEnvironmentVariable -Name 'GMS_KEY'
$clientToken = Assert-RequiredEnvironmentVariable -Name 'AI_CLIENT_TOKEN'

if (-not (Test-Path -LiteralPath $winSWSource -PathType Leaf)) { throw "WinSW executable was not found: $winSWSource" }

$aiDeployPath = [Environment]::GetEnvironmentVariable('AI_DEPLOY_PATH')
if ([string]::IsNullOrWhiteSpace($aiDeployPath)) {
    # 게임 서버 배포 폴더 옆에 둡니다(예: C:\Apps\Server → C:\Apps\SSketchAi).
    $aiDeployPath = Join-Path (Split-Path -Parent $deployPath.TrimEnd('\')) 'SSketchAi'
}

$sourceDirectory = Join-Path $projectDirectory 'AiService'
# 하위 폴더가 있는 항목(모델)도 같은 상대 경로로 배포·백업·복구합니다.
$sourceFiles = @('server.py', 'personas.py', 'quickdraw.py', 'models\QuickDraw101.onnx')

function Copy-RelativeFile {
    param([string]$FromRoot, [string]$ToRoot, [string]$RelativePath)
    $target = Join-Path $ToRoot $RelativePath
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item -LiteralPath (Join-Path $FromRoot $RelativePath) -Destination $target -Force
}
foreach ($file in $sourceFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceDirectory $file) -PathType Leaf)) {
        throw "AI service source was not found: $file"
    }
}

$python = Resolve-Python
Write-Host "Using Python: $python"

# 백지 판정(칠한 면적 계산)에 Pillow 를 씁니다. 없으면 백지가 모델에 그대로 넘어가
# 페르소나 기준표의 백지 점수가 지켜지지 않으므로, 서비스가 쓸 그 파이썬에서 import 까지
# 확인하고 안 되면 배포를 멈춥니다(서비스는 멈추기 전이라 이전 버전이 그대로 돕니다).
#
# numpy·onnxruntime 은 Quick Draw 명사 분류기(quickdraw.py)가 씁니다. 없어도 판정 서버는 돌지만
# 명사 인식이 모델(gpt-4.1-nano)에만 맡겨져 윤곽 있는 그림과 낙서의 점수 차가 사라지므로
# 같은 방식으로 확인합니다.
& $python -m pip install --disable-pip-version-check --quiet pillow numpy onnxruntime
& $python -c "import PIL, numpy, onnxruntime"
if ($LASTEXITCODE -ne 0) {
    throw "Pillow/numpy/onnxruntime are not importable by $python. Run '$python -m pip install pillow numpy onnxruntime' on this server and rerun the job."
}

$serviceEnvironment = @(
    "GMS_KEY=$gmsKey",
    "AI_CLIENT_TOKEN=$clientToken",
    "AI_HOST=0.0.0.0",
    "AI_PORT=$port",
    "AI_RATE_PER_MIN=$ratePerMinute",
    "AI_REQUIRE_PERSONA=1",
    "PYTHONUTF8=1",
    "PYTHONIOENCODING=utf-8"
)

New-Item -ItemType Directory -Force -Path $aiDeployPath | Out-Null
$winSWExecutable = Join-Path $aiDeployPath "$serviceName.exe"
$winSWConfig = Join-Path $aiDeployPath "$serviceName.xml"
$registryPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$serviceName"

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
$wasInstalled = $null -ne $service
$wasRunning = $wasInstalled -and $service.Status -ne 'Stopped'

# 같은 이름의 서비스가 이미 있어도 이 폴더의 WinSW 가 아니면(손으로 만든 서비스 등)
# 지우고 다시 설치합니다. 그대로 두면 새 파일을 복사해도 옛 실행 파일이 계속 돕니다.
$isWinSWService = $false
if ($wasInstalled) {
    $escapedWqlServiceName = $serviceName.Replace("'", "''")
    $registeredService = Get-CimInstance -ClassName Win32_Service -Filter "Name='$escapedWqlServiceName'"
    if ($null -ne $registeredService) {
        $registeredExecutable = $registeredService.PathName.Trim().Trim('"')
        $isWinSWService = [string]::Equals($registeredExecutable, $winSWExecutable,
            [StringComparison]::OrdinalIgnoreCase)
    }
}

if ($wasRunning) {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

# 실패하면 되돌릴 수 있게 이전 소스를 떠 둡니다.
$backupDirectory = Join-Path $aiDeployPath 'previous'
New-Item -ItemType Directory -Force -Path $backupDirectory | Out-Null
$backedUp = @()
foreach ($file in $sourceFiles) {
    if (Test-Path -LiteralPath (Join-Path $aiDeployPath $file) -PathType Leaf) {
        Copy-RelativeFile -FromRoot $aiDeployPath -ToRoot $backupDirectory -RelativePath $file
        $backedUp += $file
    }
}

try {
    foreach ($file in $sourceFiles) {
        Copy-RelativeFile -FromRoot $sourceDirectory -ToRoot $aiDeployPath -RelativePath $file
    }
    if (-not [string]::Equals([IO.Path]::GetFullPath($winSWSource),
            [IO.Path]::GetFullPath($winSWExecutable), [StringComparison]::OrdinalIgnoreCase)) {
        Copy-Item -LiteralPath $winSWSource -Destination $winSWExecutable -Force
    }

    $escapedServiceName = [Security.SecurityElement]::Escape($serviceName)
    $escapedPython = [Security.SecurityElement]::Escape($python)
    $config = @"
<service>
  <id>$escapedServiceName</id>
  <name>$escapedServiceName</name>
  <description>SSketch AI artwork judge proxy</description>
  <executable>$escapedPython</executable>
  <arguments>server.py</arguments>
  <workingdirectory>%BASE%</workingdirectory>
  <startmode>Automatic</startmode>
  <stoptimeout>15sec</stoptimeout>
  <onfailure action="restart" delay="10 sec" />
  <resetfailure>1 hour</resetfailure>
  <log mode="roll-by-size">
    <sizeThreshold>10240</sizeThreshold>
    <keepFiles>8</keepFiles>
  </log>
</service>
"@
    Set-Content -LiteralPath $winSWConfig -Value $config -Encoding UTF8

    if ($wasInstalled -and -not $isWinSWService) {
        & sc.exe delete $serviceName | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "Failed to remove the existing Windows service: $serviceName" }
        $deleteDeadline = [DateTime]::UtcNow.AddSeconds(30)
        while ((Get-Service -Name $serviceName -ErrorAction SilentlyContinue) -and
               [DateTime]::UtcNow -lt $deleteDeadline) { Start-Sleep -Milliseconds 500 }
        if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
            throw "Timed out waiting for the existing service to be removed: $serviceName"
        }
    }

    if (-not $isWinSWService) { Invoke-WinSW -Executable $winSWExecutable -Command 'install' }
    New-ItemProperty -LiteralPath $registryPath -Name 'Environment' -PropertyType MultiString `
        -Value $serviceEnvironment -Force | Out-Null
    Write-Host "Registered $($serviceEnvironment.Count) service environment variable(s)."

    # Windows 방화벽에서 판정 포트를 엽니다. EC2 보안 그룹은 AWS 콘솔에서 따로 열어야 합니다.
    $ruleName = "SSketch AI judge ($port)"
    try {
        if (-not (Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue)) {
            New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Protocol TCP `
                -LocalPort $port -Action Allow | Out-Null
            Write-Host "Opened Windows Firewall TCP $port."
        }
    }
    catch { Write-Warning "Could not configure Windows Firewall: $($_.Exception.Message)" }

    Invoke-WinSW -Executable $winSWExecutable -Command 'start'
    (Get-Service -Name $serviceName).WaitForStatus('Running', [TimeSpan]::FromSeconds(30))

    # 떠 있는지 이 서버 안에서 확인합니다(키 존재 여부만 보고 값은 찍지 않습니다).
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    $health = $null
    $lastError = $null
    do {
        Start-Sleep -Seconds 1
        try { $health = Invoke-RestMethod -Uri "http://127.0.0.1:$port/healthz" -TimeoutSec 3 }
        catch { $lastError = $_ }
    } while ($null -eq $health -and [DateTime]::UtcNow -lt $deadline)

    if ($null -eq $health) {
        $reason = if ($null -ne $lastError) { $lastError.Exception.Message } else { 'no response' }
        throw "AI judge did not answer /healthz within 20 seconds: $reason"
    }
    Write-Host "AI judge is up: model=$($health.model) hasKey=$($health.hasKey)"
    if (-not $health.hasKey) { throw "AI judge started without a GMS key." }
    if (-not $health.quickdraw) {
        Write-Warning "Quick Draw noun classifier is not loaded; noun recognition falls back to the vision model only."
    }
}
catch {
    $deploymentError = $_
    # 새 버전이 뜨지 못했으면 이전 소스로 되돌리고, 돌고 있었다면 다시 띄웁니다.
    # 판정 서버가 꺼져 있으면 게임은 AI 점수 없이(사람 평균만으로) 진행됩니다.
    try {
        foreach ($file in $backedUp) {
            Copy-RelativeFile -FromRoot $backupDirectory -ToRoot $aiDeployPath -RelativePath $file
        }
        if ($backedUp.Count -gt 0) { Write-Host 'Restored the previous AI service sources.' }
        $currentService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
        if ($wasRunning -and $null -ne $currentService) {
            if ($currentService.Status -ne 'Stopped') {
                Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
            }
            Start-Service -Name $serviceName -ErrorAction SilentlyContinue
            Write-Host 'Restarted the previous AI service.'
        }
    }
    catch { Write-Warning "Rollback failed: $($_.Exception.Message)" }
    throw $deploymentError
}
