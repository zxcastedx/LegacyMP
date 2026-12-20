[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$Project = Join-Path $PSScriptRoot 'LegacyMP.csproj'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$Output = Join-Path $RepoRoot 'dist'

function Stop-Build([string]$Message) {
    Write-Host "BUILD ERROR: $Message" -ForegroundColor Red
    exit 1
}

Write-Host 'LegacyMP 0.9.1 launcher build' -ForegroundColor Cyan
Write-Host "Project: $Project"

if (-not (Test-Path -LiteralPath $Project -PathType Leaf)) {
    Stop-Build "Project file not found: $Project"
}

$DotnetCommand = Get-Command 'dotnet' -ErrorAction SilentlyContinue
if ($null -eq $DotnetCommand) {
    Stop-Build 'The .NET SDK is not installed. Install .NET 8 SDK or newer (x64), then reopen the terminal: https://dotnet.microsoft.com/download/dotnet/8.0'
}

$sdkOutput = @(& $DotnetCommand.Source --list-sdks 2>&1)
$sdkExitCode = $LASTEXITCODE
if ($sdkExitCode -ne 0 -or $sdkOutput.Count -eq 0) {
    Stop-Build 'dotnet is installed, but no .NET SDK was found. Install the SDK, not only the Runtime.'
}
$sdkVersions = @()
foreach ($line in $sdkOutput) {
    if ([string]$line -match '^\s*(\d+)\.(\d+)\.(\d+)') {
        $sdkVersions += [version]("$($Matches[1]).$($Matches[2]).$($Matches[3])")
    }
}
if (@($sdkVersions | Where-Object { $_.Major -ge 8 }).Count -eq 0) {
    Stop-Build 'This build script requires .NET SDK 8.0 or newer.'
}

$tempOutput = Join-Path $RepoRoot 'build-output'
if (Test-Path -LiteralPath $tempOutput) { Remove-Item -LiteralPath $tempOutput -Recurse -Force }
New-Item -ItemType Directory -Path $tempOutput -Force | Out-Null

Push-Location $PSScriptRoot
try {
    & $DotnetCommand.Source restore $Project
    if ($LASTEXITCODE -ne 0) { Stop-Build 'NuGet restore failed.' }

    & $DotnetCommand.Source build $Project --configuration $Configuration --no-restore
    if ($LASTEXITCODE -ne 0) { Stop-Build 'Launcher compilation failed. See compiler errors above.' }

    $BuiltExe = Join-Path $PSScriptRoot "bin\$Configuration\net40\LegacyMP.exe"
    if (-not (Test-Path -LiteralPath $BuiltExe -PathType Leaf)) {
        Stop-Build "Build reported success, but EXE was not found: $BuiltExe"
    }

    Copy-Item -LiteralPath $BuiltExe -Destination (Join-Path $tempOutput 'LegacyMP.exe') -Force
    $hash = (Get-FileHash -LiteralPath (Join-Path $tempOutput 'LegacyMP.exe') -Algorithm SHA256).Hash
    Set-Content -LiteralPath (Join-Path $tempOutput 'SHA256.txt') -Value "$hash  LegacyMP.exe" -Encoding ASCII

    if (Test-Path -LiteralPath $Output) { Remove-Item -LiteralPath $Output -Recurse -Force }
    Move-Item -LiteralPath $tempOutput -Destination $Output
    Write-Host "EXE created: $(Join-Path $Output 'LegacyMP.exe')" -ForegroundColor Green
    Write-Host "SHA-256: $hash"
    Write-Host 'Launcher baseline is 0.9.1. The new Network Core is not yet wired into the live game-session flow.' -ForegroundColor Yellow
}
finally {
    Pop-Location
    if (Test-Path -LiteralPath $tempOutput) { Remove-Item -LiteralPath $tempOutput -Recurse -Force -ErrorAction SilentlyContinue }
}
