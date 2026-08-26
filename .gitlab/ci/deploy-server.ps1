$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

if ([string]::IsNullOrWhiteSpace($env:DEPLOY_PATH)) {
    throw "Required CI/CD variable is missing: DEPLOY_PATH"
}

$archive = Join-Path $env:CI_PROJECT_DIR $env:SERVER_ARCHIVE
if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) {
    throw "Deployment artifact was not found: $archive"
}

$deployPath = $env:DEPLOY_PATH
$serviceName = $env:WINDOWS_SERVICE_NAME
$service = $null
New-Item -ItemType Directory -Force -Path $deployPath | Out-Null

if ($serviceName) {
    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($null -ne $service -and $service.Status -ne 'Stopped') {
        Stop-Service -Name $serviceName -Force
        $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
    }
}

try {
    Expand-Archive -LiteralPath $archive -DestinationPath $deployPath -Force
}
finally {
    if ($null -ne $service) { Start-Service -Name $serviceName }
}

