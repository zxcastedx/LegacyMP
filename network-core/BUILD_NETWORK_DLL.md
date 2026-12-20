# Building LegacyMP.Network.dll (Windows x64)

Requirements:

- Go 1.23 or newer, Windows amd64.
- CGO enabled.
- x64 MinGW-w64 GCC available as `gcc` on PATH (or set `CC` to its full path).

Run from this directory in PowerShell:

```powershell
$env:GOOS = 'windows'
$env:GOARCH = 'amd64'
$env:CGO_ENABLED = '1'
# Optional if gcc is not on PATH:
# $env:CC = 'C:\msys64\mingw64\bin\gcc.exe'
New-Item -ItemType Directory -Force .\artifacts\windows-amd64 | Out-Null
go build -buildmode=c-shared -o .\artifacts\windows-amd64\LegacyMP.Network.dll .\cmd\legacympdll
```

The command also emits `LegacyMP.Network.h` beside the DLL. Copy the DLL next
to `LegacyMP.exe` before testing P/Invoke. Do not copy the Linux `.so` into a
Windows installation. If `gcc` is missing, install an x64 MinGW-w64 toolchain
first. The launcher remains independent of this DLL until the integration step
is explicitly enabled.

This is a build recipe, not a claim that the Windows DLL has already been
compiled or tested in this environment.
