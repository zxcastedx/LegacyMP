[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$Script = Join-Path $PSScriptRoot 'launcher\build.ps1'
if (-not (Test-Path -LiteralPath $Script -PathType Leaf)) {
    throw "Launcher build script not found: $Script"
}
& $Script -Configuration $Configuration
if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) {
    throw "Launcher build failed with exit code $LASTEXITCODE"
}
