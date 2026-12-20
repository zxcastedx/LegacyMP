# LegacyMP protocols

Протоколы игры и сетевого control plane имеют независимые номера. Версия продукта — **0.9.1**; это не означает, что номер wire protocol также равен 0.9.1.

- `protocol-v1-legacy.md` — краткая справка о старом UDP/JSON обмене Lua-клиента.
- `protocol-v2.md` — текущие типы control messages и encrypted UDP data plane в новом Network Core.

Новая реализация пока не переключена в Launcher, поэтому старый игровой протокол остаётся активным в восстановленной сборке.
