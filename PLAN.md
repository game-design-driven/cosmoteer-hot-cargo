# Plan: CI escalation, autotest-affected fixes, and scripts cleanup

## Decisions
- Escalate shared test/runtime infrastructure (`Dev/TestWorld*`, `Dev/TestGalaxy*`, `Dev/Autotest*`, `Dev/MpAutotest*`, `Dev/Invariants*`, `Core/*`, `Content/*`, mod entry files) to `harness` in `scripts/ci-change-kind.sh` so the merge queue runs the full CI suite (all shards, `FULL yes`).
- Also escalate `Dev/TestWorld*` and `Dev/TestGalaxy*` to `WORLD=yes` in `scripts/autotest-affected.sh` so local runs at every tier cover the full suite.
- Fix `add_area` in `scripts/autotest-affected.sh` to evaluate `smoke_only` separately for sim vs PC tests (so `# runner: pc` smoke tests never hide sim tests in `Telemetry`, `Diplomacy`, `Onboarding`), and add area prefix aliases (`storyteller -> story`, `scavenge -> scavengers`, `stash -> content-stash`, `cut/weld -> edit`, `missions -> mechanics`).
- On macOS, print explicit Mac-vs-PC routing and a clear warning before sending tests to the shared Windows PC, and stream PC output live when no Mac tests run in parallel.
- Consolidate `scripts/autotest-mp-all.sh` into `scripts/autotest-all.sh --mp` (and `scripts/autotest-sim.sh --mp`) and remove dead `scripts/keep-installed.sh`, updating all references.

## Steps
1. Update `scripts/ci-change-kind.sh` and `scripts/autotest-affected.sh`.
2. Add `--mp` to `scripts/autotest-all.sh` and `scripts/autotest-sim.sh`, remove `scripts/autotest-mp-all.sh` and `scripts/keep-installed.sh`, update docs/skills/comments.
3. Expand `scripts/test-affected-world.sh` and run all shell tests, rule checks, unit tests, and Mac sim sanity check.
4. Remove `PLAN.md`, mark PR ready, verify checks pass, and queue.
