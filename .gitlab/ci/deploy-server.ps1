$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Assert-RequiredEnvironmentVariable {
    param([Parameter(Mandatory)][string]$Name)
    $value = [Environment]::GetEnvironmentVariable($Name)
    if ([string]::IsNullOrWhiteSpace($value)) { throw "Required CI/CD variable is missing: $Name" }
    return $value
}

function Read-DeploymentEnvironmentMappings {
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Deployment environment mapping file was not found: $Path"
    }
    $mappings = [Collections.Generic.List[object]]::new()
    $targetNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $lineNumber = 0
    foreach ($line in [IO.File]::ReadAllLines($Path)) {
        $lineNumber++
        $trimmed = $line.Trim()
        if ($trimmed.Length -eq 0 -or $trimmed.StartsWith('#')) { continue }
        if ($trimmed -notmatch '^([A-Z0-9_]+)=\{([A-Z0-9_]+)\}$') {
            throw "Invalid deployment environment mapping at line ${lineNumber}. Expected NAME={CI_VARIABLE}."
        }
        if (-not $targetNames.Add($Matches[1])) {
            throw "Duplicate deployment environment target at line ${lineNumber}: $($Matches[1])"
        }
        $mappings.Add([pscustomobject]@{ TargetName = $Matches[1]; SourceName = $Matches[2] })
    }
    if ($mappings.Count -eq 0) { throw "Deployment environment mapping file contains no mappings: $Path" }
    return $mappings.ToArray()
}

function Resolve-DeploymentEnvironment {
    param([Parameter(Mandatory)][object[]]$Mappings)
    $resolved = [Collections.Generic.Dictionary[string,string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($mapping in $Mappings) {
        $value = [Environment]::GetEnvironmentVariable($mapping.SourceName)
        if ([string]::IsNullOrWhiteSpace($value)) {
            throw "Required CI/CD variable is missing: $($mapping.SourceName)"
        }
        $resolved.Add($mapping.TargetName, $value)
    }
    return $resolved
}

function Get-ServiceEnvironmentSnapshot {
    param([Parameter(Mandatory)][string]$RegistryPath)
    if (-not (Test-Path -LiteralPath $RegistryPath)) {
        return [pscustomobject]@{ Exists = $false; Value = [string[]]@() }
    }
    $key = Get-Item -LiteralPath $RegistryPath
    if ('Environment' -notin $key.GetValueNames()) {
        return [pscustomobject]@{ Exists = $false; Value = [string[]]@() }
    }
    $value = [string[]]$key.GetValue('Environment', [string[]]@(),
        [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
    return [pscustomobject]@{ Exists = $true; Value = $value }
}

function Merge-ServiceEnvironment {
    param(
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Existing,
        [Parameter(Mandatory)]$Resolved
    )
    $merged = [Collections.Generic.List[string]]::new()
    $written = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($entry in $Existing) {
        $separator = $entry.IndexOf('=')
        $name = if ($separator -gt 0) { $entry.Substring(0, $separator) } else { $null }
        if ($null -ne $name -and $Resolved.ContainsKey($name)) {
            if ($written.Add($name)) { $merged.Add("$name=$($Resolved[$name])") }
        }
        else { $merged.Add($entry) }
    }
    foreach ($name in $Resolved.Keys) {
        if ($written.Add($name)) { $merged.Add("$name=$($Resolved[$name])") }
    }
    return $merged.ToArray()
}

function Set-ServiceEnvironment {
    param(
        [Parameter(Mandatory)][string]$RegistryPath,
        [Parameter(Mandatory)][AllowEmptyCollection()][string[]]$Value
    )
    if (-not (Test-Path -LiteralPath $RegistryPath)) {
        throw "Windows service registry key was not found: $RegistryPath"
    }
    New-ItemProperty -LiteralPath $RegistryPath -Name 'Environment' -PropertyType MultiString `
        -Value $Value -Force | Out-Null
}

function Restore-ServiceEnvironment {
    param([Parameter(Mandatory)][string]$RegistryPath, [Parameter(Mandatory)]$Snapshot)
    if (-not (Test-Path -LiteralPath $RegistryPath)) { return }
    if ($Snapshot.Exists) { Set-ServiceEnvironment -RegistryPath $RegistryPath -Value $Snapshot.Value }
    else { Remove-ItemProperty -LiteralPath $RegistryPath -Name 'Environment' -ErrorAction SilentlyContinue }
}

function Invoke-WinSW {
    param([Parameter(Mandatory)][string]$Executable, [Parameter(Mandatory)][string]$Command)
    & $Executable $Command
    if ($LASTEXITCODE -ne 0) { throw "WinSW command '$Command' failed: $LASTEXITCODE" }
}

# Validate every input, including secret presence, before stopping the service.
$projectDirectory = Assert-RequiredEnvironmentVariable -Name 'CI_PROJECT_DIR'
$deployPath = Assert-RequiredEnvironmentVariable -Name 'DEPLOY_PATH'
$serviceName = Assert-RequiredEnvironmentVariable -Name 'WINDOWS_SERVICE_NAME'
$winSWSource = Assert-RequiredEnvironmentVariable -Name 'WINSW_EXECUTABLE_PATH'
$serverExecutable = Assert-RequiredEnvironmentVariable -Name 'SERVER_EXECUTABLE'
$serverArchive = Assert-RequiredEnvironmentVariable -Name 'SERVER_ARCHIVE'
$mappingPath = Join-Path $projectDirectory '.gitlab\ci\.env.deploy'
$mappings = @(Read-DeploymentEnvironmentMappings -Path $mappingPath)
$resolvedEnvironment = Resolve-DeploymentEnvironment -Mappings $mappings

$archive = Join-Path $projectDirectory $serverArchive
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw "Deployment artifact was not found: $archive" }
if (-not (Test-Path -LiteralPath $winSWSource -PathType Leaf)) { throw "WinSW executable was not found: $winSWSource" }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archiveHandle = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    $normalizedExecutable = $serverExecutable.Replace('\', '/').TrimStart('/')
    $executableEntry = $archiveHandle.Entries | Where-Object {
        $_.FullName.TrimStart('/') -ieq $normalizedExecutable
    } | Select-Object -First 1
    if ($null -eq $executableEntry) {
        throw "Server executable was not found in the deployment artifact: $serverExecutable"
    }
}
finally { $archiveHandle.Dispose() }

New-Item -ItemType Directory -Force -Path $deployPath | Out-Null
$winSWExecutable = Join-Path $deployPath "$serviceName.exe"
$winSWConfig = Join-Path $deployPath "$serviceName.xml"
$registryPath = "HKLM:\SYSTEM\CurrentControlSet\Services\$serviceName"
$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
$wasInstalled = $null -ne $service
$wasRunning = $wasInstalled -and $service.Status -ne 'Stopped'
$isWinSWService = $false
$environmentSnapshot = Get-ServiceEnvironmentSnapshot -RegistryPath $registryPath
$newServiceEnvironment = Merge-ServiceEnvironment -Existing $environmentSnapshot.Value -Resolved $resolvedEnvironment
Write-Host "Validated $($mappings.Count) service environment variable mapping(s)."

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

$environmentWasWritten = $false
try {
    Expand-Archive -LiteralPath $archive -DestinationPath $deployPath -Force
    if (-not [string]::Equals([IO.Path]::GetFullPath($winSWSource),
            [IO.Path]::GetFullPath($winSWExecutable), [StringComparison]::OrdinalIgnoreCase)) {
        Copy-Item -LiteralPath $winSWSource -Destination $winSWExecutable -Force
    }
    $serverExecutablePath = Join-Path $deployPath $serverExecutable
    if (-not (Test-Path -LiteralPath $serverExecutablePath -PathType Leaf)) {
        throw "Server executable was not found after extraction: $serverExecutablePath"
    }

    $escapedServiceName = [Security.SecurityElement]::Escape($serviceName)
    $escapedServerExecutable = [Security.SecurityElement]::Escape($serverExecutable)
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
    # Treat a failed registry write as potentially partial and restore it in catch.
    $environmentWasWritten = $true
    Set-ServiceEnvironment -RegistryPath $registryPath -Value $newServiceEnvironment
    Write-Host "Registered $($mappings.Count) managed service environment variable(s)."
    Invoke-WinSW -Executable $winSWExecutable -Command 'start'
    $service = Get-Service -Name $serviceName
    $service.WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
}
catch {
    $deploymentError = $_
    if ($environmentWasWritten) {
        try {
            Restore-ServiceEnvironment -RegistryPath $registryPath -Snapshot $environmentSnapshot
            Write-Host 'Restored the previous service environment configuration.'
        }
        catch {
            Write-Warning "Failed to restore the previous service environment configuration: $($_.Exception.Message)"
        }
    }
    $currentService = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($wasRunning -and $null -ne $currentService -and $currentService.Status -eq 'Stopped') {
        Start-Service -Name $serviceName -ErrorAction SilentlyContinue
    }
    throw $deploymentError
}
