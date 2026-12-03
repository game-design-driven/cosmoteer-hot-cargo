# Plan: Extract Inline Autotests & Split `HotCargo.Dev.dll`

## Decisions
- Single PR with clear step-by-step commits (extract inline autotests -> decouple via `Core/TestHarness` -> split `HotCargo.Dev.csproj` -> build/staging/CI/linters/spec updates) so the merge queue tests the complete split once without cross-PR sequencing hazards.
- Keep player-runtime diagnostics in `HotCargo.dll` (`src/HotCargo/Dev/`): `Invariants*`, `PauseLog`, `WorldHash` (absorbs `ObjectBitsHash` helper from `MpAutotest`), and `DesyncLog` (extracted from `MpAutotest.DesyncPatch` so playtest co-op desyncs still log `MP DESYNC` without `HotCargo.Dev.dll`).
- Move all test-only harness files (`Autotest`, `BreakdownHover`, `HashTrail`, `InvariantsAutotest`, `MpAutotest`, `MpSyncModel`, `Playthrough`, `RealInput`, `Reveal`, `Screenshot`, `SessionRulesModel`, `ShipCheckAutotest`, `ShipStatsAutotest`, `TestGalaxy`, `TestWorld`), all area `*Autotest*.cs` files, and `tests/content/**/*.cs` fixtures into `src/HotCargo.Dev/` (`HotCargo.Dev.dll`).
- Move `ClearSpotNear` (used in real gameplay by `ContentMining.SpawnMiner`) and `Teleport` into `Core/SimQueries.cs` (reading `PlanetDoodad` + `Run.Current.Test.HeatZoneTestSuns` directly so `Core` has zero dependency on `Worlds`).
- Add `Core/TestHarness.cs` as the tiny zero-dependency runtime bridge (`Active`, `GodMode`, `ExpectResync`, `RandomMissions`, `MissionsOff`, `ScavengeAloneShipId`, `OnDesync`, `CommandRunner`).
- Load `HotCargo.Dev.dll` dynamically from `Mod.Boot` (inside `StartupHook.Initialize()`, before Cosmoteer `Main()`) only when `HotCargo.Dev.dll` exists next to `HotCargo.dll`, so Cosmoteer's serializer discovers `[SerialDerivedType]` types (`HotCargoAutotest`, `HotCargoTestGalaxy`) for tests while player installs never load it.
- Keep `scripts/stage.sh` staging `HotCargo.Dev.dll` by default (supports `HOT_CARGO_NO_DEV=1`), make `scripts/deploy.sh` pass `HOT_CARGO_NO_DEV=1` for `SLOT=main`, make `scripts/slot-install.ps1` exclude `HotCargo.Dev.*` for `slot main`, and keep `scripts/package.sh` / `release.sh` / `dev-release.yml` shipping only `HotCargo.dll`.

## Steps
- [ ] Extract inline autotest blocks from `*Area.cs` and non-autotest files into dedicated `*Autotest.cs` files; drop genuinely dead per-mission commands/fields left after `#455`.
- [ ] Introduce `Core/TestHarness.cs`, move `ClearSpotNear`/`Teleport` to `Core/SimQueries.cs`, extract `Dev/DesyncLog.cs` and `WorldHash.HashObjectBits`, and remove all `HotCargo` dependencies on test-only harness types.
- [ ] Create `src/HotCargo.Dev/HotCargo.Dev.csproj`, add `InternalsVisibleTo("HotCargo.Dev")`, move test harness + all `*Autotest*.cs` + `tests/content/**/*.cs` into `HotCargo.Dev`, and add dynamic `DevBootstrap` loading in `Mod.Boot`.
- [ ] Update `scripts/stage.sh`, `scripts/deploy.sh`, `scripts/slot-install.ps1`, `scripts/ci-change-kind.sh`, `scripts/autotest-affected.sh`, `scripts/test-affected-world.sh`, `scripts/bisect-autotest.sh`, `.github/workflows/check.yml`, `tests/HotCargo.Tests/`, `tools/area-deps.txt`, linters, and `spec/17-architecture.md`.
- [ ] Verify local builds (`HotCargo`, `HotCargo.Dev`, `HotCargo.Tests`), all linters, Windows PC game tests (`AUTOTEST_SIM=0`), and player-mode startup without `HotCargo.Dev.dll`.
- [ ] Delete `PLAN.md`, mark PR ready, verify CI checks pass, and queue PR.
