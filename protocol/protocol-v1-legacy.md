# Legacy gameplay protocol v1

Этот документ описывает исторический протокол старого Lua-клиента, восстановленного из Launcher 0.9.1. Он использует UDP и JSON; типы сообщений включают `HELLO`, `WELCOME`, `PEER_JOINED`, `PEER_LEFT`, `PEER_STATE`, `PING` и `PONG`.

Основной исходный reference: `lua/ge/extensions/btNetwork.lua` и `network-core/reference/btNetwork.lua.snapshot`.

Этот протокол остаётся совместимым с текущей восстановленной игровой реализацией. Он не является новым control protocol.
