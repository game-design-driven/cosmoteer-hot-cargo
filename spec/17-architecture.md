## 17. Architecture

```
mod/                       rules content; scripts/assemble-mod.sh builds mod.rules and strings from it
  mod.header.rules         mod header
  tunables.rules           changed tunables only (live reload)
  <area>/                  one folder for each area, named like its src/HotCargo folder in lowercase
  <area>/actions.rules     the Actions of each area
  <area>/strings.en.rules  the strings of each area
  missions/mechanics/      Helion Ore, its asteroids, Prototype Core, the miner AI
  tactics/ai_hunter.rules  hunter AI (HotCargoHunter)
  tactics/ai_vanilla.rules enemy AI modules and tactics that actions.rules appends to the vanilla combat AIs
src/HotCargo.Loader/       startup hook entry point, assembly resolve
src/HotCargo/
  Mod.cs                   Harmony setup, area registration, optional dynamic load of HotCargo.Dev.dll
  Core/                    Run, RunState (save), Tunables, TunablesFile (live reload, validation), HeatModel,
                           CareerPatches (lifecycle), Activation (requirement 63), Errors, SimQueries, ShipOrders, ToolkitHooks, ShipBuilder, ShipDesigns (spec 76), ShipCheck, DebugKeys, TestHarness (runtime bridge to HotCargo.Dev)
  <Area>/                  one folder for each area: <Area>Area.Register, <Area>Hub.cs (its Tunables and RunState fields), tunables, patches
  Ai/                      enemy AI behaviors (flee, call, regroup, focus, counter kiting, learned reports) and personalities; TacticsArea registers it, Tactics tunables
  ShipAi/                  player ship tactics: model (ShipAiModel), per-ship state and save hooks (ShipTactics), sim controller, MP input, editor
  Autonomy/                autonomous ships (section 45): Computer manning and ownership, Funnel, cargo and trade (AutonomyModel, AutonomyWorld)
  Scavenge/                scavenging (section 56): the age check, the shared find, salvage, collect and sell steps (Scavenger), the HcScavenge AI module
  Storyteller/             the storyteller (section 62): adapt minutes from time and losses, the pressure on hunter waves (StorytellerModel)
  Pursuit/                 the Pursuit director: wave ramp, fleet factor, big event pacer (Pacer), reporting scout, relay blockade, network outage, hacker
  Settle/                  missions left behind (section 78): the abandon in a past sector, the news, the late pay (SettleModel)
  Debt/                    debt (section 55): loans, interest, collectors, the hostile lender, the comms pages and shared choice domain
  RunRecord/               run record (section 49): past runs in the save folder, rows in the career log tab and the Past Runs window of the main menu
  Debris/                  debris decay (section 50): old loose junk glows, then burns up (DebrisModel, DebrisGlow)
  Breach/                  crew breach (section 61): crew with no airlock into their ship cut one (BreachModel)
  Cut/                     cut ships apart (section 70): the Cut build tool, cut orders, crew jobs, the split and the design trim (CutModel)
  Thieves/                 pirate thieves (section 63): thief ships (ThiefShip), the cargo trigger, collect and flee (Thieves, ThievesModel), the HcThief and HcRob AI modules
  Friendly/                friendly encounters (section 54): the outcome effects of friendly ship pages (join, and later ones)
  Content/                 mission content (section 77): the game ID types and their check, the loader and checks (ContentCheckModel), the binding and board offers (ContentRuntime), the step objective (ContentObjective), the public API in Content/Api
  Ui/                      shared UI base: widgets (CenterPanel, ChoiceButton, FlatButton, OptionRows, SliderRow, HudStack), helpers (UxKit, UxTunables, BreakdownText, TipCache, MissionTitle), CommsHail, overlay, heat panel, run intro and end panels (feature areas plug in through registered hooks)
  Dev/                     always-on diagnostics (Invariants, WorldHash, DesyncLog, PauseLog)
  Telemetry/               session telemetry files (TELEMETRY.md); read-only hooks and patches
src/HotCargo.Dev/          test-only assembly (HotCargo.Dev.dll): DevBootstrap, autotest harness (Autotest, MpAutotest, TestWorld, TestGalaxy, Playthrough, RealInput, Reveal, Screenshot), per-area *Autotest.cs modules, and tests/content/ fixtures. Loaded dynamically by Mod.Boot only when present next to HotCargo.dll; never shipped to players.
tests/HotCargo.Tests/      fast unit tests for the pure model files
tests/autotest/            game tests that scripts/autotest.sh runs on the PC and scripts/autotest-sim.sh runs in the headless sim
scripts/                   pull-game, stage, deploy, run, stop, logs, autotest, pc-suite (PC tests as a suite that the PC runs by itself), autotest-sim, pull-telemetry, release
tools/headless-sim/             headless host that runs the game loop and autotests on the Mac (docs/headless-sim.md)
tools/telemetry/           telemetry analysis (uv project): markdown and HTML reports
```

Rules:

- The model files (`*Model.cs`, for example `HeatModel`) have no game types, so that they are testable on the Mac without the game.
- Patches stay thin. They call into the mod classes.
- Logging never throws. `Log.Info` and `Log.Error` run inside the catch of every `Errors.Guard`, so a throw there ends the game. A line that the disk refuses (full disk, locked file) is lost, and the next line that writes says how many were lost.
- One tunables record type. The overlay and the code read the same values.
- Plan, then apply. Code that changes several things in one step (ship parts, run state, money) checks every condition first and changes nothing until all hold. Reason: `Errors.Guard` keeps the game alive when a step throws, so a step that throws between two changes leaves a half-done state (issue 347: a weld merge). An exception in a test is an ERROR line and fails the test.
- A failed sim step rests. When the body of an `Errors.Guard` throws inside a sim phase (spec 1009) on the main thread, that place does not run again for `Debug.FailedStepRestSeconds` (60) game seconds, then it tries again. The rest is run state (`RunState.RestingSteps`), so every co-op machine skips the same ticks, also after a join or a load. Frame code (UI callbacks) never rests. The overlay shows the error and the rest. Test `core-errors`. Limit: the failed call itself is not undone.
- Every sim event handler runs inside a guard. Vanilla raises its sim events with no catch (`EventHub.OnTick` from `SimRoot.FixedUpdate`), so a throw in a handler ends the game. Mod code subscribes to an `EventHub` event, a target ship's `Killed`, `GameRoot.SwitchedSimulation`, the mission list and the sim's ships and crew only through `Errors.Guarded`, and keeps the result in a field to unsubscribe it. A handler that guards each of its own steps (`Run.OnTick`: `State.GameSeconds` must count on, or no rest ends) carries the comment `// guard: <reason>`. Telemetry handlers are local (`local: true`): they never rest, because a rest is run state and telemetry can fail on one co-op machine only. The unit test `SimEventGuardRuleTests` fails on any other subscription. Test code (`*Autotest*.cs`) is out of the rule.
- Every AI module of the mod runs inside the same guard. Vanilla calls the strategy and tactics modules from `ShipAI.FixedUpdate` with no catch. `Core/AiModuleGuard.cs` patches every override in the mod of an abstract bool method of `AIStrategyModule` or `AITacticsModule` (`OnAITick`, `UpdateAttackAngle`, `UpdateAttackRadiusAndRotation`). A module that throws reports once, returns false (the next module of the ship decides, often a vanilla one), and rests like a failed sim step.
- Mod code that vanilla calls on a `FastParallel` worker thread (`CareerSimModeManager.AllowResourceTrade` from crew jobs) runs in a guard: a throw there comes back on the main thread as an `AggregateException` and ends the game. Such code only reads sim state. A worker-thread guard never rests.
- A ship that mod code removes at the end of a step goes through `SimQueries.RemoveLater`: two paths can queue the same ship in one tick, and vanilla `Remove` throws for a ship that is gone.
- Areas talk through `Run.Hooks` and events in `Core`. `Core`, `Ui` and `Dev` are the base of every area. Every other use of one area by another is an edge in `tools/area-deps.txt`. `tools/area-deps.py` (CI `build` and `pr-text`) fails when the code has an edge that the file does not list, or the file lists an edge that is gone. A new edge needs a reason in the file and in the PR's Decisions block. The ship tools (Cut, Weld, ShipAi, Autonomy) use only each other: they ask the other areas through `Core/ToolkitHooks.cs` (run facts, protected ships, excluded cargo, station refusals). The edges of 2026-11-26 are known, not approved: the largest are ShipAi to Autonomy and Events to Missions, Tech and MultiChoice.
- A vanilla crash that a Hot Cargo feature can reach gets a guard in `Core/VanillaGuards.cs`: a Harmony patch with a narrow target that skips the call that crashes, a comment that names the vanilla method and the cause, a game test, and a report through `Errors` when it triggers. The report is an ERROR line, so a test whose code reaches the guard fails: the cause is still a bug. Guards: the grid search start (`AStarGridPathfinder.FindAllNodeDistancePairs`: a start outside the grid crashed the game, for example a crew job with a search origin far from the walkable tiles), and the homeless destination (`HomelessJob.GetDestination`: a homeless crew member that the game does not cull, on a part with no crew path, made a random pick from an empty list, issue 350; the guard keeps the crew member on its part). Test `core-vanilla-guards`.
