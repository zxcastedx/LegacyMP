# Recovered LegacyMP source notes

The current source package was prepared from the user's ILSpy export archive `555.zip`, which contains 44 files including decompiled C# launcher classes, embedded Lua modules, UI HTML/JavaScript/JSON resources, project metadata and icon assets.

The repository layout now places these files under `launcher/`, `lua/` and `ui/`. The WinForms project embeds the Lua and UI files from those repository paths at build time.

This is decompiled/reconstructed source, not the original deleted Visual Studio project. Comments, local variable names, formatting and some project metadata may differ from the original source. The public GitHub tree was used only as a directory-layout reference; stale public source files were not substituted for the recovered current executable export.

The reference Lua module is retained to document the legacy gameplay protocol and migration surface. Its product version label is normalized to 0.9.1 in this source package; its wire protocol remains version 1.
