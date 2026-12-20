param([string]$RemoteHost = '127.0.0.1')
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $project 'dist\LegacyMP.exe'
$assembly = [Reflection.Assembly]::LoadFrom($exe)
$type = $assembly.GetType('LegacyMP.UdpBridge', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic,Public'
$constructor = $type.GetConstructor($flags, $null, @([Net.IPAddress], [int]), $null)
$portSocket = New-Object Net.Sockets.UdpClient(0)
$serverPort = ([Net.IPEndPoint]$portSocket.Client.LocalEndPoint).Port
$portSocket.Close()
$server = Start-Process -FilePath $exe -ArgumentList @('--server', $serverPort) -PassThru -WindowStyle Hidden
$hostClient = New-Object Net.Sockets.UdpClient
$gameClient = New-Object Net.Sockets.UdpClient
$bridge = $null

function Send-Packet($client, $port, $payload) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($payload)
    $client.Send($bytes, $bytes.Length, '127.0.0.1', $port) | Out-Null
}
function Read-Packet($client) {
    $source = New-Object Net.IPEndPoint([Net.IPAddress]::Any, 0)
    $bytes = $client.Receive([ref]$source)
    return [Text.Encoding]::UTF8.GetString($bytes) | ConvertFrom-Json
}

try {
    Start-Sleep -Milliseconds 300
    $hostClient.Client.ReceiveTimeout = 3000
    $gameClient.Client.ReceiveTimeout = 3000
    Send-Packet $hostClient $serverPort '{"type":"HELLO","version":1,"room":"TEST","nickname":"Host","create":true}'
    if ((Read-Packet $hostClient).type -ne 'WELCOME') { throw 'Host handshake failed' }
    $bridge = $constructor.Invoke(@([Net.IPAddress]::Parse($RemoteHost), $serverPort))
    $bridgePort = [int]$type.GetProperty('Port', $flags).GetValue($bridge, $null)
    Send-Packet $gameClient $bridgePort '{"type":"HELLO","version":1,"room":"TEST","nickname":"Guest","create":false}'
    if ((Read-Packet $gameClient).type -ne 'WELCOME') { throw 'Bridge handshake failed' }
    if ((Read-Packet $hostClient).type -ne 'PEER_JOINED') { throw 'Peer join missing' }
    Send-Packet $gameClient $bridgePort '{"type":"PING","seq":7}'
    if ((Read-Packet $gameClient).type -ne 'PONG') { throw 'Bridge reply failed' }
    Write-Output 'LMP_UDP_BRIDGE_OK'
} finally {
    if ($bridge -ne $null) { $bridge.Dispose() }
    $hostClient.Close()
    $gameClient.Close()
    if ($server -ne $null -and -not $server.HasExited) { Stop-Process -Id $server.Id -Force }
}
