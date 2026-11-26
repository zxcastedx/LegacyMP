$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$compiler = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
  $compiler = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$output = Join-Path $project 'dist\LegacyMP.exe'
& $compiler /nologo /codepage:65001 /target:winexe /optimize+ "/win32icon:$(Join-Path $PSScriptRoot 'LegacyMP.ico')" "/out:$output" `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll `
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btNetwork.lua'),LMP.NetworkLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btGameplay.lua'),LMP.GameplayLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btRemoteVehicles.lua'),LMP.RemoteLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btRemotePhysics.lua'),LMP.RemotePhysicsLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btTraffic.lua'),LMP.TrafficLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btDamage.lua'),LMP.DamageLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btStatistics.lua'),LMP.StatisticsLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btSessionActions.lua'),LMP.SessionActionsLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btNameplates.lua'),LMP.NameplatesLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btSessionStore.lua'),LMP.SessionStoreLua" `
  "/resource:$(Join-Path $project 'lua\ge\extensions\btDiagnostics.lua'),LMP.DiagnosticsLua" `
  "/resource:$(Join-Path $project 'ui\modules\apps\LegacyMP\app.json'),LMP.AppJson" `
  "/resource:$(Join-Path $project 'ui\modules\apps\LegacyMP\app.js'),LMP.AppJs" `
  "/resource:$(Join-Path $project 'ui\modules\apps\LegacyMP\app.html'),LMP.AppHtml" `
  "/resource:$(Join-Path $project 'ui\modules\apps\LegacyMPNet\app.json'),LMP.NetAppJson" `
  "/resource:$(Join-Path $project 'ui\modules\apps\LegacyMPNet\app.js'),LMP.NetAppJs" `
  "/resource:$(Join-Path $project 'ui\modules\apps\LegacyMPNet\app.html'),LMP.NetAppHtml" `
  (Join-Path $PSScriptRoot 'Program.cs') `
  (Join-Path $PSScriptRoot 'MainForm.cs') `
  (Join-Path $PSScriptRoot 'SettingsForm.cs') `
  (Join-Path $PSScriptRoot 'SetupForm.cs') `
  (Join-Path $PSScriptRoot 'LauncherTheme.cs') `
  (Join-Path $PSScriptRoot 'ThemeGroupBox.cs') `
  (Join-Path $PSScriptRoot 'Installer.cs') `
  (Join-Path $PSScriptRoot 'RelayServer.cs') `
  (Join-Path $PSScriptRoot 'LegacyPaths.cs') `
  (Join-Path $PSScriptRoot 'LauncherSettings.cs') `
  (Join-Path $PSScriptRoot 'GameInstallation.cs') `
  (Join-Path $PSScriptRoot 'GameProcessLauncher.cs') `
  (Join-Path $PSScriptRoot 'ConnectionProbe.cs') `
  (Join-Path $PSScriptRoot 'DiagnosticsReport.cs') `
  (Join-Path $PSScriptRoot 'LauncherLog.cs') `
  (Join-Path $PSScriptRoot 'ProfileForm.cs') `
  (Join-Path $PSScriptRoot 'AvatarStore.cs') `
  (Join-Path $PSScriptRoot 'RoomInvite.cs') `
  (Join-Path $PSScriptRoot 'AboutView.cs') `
  (Join-Path $PSScriptRoot 'ChangelogForm.cs') `
  (Join-Path $PSScriptRoot 'AssemblyInfo.cs')
if ($LASTEXITCODE -ne 0) { throw "C# build failed: $LASTEXITCODE" }
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$desktopOutput = Join-Path $desktop 'LegacyMP.exe'
try {
  Copy-Item -LiteralPath $output -Destination $desktopOutput -Force -ErrorAction Stop
} catch [System.IO.IOException] {
  throw 'Close LegacyMP.exe before copying the new build to the desktop.'
}
Write-Output $desktopOutput
