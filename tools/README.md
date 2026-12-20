# Developer tools

- `run-network-tests.ps1` runs Go unit tests, race tests and static analysis.
- Launcher and Network Core build entry points are in the repository root.

Game-side Lua tests from the older public repository were not copied blindly because that public tree is stale relative to the recovered Launcher snapshot. They should be reconciled against the 0.9.1 Lua files before being reintroduced.
