$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$sourceDir = Join-Path $env:CI_PROJECT_DIR $env:SERVER_DIR
$solution = Join-Path $sourceDir $env:SERVER_SOLUTION
$publishDir = Join-Path $sourceDir $env:SERVER_PUBLISH_DIR
$archive = Join-Path $env:CI_PROJECT_DIR $env:SERVER_ARCHIVE

if (-not (Test-Path -LiteralPath $solution -PathType Leaf)) {
    throw "Visual Studio solution was not found: $solution"
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) {
    throw "vswhere.exe was not found. Install Visual Studio Build Tools with the C++ workload."
}

$msbuild = & $vswhere `
    -latest `
    -products * `
    -requires Microsoft.Component.MSBuild `
    -find "MSBuild\**\Bin\MSBuild.exe" |
    Select-Object -First 1

if (-not $msbuild) {
    throw "MSBuild.exe was not found. Install Visual Studio Build Tools with the C++ workload."
}

& $msbuild $solution `
    /m `
    /restore `
    /p:Configuration=$env:SERVER_BUILD_CONFIG `
    /p:Platform=$env:SERVER_BUILD_PLATFORM

if ($LASTEXITCODE -ne 0) { throw "MSBuild failed: $LASTEXITCODE" }

if (-not (Test-Path -LiteralPath $publishDir -PathType Container)) {
    throw "SERVER_PUBLISH_DIR was not created: $publishDir"
}

$archiveDir = Split-Path -Parent $archive
New-Item -ItemType Directory -Force -Path $archiveDir | Out-Null
if (Test-Path -LiteralPath $archive) {
    Remove-Item -LiteralPath $archive -Force
}
Compress-Archive -Path (Join-Path $publishDir "*") -DestinationPath $archive -Force

