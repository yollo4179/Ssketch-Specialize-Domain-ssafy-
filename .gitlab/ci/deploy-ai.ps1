$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

# AI 판정 프록시(AiService/server.py)를 게임 서버와 같은 Windows EC2 에 WinSW 서비스로
# 배포합니다. 게임 서버 배포(deploy-server.ps1)와 같은 방식이며, 비밀값(GMS_KEY,
# AI_CLIENT_TOKEN)은 서비스 환경 변수로만 넘기고 로그에 찍지 않습니다.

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
$sourceFiles = @('server.py', 'personas.py')
foreach ($file in $sourceFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceDirectory $file) -PathType Leaf)) {
        throw "AI service source was not found: $file"
    }
}

$python = Resolve-Python
Write-Host "Using Python: $python"

# 백지 판정(칠한 면적 계산)에 Pillow 를 씁니다. 없어도 프록시는 돌지만 백지 처리를 건너뜁니다.
& $python -m pip install --disable-pip-version-check --quiet pillow
if ($LASTEXITCODE -ne 0) { Write-Warning "Pillow install failed. Blank-canvas detection will be skipped." }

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
if ($wasInstalled -and $service.Status -ne 'Stopped') {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

foreach ($file in $sourceFiles) {
    Copy-Item -LiteralPath (Join-Path $sourceDirectory $file) -Destination $aiDeployPath -Force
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

if (-not $wasInstalled) { Invoke-WinSW -Executable $winSWExecutable -Command 'install' }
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
    throw "AI judge did not answer /healthz within 20 seconds: $($lastError.Exception.Message)"
}
Write-Host "AI judge is up: model=$($health.model) hasKey=$($health.hasKey)"
if (-not $health.hasKey) { throw "AI judge started without a GMS key." }
