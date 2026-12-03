# Plan: Fix base-layer area dependency leaks (`Core`, `Ui`, `Ux`)

## Design decisions

- **Core upward leaks (`Core -> Missions, RunModes, Scaling, Tactics` -> 0):**
  - Replace hardcoded feature tunables checks in `Core/TunablesFile.Validate` with `TunablesFile.Validators` registered by each owning area in `*Area.Register()`, keeping only `Heat` checks in `Core/TunablesFile.cs`. Call `Core.TunablesDefaults.Validate()` in `Mod.Boot` after `Areas` register so all validators check defaults at boot.
  - Replace `Core/Run.cs`'s direct `RunModes` call in `HeatMultiplierTerms` with `Run.Hooks.HeatMultiplierTerms`, registered by `RunModesArea.Register()`.
  - Move `RunState.EnemyScale` from `Core/RunState.cs` into `Scaling/ScalingHub.cs` (`partial class RunState`), matching every other area's `*Hub.cs`.
  - Validate `Storyteller.Impact` combat levels directly against vanilla `GameApp.Rules.CareerMode.CombatDifficultyLevels` in `StorytellerArea.Register()` so `Storyteller` does not gain an edge to `RunModes`.
- **`Ui/` vs `Ux/` layering (`Ui -> *`: 8 -> 0; `* -> Ux`: 31 -> 0):**
  - Keep `Ui/` as the dependency-free shared base (`SHARED`) and `Ux/` as a pure top-level presentation area (in-degree 0, zero cycles).
  - Move pure shared UI helpers from `Ux/` to `Ui/`: `UxKit.cs` (with `LiveText`, plus `UxKit.Banner` from `ShipAlerts` and `UxKit.StripXml`), `UxTunables.cs`, `UxHub.cs`, `TipCache.cs`, `BreakdownText.cs`, `BreakdownTextModel.cs`, and pure `MissionTitle` helpers (keeping the two UX Harmony patches in `Ux/MissionTitlePatches.cs`). Move autotest `Screenshot.cs` to `Dev/Screenshot.cs`.
  - Decouple `Ui/CommsHail.cs`, `Ui/HeatPanel.cs`, `Ui/Overlay.cs`, and `Ui/RunEndUi.cs` from feature areas (`Contracts`, `MultiChoice`, `Pursuit`, `RunModes`, `RunRecord`, `SharedChoice`, `Tech`) via registered hooks on those classes (`CommsHail` draft/shared bridges, `HeatPanel.Created`/`OutageDisplay`/`HeatRateTerms`/`ContractsLine`/`TechDisplay`, `Overlay.ContractTrail`/`TechValue`, `RunEndUi.IntroExtraLines`/`WinExtraLines`/`EndScreenBody`).
  - Add `Run.Hooks.IsChainMission` (registered by `ChainsArea`) for `SettleArea` so zero areas depend on `Ux`.
- **Ratchet `tools/area-deps.txt`:**
  - Remove all eliminated edges and verify `python3 tools/area-deps.py` passes cleanly.

## Steps

1. Remove all `Core -> Feature` dependencies (`TunablesFile.Validators`, `Run.Hooks.HeatMultiplierTerms`, `Scaling/ScalingHub.cs`).
2. Move pure shared UI/Dev helpers (`UxKit`, `UxTunables`, `UxHub`, `TipCache`, `BreakdownText*`, `MissionTitle` helpers, `Screenshot`) into `Ui/` and `Dev/`.
3. Decouple `Ui/CommsHail.cs`, `Ui/HeatPanel.cs`, `Ui/Overlay.cs`, `Ui/RunEndUi.cs`, and `SettleArea` via area-registered hooks.
4. Ratchet `tools/area-deps.txt`, update `UX.md` and `spec/17-architecture.md`, and verify build + unit tests + all repo linters.
5. Run affected game & co-op tests on the Windows PC (`AUTOTEST_SIM=0`), delete `PLAN.md`, mark PR ready, verify CI checks, and queue with `scripts/queue-pr.sh`.
