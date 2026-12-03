# Plan: Fix leaky per-run statics, centralize `TestOverrides` on `Run`, and add `tools/static-state-lint.py`

## Steps
1. Fix Priority 1 gameplay/co-op static leaks:
   - `Missions/MissionMarkers.cs`: guard `OfferRemoved` by `ReferenceEquals(m.Game, run.Game)`, reset `Withdrawn` and detach/reattach `_watched` on `Run.Hooks.GameStarted`.
   - `MultiChoice/DraftSender.cs`: scope `Pending` and `LastSend` per `Run` via `ConditionalWeakTable<Run, ...>` so stale slider packets never flush into a loaded/restarted run.
   - `Factions/AllyPeace.cs`: clear `_current` on `Run.Hooks.GameStarted` (in addition to `RunEnded`).
   - `Journey/Lockdown.cs`: clear `_closedArrival` and `_view` on `Run.Hooks.GameStarted`.
   - `Tech/LeftBehind.cs`: clear `_leftFrom` on `Run.Hooks.GameStarted`.
   - `Chains/ChainRunner.cs`: detach stale `_watched` and attach to `run.Mode.Missions` on `Run.Hooks.GameStarted`.
   - `Events/HandOverObjective.cs`: detach stale `_watched` and attach to `run.Mode.Missions` on `Run.Hooks.GameStarted`.
2. Fix Priority 2 UI/alert static leaks surviving load/restart:
   - `Weld/WeldArea.cs`: clear `Welded` on `Run.Hooks.GameStarted`.
   - `SharedChoice/Presence.cs`: clear `Remote`, `_want`, `_sent`, timestamps, and stale RPC bindings on `Run.Hooks.GameStarted`.
   - `SharedChoice/ListenIn.cs`: clear `_bar`, `_barGame`, `_shown`, `_next`, `_restore` on `Run.Hooks.GameStarted`.
   - `Tech/TechDecay.cs`: reset `_wasExposed` on `Run.Hooks.GameStarted`.
   - `Tech/VaultDrop.cs`: clear `_last` on `Run.Hooks.GameStarted`.
   - `Events/EventDialog.cs`: reset `_open`, `_run`, `_resultShown`, `_pausedByUs`, `_broken` on `Run.Hooks.GameStarted`.
   - Reset other per-run transient caches/timers on `Run.Hooks.GameStarted` (`Pursuit/Outage.LastBlockedShownAt`, `Onboarding/Hints._nextCheck`, `Worlds/HeatZone._next`, `Events/EventsChoiceDomain._next`, `RunModes/Ironman._handled`, `SharedChoice/SharedChoices.LastDecision`, `Content/ContentObjective.LastCreated`).
3. Centralize run-scoped test-override statics onto `Run.TestOverrides` in `src/HotCargo/Core/Run.cs` (using area-neutral types so `Core` adds zero new `area-deps` edges), auto-reset on `GameStarted` (new `Run` instance) and at `Autotest` step boundaries (`CloseStep` and `mpstep`).
4. Add `tools/static-state-lint.py` (stdlib-only, with `--check-self`), annotate legitimate process-lifetime caches/registries/autotest fields inline with `// static-state: <reason>`, and wire it into `.github/workflows/check.yml` (`build` job) and `scripts/check-rules.sh`.
5. Add unit tests for `TestOverrides` in `tests/HotCargo.Tests/` (pure model/helper or verify `--check-self`), run build, unit tests, all linters, and affected Windows PC tests (`AUTOTEST_SIM=0`).
6. Delete `PLAN.md`, mark PR ready, verify CI passes, and queue.

## Decisions
- Keep `ContentRuntime.AlwaysOffer` and `NewGameCheck.Off` as session-scoped toggles outside `Run.TestOverrides`: `tests/autotest/content-pass.txt` sets `ms_always on` before `save`/`load` and relies on it persisting across `load`, and `newgamecheck off` runs before a `Run` exists.
- Keep `Core/TunablesFile.cs` excluded from `static-state-lint.py` (alongside `Log.cs` and `StartupHook.cs`) as host file-watcher state, avoiding edits to `Core/TunablesFile.cs`.
- Split `TestOverrides.Reset()` (all overrides, called on `CloseStep`) and `TestOverrides.ResetSim()` (sim-affecting overrides only, called on `mpstep`) so host-local frame commands like `selfprof on` immediately after `step` in co-op tests are not clobbered when `mpstep` executes ticks later.
