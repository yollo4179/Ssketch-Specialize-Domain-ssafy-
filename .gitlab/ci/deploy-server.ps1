$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Assert-RequiredEnvironmentVariable {
    param([Parameter(Mandatory)][string]$Name)

    $value = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($value)) {
        throw "Required CI/CD variable is missing: $Name"
    }
    return $value
}

function Invoke-WinSW {
    param(
        [Parameter(Mandatory)][string]$Executable,
        [Parameter(Mandatory)][string]$Command
    )

    & $Executable $Command
    if ($LASTEXITCODE -ne 0) {
        throw "WinSW command '$Command' failed: $LASTEXITCODE"
    }
}

$deployPath = Assert-RequiredEnvironmentVariable -Name "DEPLOY_PATH"
$serviceName = Assert-RequiredEnvironmentVariable -Name "WINDOWS_SERVICE_NAME"
$winSWSource = Assert-RequiredEnvironmentVariable -Name "WINSW_EXECUTABLE_PATH"
$serverExecutable = Assert-RequiredEnvironmentVariable -Name "SERVER_EXECUTABLE"

$archive = Join-Path $env:CI_PROJECT_DIR $env:SERVER_ARCHIVE
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) {
    throw "Deployment artifact was not found: $archive"
}
if (-not (Test-Path -LiteralPath $winSWSource -PathType Leaf)) {
    throw "WinSW executable was not found: $winSWSource"
}

New-Item -ItemType Directory -Force -Path $deployPath | Out-Null

# WinSW uses an executable and an XML file with the same base name.
$winSWExecutable = Join-Path $deployPath "$serviceName.exe"
$winSWConfig = Join-Path $deployPath "$serviceName.xml"
$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
$wasInstalled = $null -ne $service
$isWinSWService = $false

if ($wasInstalled) {
    $escapedWqlServiceName = $serviceName.Replace("'", "''")
    $registeredService = Get-CimInstance -ClassName Win32_Service `
        -Filter "Name='$escapedWqlServiceName'"
    if ($null -ne $registeredService) {
        $registeredExecutable = $registeredService.PathName.Trim().Trim('"')
        $isWinSWService = [string]::Equals(
            $registeredExecutable,
            $winSWExecutable,
            [StringComparison]::OrdinalIgnoreCase)
    }
}

if ($wasInstalled -and $service.Status -ne 'Stopped') {
    Stop-Service -Name $serviceName -Force
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
}

try {
    Expand-Archive -LiteralPath $archive -DestinationPath $deployPath -Force
    if (-not [string]::Equals(
            [IO.Path]::GetFullPath($winSWSource),
            [IO.Path]::GetFullPath($winSWExecutable),
            [StringComparison]::OrdinalIgnoreCase)) {
        Copy-Item -LiteralPath $winSWSource -Destination $winSWExecutable -Force
    }

    $serverExecutablePath = Join-Path $deployPath $serverExecutable
    if (-not (Test-Path -LiteralPath $serverExecutablePath -PathType Leaf)) {
        throw "Server executable was not found in the deployment artifact: $serverExecutablePath"
    }

    $escapedServiceName = [System.Security.SecurityElement]::Escape($serviceName)
    $escapedServerExecutable = [System.Security.SecurityElement]::Escape($serverExecutable)
    $config = @"
<service>
  <id>$escapedServiceName</id>
  <name>$escapedServiceName</name>
  <description>$escapedServiceName game server</description>
  <executable>%BASE%\$escapedServerExecutable</executable>
  <workingdirectory>%BASE%</workingdirectory>
  <startmode>Automatic</startmode>
  <stoptimeout>30sec</stoptimeout>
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
        # Migrate the legacy native service to WinSW on the first deployment.
        & sc.exe delete $serviceName | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to remove the existing Windows service: $serviceName"
        }

        $deleteDeadline = [DateTime]::UtcNow.AddSeconds(30)
        while ((Get-Service -Name $serviceName -ErrorAction SilentlyContinue) -and
               [DateTime]::UtcNow -lt $deleteDeadline) {
            Start-Sleep -Milliseconds 500
        }
        if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
            throw "Timed out waiting for the existing service to be removed: $serviceName"
        }
    }

    if (-not $isWinSWService) {
        Invoke-WinSW -Executable $winSWExecutable -Command "install"
    }
    Invoke-WinSW -Executable $winSWExecutable -Command "start"

    $service = Get-Service -Name $serviceName
    $service.WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
}
catch {
    # Before an existing registration is replaced, preserve the previous
    # behavior by starting it again when deployment fails.
    $currentService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($wasInstalled -and $null -ne $currentService -and $currentService.Status -eq 'Stopped') {
        Start-Service -Name $serviceName -ErrorAction SilentlyContinue
    }
    throw
}

