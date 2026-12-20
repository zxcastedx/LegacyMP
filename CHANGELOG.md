# Changelog

## 0.9.1 — 2026-12-20

- Единая версия продукта `0.9.1` в Launcher, Assembly metadata, Lua module и BeamNG UI manifests.
- Восстановленные исходники Launcher разложены по структуре репозитория.
- WinForms project теперь встраивает Lua и UI ресурсы непосредственно из `lua/` и `ui/`.
- Добавлен отдельный `network-core/` с Go source, C ABI и .NET Framework-compatible wrapper.
- Добавлены инструкции сборки Launcher EXE и Windows x64 Network DLL.
- Добавлена документация по legacy и новому протоколам, интеграции и тестам.

## Текущие ограничения

Новый Network Core ещё не включён в активный игровой session flow. DHT, relay fallback, Wintun и end-to-end испытания через разные сети остаются задачами до 1.0.
