# Сборка LegacyMP.exe — версия 0.9.1

Требования: Windows x64 и установленный **.NET SDK 8.0 или новее**. Одного .NET Runtime недостаточно. Для проекта `net40` пакет Reference Assemblies восстанавливается через NuGet при первом запуске.

Из корня репозитория в PowerShell выполни:

```powershell
.\BUILD_EXE.ps1
```

Для Debug-сборки:

```powershell
.\BUILD_EXE.ps1 -Configuration Debug
```

Внутренний сценарий находится в `launcher/build.ps1`. Готовый файл появится в `dist/LegacyMP.exe`, рядом будет `SHA256.txt`.

Это сборка восстановленного Launcher 0.9.1. Новый Network Core пока не подключён к живому игровому циклу `MainForm`/Lua; сборка EXE сама по себе не включает новую P2P-сеть.
