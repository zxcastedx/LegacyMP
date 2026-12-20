$ErrorActionPreference = 'Stop'
$NetworkRoot = Join-Path (Split-Path -Parent $PSScriptRoot) 'network-core'
Push-Location $NetworkRoot
try {
    go test ./...
    if ($LASTEXITCODE -ne 0) { throw 'go test failed.' }
    go test -race ./...
    if ($LASTEXITCODE -ne 0) { throw 'go test -race failed.' }
    go vet ./...
    if ($LASTEXITCODE -ne 0) { throw 'go vet failed.' }
    Write-Host 'All Network Core checks passed.' -ForegroundColor Green
}
finally { Pop-Location }
