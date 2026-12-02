# Plan: Fix Jumps determinism/state leaks and remove Core Mod.ModRoot runtime writes

## Design decisions
- `Factions/Jumps.cs`: extract pure jump wait/kind state machine into `Factions/JumpModel.cs` (`JumpState`), keyed per `Run` via `ConditionalWeakTable<Run, JumpState>` and reset on `Run.Hooks.GameStarted`. Replace `async void WaitThenJump` (`await NetManager.UntilTick()`) with deterministic ticking inside `Run.Hooks.Tick`. Stop intercepting save-blocked jumps when `run.State.Result != RunResult.Running` (matches spec 661 and avoids stalling after win when `Run.Hooks.Tick` no longer fires).
- `Core/ShipDesigns.cs`: move generated `.ship.png` files out of `Mod.ModRoot/csharp/designs` into `Paths.RootSavePath/HotCargo/designs`, writing each design atomically (skip if identical bytes; temp file + atomic move; no recursive delete across processes). Parse the generated `Ships` list in memory via `new OTFile(new StringReader(rulesText))` instead of writing `ships.rules`.
- `Core/TunablesDefaults.cs` + `Mod.cs`: split boot-time defaults validation (`TunablesDefaults.Validate()`) from writing `tunables.defaults.rules`. Write `tunables.defaults.rules` atomically into `Paths.RootSavePath/HotCargo/tunables.defaults.rules` after `Assets.ApplyPostLoadMods` (once `Cosmoteer.Paths` is initialized) instead of `Mod.ModRoot` during `Mod.Boot()`.
- `Core/TunablesFile.cs`: keep `Mod.ModRoot/tunables.rules` for writable installs (matching existing scripts/installers), write atomically, and fall back to `Paths.RootSavePath/HotCargo/tunables.rules` on `UnauthorizedAccessException` so read-only installs (e.g., Steam Workshop) can still save settings in-game.
- Read-only audit of mutable static fields across sim areas: report in `FINAL REPORT` with grouping and lint ratchet proposal (no edits to `Missions/`, `Events/`, `tools/`, `scripts/`, or `spec/`).

## Steps
- [ ] Fix `src/HotCargo/Factions/Jumps.cs` + extract `src/HotCargo/Factions/JumpModel.cs` + add unit tests in `tests/HotCargo.Tests/`
- [ ] Remove runtime writes into `Mod.ModRoot` in `src/HotCargo/Core/ShipDesigns.cs`, `src/HotCargo/Core/TunablesDefaults.cs`, `src/HotCargo/Mod.cs`, and harden `src/HotCargo/Core/TunablesFile.cs`
- [ ] Audit mutable static fields across sim areas (read-only) and design lint ratchet
- [ ] Run unit tests, determinism/area-deps/rules checks, and affected headless sim & co-op tests
- [ ] Delete `PLAN.md`, mark PR ready, verify CI passes, and queue with `scripts/queue-pr.sh`
