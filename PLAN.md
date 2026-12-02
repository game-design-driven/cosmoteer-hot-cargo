# Plan: Synchronous `mp_sync` co-op barrier command

## Decisions
- Put the pure barrier state machine in `src/HotCargo/Dev/MpSyncModel.cs` (no game types) so `tests/HotCargo.Tests` tests it directly with xUnit.
- Implement `mp_sync` strictly inside `src/HotCargo/Dev/MpAutotest.cs` (registering `mp_sync`, `mpsync_hit`, `mpsync_ack` in `MpAutotest.AddCommands()`) with zero edits to `Dev/Autotest.cs` or `tests/autotest-mp/*.txt` to avoid conflicting with PR #455.
- Track participating machines by `MessengerID` (`GameRoot.HumanPlayersByID.Keys`), not player index, so 2p, 3p+, and `mpshare` (two machines sharing player index 0) all work.
- Drain client acks in `App.Director.FrameEnded` (outside `Autotest.RunInSim` so `SimInputPatch` does not intercept `EnqueueInput`) keyed by `(GameRoot, barrierId)` so acks never leak across restarts/resyncs.

## Steps
1. Add `src/HotCargo/Dev/MpSyncModel.cs` and `tests/HotCargo.Tests/MpSyncModelTests.cs`.
2. Implement `mp_sync` (`mpsync_hit` / `mpsync_ack` + `FrameEnded` flush) in `src/HotCargo/Dev/MpAutotest.cs` and document it in `CONTRIBUTING.md`.
3. Build, run unit tests, run linters, and verify `mp_sync` end-to-end in a real 2-process headless co-op run on macOS (`scripts/autotest-sim-mp.sh`).
4. Delete `PLAN.md`, verify PR checks pass, and queue PR.
