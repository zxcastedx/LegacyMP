# Сборка LegacyMP Network DLL — версия 0.9.1

Требования: Windows x64, Go 1.23+ и x64 C compiler с поддержкой CGO (например, MinGW-w64 GCC). Компилятор `gcc.exe` должен быть в `PATH`, либо переменная `CC` должна указывать на совместимый компилятор.

Из корня репозитория в PowerShell выполни:

```powershell
.\BUILD_NETWORK_DLL.ps1
```

Внутренний сценарий находится в `network-core/build-windows-dll.ps1`. Результат: `network-core/artifacts/windows-amd64/LegacyMP.Network.dll` и заголовочный файл, создаваемый cgo. Это отдельная библиотека сетевого ядра; на текущем этапе она ещё не означает, что новая сеть интегрирована в игровой процесс BeamNG.
