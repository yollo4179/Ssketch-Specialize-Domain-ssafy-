$ErrorActionPreference = 'Stop'

$serverRoot = Split-Path -Parent $PSScriptRoot
$serverExecutable = Join-Path $serverRoot 'Binary\Debug\Server.exe'
$clientExecutable = Join-Path $serverRoot 'Binary\Debug\DummyClient2.exe'
$serverOutput = Join-Path $serverRoot 'Binary\Debug\dummyclient2-server.out'
$serverError = Join-Path $serverRoot 'Binary\Debug\dummyclient2-server.err'
$serverProcess = $null

Push-Location $serverRoot
try {
    $serverProcess = Start-Process `
        -FilePath $serverExecutable `
        -WorkingDirectory $serverRoot `
        -WindowStyle Hidden `
        -PassThru `
        -RedirectStandardOutput $serverOutput `
        -RedirectStandardError $serverError

    $listening = $false
    for ($attempt = 0; $attempt -lt 30; ++$attempt) {
        if ($serverProcess.HasExited) {
            break
        }

        if ((Test-Path -LiteralPath $serverOutput) -and
            (Select-String `
                -LiteralPath $serverOutput `
                -Pattern 'server_started.*port=10000' `
                -Quiet)) {
            $listening = $true
            break
        }

        Start-Sleep -Milliseconds 200
    }

    if (-not $listening) {
        throw 'Server did not listen on port 10000.'
    }

    & $clientExecutable --once
    if ($LASTEXITCODE -ne 0) {
        throw "DummyClient2 failed with exit code $LASTEXITCODE."
    }

    Start-Sleep -Milliseconds 500
    $chatLog = Get-ChildItem `
        -LiteralPath (Join-Path $serverRoot 'logs\Chat') `
        -Filter 'room_chat_*.log' |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -eq $chatLog) {
        throw 'A room chat log file was not created.'
    }

    "chat_log=$($chatLog.FullName)"
    Get-Content -LiteralPath $chatLog.FullName -Encoding UTF8 -Tail 3
}
finally {
    if ($null -ne $serverProcess -and -not $serverProcess.HasExited) {
        Stop-Process -Id $serverProcess.Id -Force
        $serverProcess.WaitForExit()
    }
    Pop-Location
}
