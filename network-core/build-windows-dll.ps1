$ErrorActionPreference = 'Stop'
$NetworkRoot = $PSScriptRoot
$OutDir = Join-Path $NetworkRoot 'artifacts\windows-amd64'

Write-Host 'LegacyMP Network 0.9.1 native DLL build' -ForegroundColor Cyan
$go = Get-Command go -ErrorAction SilentlyContinue
if (-not $go) { throw 'Go 1.23+ for Windows x64 was not found.' }
$goVersion = (& $go.Source version) 2>&1
if ($LASTEXITCODE -ne 0) { throw "Unable to run Go: $goVersion" }
Write-Host $goVersion

$gcc = Get-Command gcc -ErrorAction SilentlyContinue
if (-not $gcc -and -not $env:CC) {
    throw 'A Windows x64 C compiler was not found. Install MinGW-w64 GCC and add gcc.exe to PATH, or set CC.'
}

Push-Location $NetworkRoot
try {
    $oldGOOS = $env:GOOS; $oldGOARCH = $env:GOARCH; $oldCGO = $env:CGO_ENABLED
    $env:GOOS = 'windows'; $env:GOARCH = 'amd64'; $env:CGO_ENABLED = '1'
    New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
    & $go.Source build -buildmode=c-shared -o (Join-Path $OutDir 'LegacyMP.Network.dll') .\cmd\legacympdll
    if ($LASTEXITCODE -ne 0) { throw 'Go DLL build failed.' }
    if (-not (Test-Path (Join-Path $OutDir 'LegacyMP.Network.dll'))) { throw 'DLL output was not created.' }
    Write-Host "Created: $(Join-Path $OutDir 'LegacyMP.Network.dll')" -ForegroundColor Green
    Write-Host 'The generated DLL and header are build artifacts; do not commit them.' -ForegroundColor Yellow
}
finally {
    $env:GOOS = $oldGOOS; $env:GOARCH = $oldGOARCH; $env:CGO_ENABLED = $oldCGO
    Pop-Location
}
