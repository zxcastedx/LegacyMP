# LegacyMP 0.9.1

> **Статус:** предварительная версия 0.9.1. Проект предназначен для BeamNG.drive **0.14.0.5.7782**. Это независимый пользовательский мультиплеерный проект; он не является официальным продуктом BeamNG.

---

# Русский

## Назначение

LegacyMP — пользовательский мультиплеерный проект для BeamNG.drive 0.14.0.5.7782. Репозиторий содержит WinForms Launcher, игровые Lua-расширения, UI-приложения BeamNG, документацию протокола и отдельно разрабатываемое сетевое ядро.

## Состояние версии 0.9.1

- Восстановленный Launcher собирается в `LegacyMP.exe`.
- Игровая реализация использует существующий legacy host/relay-механизм (`RelayServer`/`UdpBridge` и Lua network extension).
- `network-core/` — отдельная разработка нового сетевого ядра. Она **не заменяет** текущий транспорт в игровом процессе и не должна считаться готовой VPN/P2P-сетью.
- Функции libp2p, DHT, bootstrap/rendezvous, relay fallback, Wintun, виртуальной адресации и полная интеграция с Lua/Launcher остаются задачами до версии 1.0.
- Работа через разные NAT и между физическими компьютерами должна быть проверена отдельно; локальные тесты не подтверждают такую совместимость.

## Требования

**Для запуска:**
- Windows x64.
- BeamNG.drive 0.14.0.5.7782.
- Совместимый комплект файлов LegacyMP на всех участниках сессии.

**Для сборки Launcher:**
- Windows x64.
- .NET SDK 8.0 или новее (требуется именно SDK, не только Runtime).
- Доступ к NuGet для восстановления `Microsoft.NETFramework.ReferenceAssemblies.net40` при первой сборке.

**Для сборки Network DLL:**
- Go 1.23 или новее для Windows x64.
- CGO-совместимый компилятор C x64, например MinGW-w64 GCC.

## Сборка

Открой PowerShell в корне репозитория.

Сборка Launcher:

```powershell
.\BUILD_EXE.ps1
```

Debug-сборка Launcher:

```powershell
.\BUILD_EXE.ps1 -Configuration Debug
```

Результат: `dist/LegacyMP.exe` и `dist/SHA256.txt`.

Сборка отдельной сетевой DLL:

```powershell
.\BUILD_NETWORK_DLL.ps1
```

Результат: `network-core/artifacts/windows-amd64/LegacyMP.Network.dll`. DLL не встроена автоматически в Launcher и пока не подключена к игровому циклу.

## Тестирование Network Core

Из каталога `network-core/`:

```powershell
go test ./...
go test -race ./...
go vet ./...
```

## Структура репозитория

```text
LegacyMP/
├── .github/workflows/  # CI
├── launcher/           # WinForms Launcher и его сборка
├── lua/                # Lua-расширения BeamNG
├── ui/                 # UI-приложения BeamNG
├── protocol/           # Документация сетевых протоколов
├── network-core/       # Отдельно разрабатываемое Go-ядро
├── server/             # Серверная документация/legacy-материалы
├── tools/              # Тесты и вспомогательные скрипты
├── docs/               # Аудит и заметки по восстановлению
├── BUILD_EXE.ps1       # Сборка Launcher
├── BUILD_NETWORK_DLL.ps1 # Сборка Network DLL
├── CHANGELOG.md
└── VERSION
```

## Восстановленные исходники

Часть Launcher и игровых ресурсов восстановлена из актуального пользовательского EXE с помощью ILSpy. Это декомпилированный код, а не оригинальный исходный проект. Комментарии, исходные имена локальных переменных, история разработки и часть настроек могли быть утрачены или изменены декомпилятором. См. `docs/RECOVERED_SOURCE.md`.

## Ограничения и честное описание

Версия 0.9.1 не является релизом полноценной новой сетевой платформы. Не заявляйте, что DHT, универсальный NAT traversal, relay fallback или виртуальный адаптер уже доступны: они не завершены. Не используйте Network DLL как замену legacy-транспорту без отдельной интеграции и испытаний.

## Вклад и сообщения об ошибках

Перед отправкой изменений укажите версию BeamNG, версию Windows, точные шаги воспроизведения и относящиеся к проблеме журналы. Не публикуйте приватные ключи, токены, личные IP-адреса или другие секреты. Изменения сетевого протокола сопровождайте обновлением документации в `protocol/`.

## Лицензия и права

В этом репозитории не следует предполагать наличие лицензии, если файл `LICENSE` отсутствует. Перед повторным использованием кода проверьте права на каждый компонент и зависимости. BeamNG.drive и его товарные знаки принадлежат соответствующим правообладателям.

---

# English

## Purpose

LegacyMP is a community multiplayer project for BeamNG.drive **0.14.0.5.7782**. This repository contains a WinForms launcher, BeamNG Lua extensions, in-game UI applications, protocol documentation, and a separately developed networking core. It is not an official BeamNG product.

## Version 0.9.1 status

- The recovered launcher can be built as `LegacyMP.exe`.
- The current in-game implementation still uses the legacy host/relay path (`RelayServer`/`UdpBridge` and the Lua network extension).
- `network-core/` is a separate work-in-progress networking implementation. It **does not replace** the live in-game transport and must not be described as a finished VPN or P2P network.
- libp2p, DHT, bootstrap/rendezvous, relay fallback, Wintun, virtual addressing, and full Lua/launcher integration remain work items for version 1.0.
- Cross-NAT and multi-machine internet testing must be performed separately. Local tests do not prove that these scenarios work.

## Requirements

**To run:**
- Windows x64.
- BeamNG.drive 0.14.0.5.7782.
- Matching compatible LegacyMP files on all participants.

**To build the launcher:**
- Windows x64.
- .NET SDK 8.0 or later (the SDK is required; the Runtime alone is insufficient).
- NuGet access to restore `Microsoft.NETFramework.ReferenceAssemblies.net40` on the first build.

**To build the Network DLL:**
- Go 1.23 or later for Windows x64.
- An x64 C compiler compatible with CGO, such as MinGW-w64 GCC.

## Build

Open PowerShell in the repository root.

Build the launcher:

```powershell
.\BUILD_EXE.ps1
```

Build the launcher in Debug configuration:

```powershell
.\BUILD_EXE.ps1 -Configuration Debug
```

Output: `dist/LegacyMP.exe` and `dist/SHA256.txt`.

Build the separate networking DLL:

```powershell
.\BUILD_NETWORK_DLL.ps1
```

Output: `network-core/artifacts/windows-amd64/LegacyMP.Network.dll`. The DLL is not automatically embedded in the launcher and is not yet connected to the live game-session flow.

## Network Core tests

From the `network-core/` directory:

```powershell
go test ./...
go test -race ./...
go vet ./...
```

## Repository layout

```text
LegacyMP/
├── .github/workflows/  # CI
├── launcher/           # WinForms launcher and build files
├── lua/                # BeamNG Lua extensions
├── ui/                 # BeamNG UI applications
├── protocol/           # Network protocol documentation
├── network-core/       # Separately developed Go networking core
├── server/             # Server documentation and legacy materials
├── tools/              # Tests and helper scripts
├── docs/               # Audits and recovery notes
├── BUILD_EXE.ps1       # Launcher build entry point
├── BUILD_NETWORK_DLL.ps1 # Network DLL build entry point
├── CHANGELOG.md
└── VERSION
```

## Recovered source code

Parts of the launcher and game resources were recovered from the latest user-provided executable using ILSpy. This is decompiled code, not the original source project. Comments, original local variable names, development history, and some project settings may have been lost or altered by the decompiler. See `docs/RECOVERED_SOURCE.md`.

## Limitations and accurate status

Version 0.9.1 is not a release of the completed new networking platform. Do not claim that DHT, universal NAT traversal, relay fallback, or the virtual adapter are available: these features are not finished. Do not use the Network DLL as a replacement for the legacy transport without separate integration and testing.

## Contributions and bug reports

When reporting a bug, include the BeamNG version, Windows version, exact reproduction steps, and relevant logs. Do not publish private keys, tokens, personal IP addresses, or other secrets. Changes to the network protocol must include corresponding updates under `protocol/`.

## License and rights

Do not assume this repository is licensed unless a `LICENSE` file is present. Check the rights for each component and dependency before reusing code. BeamNG.drive and its trademarks belong to their respective owners.
