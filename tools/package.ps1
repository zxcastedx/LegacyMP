$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$output = Join-Path $desktop 'LegacyMP-0.9.0-preview-github.zip'

if (-not (Test-Path -LiteralPath (Join-Path $project 'dist\LegacyMP.exe'))) {
    throw 'Build dist/LegacyMP.exe first.'
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files = @('README.md', '.gitignore', 'features.md', 'dist/LegacyMP.exe')
$folders = @('launcher', 'lua/ge/extensions', 'ui/modules/apps/LegacyMP',
    'ui/modules/apps/LegacyMPNet', 'server', 'protocol', 'tools', 'docs')
foreach ($folder in $folders) {
    $files += Get-ChildItem -LiteralPath (Join-Path $project $folder) -Recurse -File |
        ForEach-Object { $_.FullName.Substring($project.Length + 1).Replace('\', '/') }
}

$files = $files | Where-Object {
    $_ -notmatch '(^|/)(__pycache__|BeamNGTogether)(/|$)' -and
    $_ -notmatch '(^|/)(beamngTogether\.lua|miniMP\.lua|main\.lua\.staged|VERIFICATION\.md)$' -and
    $_ -notmatch '\.(pyc|bak|tmp|log|exe)$'
} | Sort-Object -Unique
$files += 'dist/LegacyMP.exe'

if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output -Force }
$archive = [System.IO.Compression.ZipFile]::Open($output, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in $files) {
        $source = Join-Path $project $file
        if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing: $file" }
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $source, ('LegacyMP/' + $file),
            [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
} finally {
    $archive.Dispose()
}
Write-Output $output
