param(
    [string]$ServerPath = "$PSScriptRoot\..\..\..\Binary\Debug\Server.exe"
)

$ErrorActionPreference = 'Stop'

function Read-Exact([System.IO.Stream]$Stream, [int]$Count) {
    $buffer = [byte[]]::new($Count)
    $offset = 0
    while ($offset -lt $Count) {
        $read = $Stream.Read($buffer, $offset, $Count - $offset)
        if ($read -eq 0) { throw 'Server disconnected during packet receive.' }
        $offset += $read
    }
    return $buffer
}

function Send-Packet([System.IO.Stream]$Stream, [byte[]]$Packet) {
    $Stream.Write($Packet, 0, $Packet.Length)
    $Stream.Flush()
}

function New-Packet([uint16]$PacketId, [scriptblock]$WriteBody) {
    $memory = [System.IO.MemoryStream]::new()
    $writer = [System.IO.BinaryWriter]::new($memory)
    $writer.Write([uint16]0)
    $writer.Write($PacketId)
    & $WriteBody $writer
    $packet = $memory.ToArray()
    [BitConverter]::GetBytes([uint16]$packet.Length).CopyTo($packet, 0)
    $writer.Dispose()
    $memory.Dispose()
    return $packet
}

function Read-Packet([System.IO.Stream]$Stream) {
    $header = Read-Exact $Stream 4
    $size = [BitConverter]::ToUInt16($header, 0)
    if ($size -lt 4) { throw "Invalid packet size: $size" }
    $rest = Read-Exact $Stream ($size - 4)
    return [PSCustomObject]@{
        Id = [BitConverter]::ToUInt16($header, 2)
        Body = $rest
    }
}

function ConvertTo-Base64Url([byte[]]$Bytes) {
    return [Convert]::ToBase64String($Bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$previousIssuer = $env:VIVOX_ISSUER
$previousRealm = $env:VIVOX_REALM
$previousKey = $env:VIVOX_SIGNING_KEY
$previousTtl = $env:VIVOX_TOKEN_TTL_SEC
$env:VIVOX_ISSUER = 'smoke-issuer'
$env:VIVOX_REALM = 'smoke.vivox.com'
$env:VIVOX_SIGNING_KEY = 'smoke-signing-key'
$env:VIVOX_TOKEN_TTL_SEC = '90'

$server = $null
$client = $null
try {
    $server = Start-Process -FilePath (Resolve-Path $ServerPath) -PassThru -WindowStyle Hidden
    Start-Sleep -Milliseconds 300
    $client = [System.Net.Sockets.TcpClient]::new()
    $client.Connect('127.0.0.1', 10000)
    $stream = $client.GetStream()

    $nickname = [Text.Encoding]::UTF8.GetBytes('voice-smoke')
    $login = New-Packet 900 {
        param($writer)
        $writer.Write([byte]$nickname.Length)
        $writer.Write($nickname)
    }
    Send-Packet $stream $login
    $loginResponse = Read-Packet $stream
    if ($loginResponse.Id -ne 901) { throw "Unexpected login response: $($loginResponse.Id)" }
    if ([BitConverter]::ToUInt16($loginResponse.Body, 0) -ne 0) { throw 'Login failed.' }
    $playerId = [BitConverter]::ToUInt64($loginResponse.Body, 2)

    $issuer = [Text.Encoding]::UTF8.GetBytes($env:VIVOX_ISSUER)
    $realm = [Text.Encoding]::UTF8.GetBytes($env:VIVOX_REALM)
    $fromUriText = "sip:.$($env:VIVOX_ISSUER).$playerId.@$($env:VIVOX_REALM)"
    $fromUri = [Text.Encoding]::UTF8.GetBytes($fromUriText)
    $voiceRequest = New-Packet 0x0805 {
        param($writer)
        $writer.Write([uint32]77)
        $writer.Write([byte]0)
        $writer.Write([uint32]120)
        $writer.Write([uint16]$issuer.Length)
        $writer.Write([uint16]0)
        $writer.Write([uint16]0)
        $writer.Write([uint16]$fromUri.Length)
        $writer.Write([uint16]$realm.Length)
        $writer.Write($issuer)
        $writer.Write($fromUri)
        $writer.Write($realm)
    }
    Send-Packet $stream $voiceRequest
    $voiceResponse = Read-Packet $stream
    if ($voiceResponse.Id -ne 0x0806) { throw "Unexpected voice response: $($voiceResponse.Id)" }
    if ([BitConverter]::ToUInt16($voiceResponse.Body, 0) -ne 0) { throw 'Voice token request failed.' }
    if ([BitConverter]::ToUInt32($voiceResponse.Body, 2) -ne 77) { throw 'RequestId mismatch.' }
    if ($voiceResponse.Body[6] -ne 0) { throw 'Voice action mismatch.' }
    $tokenLength = [BitConverter]::ToUInt16($voiceResponse.Body, 15)
    $token = [Text.Encoding]::UTF8.GetString($voiceResponse.Body, 17, $tokenLength)
    $parts = $token.Split('.')
    if ($parts.Count -ne 3 -or $parts[0] -ne 'e30') { throw 'Invalid Vivox token format.' }
    $hmac = [Security.Cryptography.HMACSHA256]::new([Text.Encoding]::UTF8.GetBytes($env:VIVOX_SIGNING_KEY))
    try {
        $expectedSignature = ConvertTo-Base64Url ($hmac.ComputeHash([Text.Encoding]::ASCII.GetBytes("$($parts[0]).$($parts[1])")))
    }
    finally {
        $hmac.Dispose()
    }
    if ($parts[2] -cne $expectedSignature) { throw 'Vivox token signature mismatch.' }

    Write-Output "Vivox voice smoke test passed (PlayerId=$playerId, RequestId=77)."
}
finally {
    if ($client) { $client.Dispose() }
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id -Force }
    $env:VIVOX_ISSUER = $previousIssuer
    $env:VIVOX_REALM = $previousRealm
    $env:VIVOX_SIGNING_KEY = $previousKey
    $env:VIVOX_TOKEN_TTL_SEC = $previousTtl
}
