[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$Script = Join-Path $PSScriptRoot 'network-core\build-windows-dll.ps1'
if (-not (Test-Path -LiteralPath $Script -PathType Leaf)) {
    throw "Network DLL build script not found: $Script"
}
& $Script
if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) {
    throw "Network DLL build failed with exit code $LASTEXITCODE"
}
