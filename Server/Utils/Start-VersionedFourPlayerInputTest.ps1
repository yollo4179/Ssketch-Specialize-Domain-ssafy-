# 4인 입력 테스트 로그를 빌드 버전별로 분리해 보관하는 실행 도구입니다.
[CmdletBinding()]
param(
    [string]$PlayerPath = "C:\ssafy\S15P21D204\Client\Build\fallback-4player\SSketch.exe",
    [string]$LogRoot = "C:\ssafy\S15P21D204\Client\Build\InputLogs",
    [string]$RunLabel = "four-player-input",
    [string]$ImportFrom = "",
    [string]$ActualHostLogName = "host.log"
)

$ErrorActionPreference = "Stop"

# 실행 파일에 포함된 C# 코드의 정확한 빌드 상태를 나타내는 파일입니다.
$managedAssemblyPath = Join-Path (Split-Path -Parent $PlayerPath) "SSketch_Data\Managed\Assembly-CSharp.dll"
$projectSettingsPath = "C:\ssafy\S15P21D204\Client\ProjectSettings\ProjectSettings.asset"
$repositoryPath = "C:\ssafy\S15P21D204"

if (-not (Test-Path -LiteralPath $managedAssemblyPath -PathType Leaf)) {
    throw "Assembly-CSharp.dll을 찾을 수 없습니다: $managedAssemblyPath"
}

$bundleVersionLine = Select-String -LiteralPath $projectSettingsPath -Pattern '^\s*bundleVersion:\s*(.+)$' | Select-Object -First 1
if (-not $bundleVersionLine) {
    throw "ProjectSettings.asset에서 bundleVersion을 찾을 수 없습니다."
}

$bundleVersion = $bundleVersionLine.Matches[0].Groups[1].Value.Trim()
$gitCommit = (& git -C $repositoryPath rev-parse --short=12 HEAD).Trim()
$gitStatus = @(& git -C $repositoryPath status --porcelain --untracked-files=no)
$isDirty = $gitStatus.Count -gt 0
$assemblyFile = Get-Item -LiteralPath $managedAssemblyPath
$assemblyHash = (Get-FileHash -LiteralPath $managedAssemblyPath -Algorithm SHA256).Hash.ToLowerInvariant()

# 소스 커밋만 같고 로컬 수정이나 빌드 결과가 다른 경우를 구분하는 버전 식별자입니다.
$dirtySuffix = if ($isDirty) { "-dirty" } else { "" }
$versionId = "v$bundleVersion-$gitCommit$dirtySuffix-asm-$($assemblyHash.Substring(0, 12))"
$runTimestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$safeRunLabel = $RunLabel -replace '[^A-Za-z0-9._-]', '-'
$runId = "$runTimestamp-$safeRunLabel"
$runDirectory = Join-Path (Join-Path $LogRoot $versionId) $runId
$roomName = "Input4P-$runTimestamp"

New-Item -ItemType Directory -Path $runDirectory -Force | Out-Null

$logDefinitions = @(
    [ordered]@{ requestedRole = "Host"; fileName = "host.log"; nickname = "Host" },
    [ordered]@{ requestedRole = "Guest1"; fileName = "guest1.log"; nickname = "Guest1" },
    [ordered]@{ requestedRole = "Guest2"; fileName = "guest2.log"; nickname = "Guest2" },
    [ordered]@{ requestedRole = "Guest3"; fileName = "guest3.log"; nickname = "Guest3" }
)

$processRecords = @()
$mode = if ([string]::IsNullOrWhiteSpace($ImportFrom)) { "Launch" } else { "Import" }

if ($mode -eq "Import") {
    $resolvedImportPath = (Resolve-Path -LiteralPath $ImportFrom).Path
    foreach ($definition in $logDefinitions) {
        $sourcePath = Join-Path $resolvedImportPath $definition.fileName
        if (Test-Path -LiteralPath $sourcePath -PathType Leaf) {
            Copy-Item -LiteralPath $sourcePath -Destination (Join-Path $runDirectory $definition.fileName)
        }
    }
}
else {
    if (-not (Test-Path -LiteralPath $PlayerPath -PathType Leaf)) {
        throw "플레이어 실행 파일을 찾을 수 없습니다: $PlayerPath"
    }

    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class VersionedInputLogWindow
{
    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(
        IntPtr hWnd,
        IntPtr hWndInsertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);
}
"@

    $workArea = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $halfWidth = [int][Math]::Floor($workArea.Width / 2.0)
    $halfHeight = [int][Math]::Floor($workArea.Height / 2.0)
    $rightX = [int]($workArea.Left + $halfWidth)
    $bottomY = [int]($workArea.Top + $halfHeight)
    $windowPositions = @(
        [pscustomobject]@{ X = [int]$workArea.Left; Y = [int]$workArea.Top },
        [pscustomobject]@{ X = $rightX; Y = [int]$workArea.Top },
        [pscustomobject]@{ X = [int]$workArea.Left; Y = $bottomY },
        [pscustomobject]@{ X = $rightX; Y = $bottomY }
    )

    function Start-TestClient {
        param(
            [Parameter(Mandatory)] [System.Collections.IDictionary]$Definition,
            [Parameter(Mandatory)] [bool]$IsHost
        )

        $logPath = Join-Path $runDirectory $Definition.fileName
        $arguments = @(
            "-logFile", $logPath,
            "-screen-fullscreen", "0",
            "-screen-width", $halfWidth,
            "-screen-height", $halfHeight,
            "-devplaytest",
            "-nickname", $Definition.nickname,
            "-room", $roomName
        )

        if ($IsHost) {
            $arguments += @("-autohost", "-autostart", "4")
        }
        else {
            $arguments += @("-join", "-ready")
        }

        # 요청한 역할과 로그 파일이 뒤바뀌지 않도록 각 프로세스의 고정 인자를 나타내는 호출입니다.
        return Start-Process -FilePath $PlayerPath -ArgumentList $arguments -WindowStyle Normal -PassThru
    }

    $clientProcesses = @()
    $clientProcesses += Start-TestClient -Definition $logDefinitions[0] -IsHost $true
    Start-Sleep -Seconds 2

    for ($index = 1; $index -lt $logDefinitions.Count; $index++) {
        $clientProcesses += Start-TestClient -Definition $logDefinitions[$index] -IsHost $false
        Start-Sleep -Milliseconds 500
    }

    Start-Sleep -Seconds 4

    for ($index = 0; $index -lt $clientProcesses.Count; $index++) {
        $clientProcess = $clientProcesses[$index]
        $deadline = [DateTime]::UtcNow.AddSeconds(15)
        do {
            $clientProcess.Refresh()
            if ($clientProcess.MainWindowHandle -ne [IntPtr]::Zero) {
                break
            }
            Start-Sleep -Milliseconds 250
        } while ([DateTime]::UtcNow -lt $deadline -and -not $clientProcess.HasExited)

        $positioned = $false
        if (-not $clientProcess.HasExited -and $clientProcess.MainWindowHandle -ne [IntPtr]::Zero) {
            $position = $windowPositions[$index]
            $positioned = [VersionedInputLogWindow]::SetWindowPos(
                $clientProcess.MainWindowHandle,
                [IntPtr]::Zero,
                $position.X,
                $position.Y,
                $halfWidth,
                $halfHeight,
                0x0040)
        }

        $processRecords += [ordered]@{
            requestedRole = $logDefinitions[$index].requestedRole
            fileName = $logDefinitions[$index].fileName
            processId = $clientProcess.Id
            positioned = $positioned
        }
    }
}

$logRecords = foreach ($definition in $logDefinitions) {
    $logPath = Join-Path $runDirectory $definition.fileName
    [ordered]@{
        requestedRole = $definition.requestedRole
        observedRole = if ($definition.fileName -eq $ActualHostLogName) { "Host" } else { "Guest" }
        fileName = $definition.fileName
        exists = Test-Path -LiteralPath $logPath -PathType Leaf
    }
}

# 로그를 다시 분석할 때 코드와 역할을 재구성하는 데 필요한 실행 명세를 나타내는 파일입니다.
$manifest = [ordered]@{
    schemaVersion = 1
    mode = $mode
    versionId = $versionId
    runId = $runId
    runLabel = $RunLabel
    createdAt = (Get-Date).ToString("o")
    roomName = if ($mode -eq "Launch") { $roomName } else { $null }
    bundleVersion = $bundleVersion
    gitCommit = $gitCommit
    gitDirty = $isDirty
    assemblyCSharp = [ordered]@{
        path = $assemblyFile.FullName
        sha256 = $assemblyHash
        length = $assemblyFile.Length
        lastWriteTime = $assemblyFile.LastWriteTime.ToString("o")
    }
    playerPath = $PlayerPath
    importedFrom = if ($mode -eq "Import") { (Resolve-Path -LiteralPath $ImportFrom).Path } else { $null }
    logs = @($logRecords)
    processes = @($processRecords)
}

$manifestPath = Join-Path $runDirectory "manifest.json"
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

[pscustomobject]@{
    Mode = $mode
    VersionId = $versionId
    RunId = $runId
    RunDirectory = $runDirectory
    Manifest = $manifestPath
    ActualHostLog = $ActualHostLogName
} | Format-List
