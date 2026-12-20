# LegacyMP Network Core — 0.9.1

Отдельное сетевое ядро LegacyMP. Оно разрабатывается как библиотека, загружаемая непосредственно процессом WinForms Launcher через C ABI. На текущем этапе ядро ещё не подключено к игровому циклу Launcher и Lua.

## Реализовано в исходниках

- Постоянная Ed25519-идентичность LegacyMP.
- Аутентифицированный control stream на TLS 1.3.
- Локальное постоянное хранилище друзей и входящих заявок.
- Presence и операции лобби на уровне control manager.
- Игровые UDP-датаграммы AES-256-GCM с направленными ключами, производными от TLS exporter.
- Sequence numbers и replay-window для UDP.
- Обмен UDP-кандидатами через существующий аутентифицированный control stream.
- STUN RFC 5389 для определения внешнего IPv4 UDP endpoint.
- C ABI и C# P/Invoke-обёртка для .NET Framework 4.0.

## Ещё не реализовано

- libp2p и DHT discovery.
- Bootstrap/rendezvous-инфраструктура.
- Надёжный NAT traversal и relay fallback.
- Wintun, виртуальный адаптер и виртуальная адресация.
- Store-and-forward для офлайн-заявок и полноценный Presence service.
- Подключение нового ядра к MainForm, UdpBridge, RelayServer и Lua gameplay path.
- Межсетевые испытания на двух физических компьютерах.

STUN и UDP hole punching не гарантируют соединение через любой NAT. Сейчас обмен кандидатами требует уже установленного аутентифицированного TCP control connection. При симметричном NAT или строгом firewall понадобится relay.

## Тесты

Из каталога `network-core`:

```powershell
go test ./...
go test -race ./...
go vet ./...
```

Текущие интеграционные тесты используют независимые узлы на localhost. Они не подтверждают прохождение реального NAT через интернет.

## Windows DLL

Сборка DLL выполняется на Windows x64 с Go 1.23+, CGO и совместимым x64 C compiler (например, MinGW-w64 GCC). Инструкция: `BUILD_NETWORK_DLL.md`.
