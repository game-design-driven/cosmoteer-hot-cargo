# Plan: Split co-op mega-sessions, add co-op script linter, drop redundant tests

## Steps

1. Add `tools/coop-script-lint.py` (stdlib-only Python, `--check-self`), wire into `scripts/check-rules.sh` and `.github/workflows/check.yml` (`build` job).
   - Rules on `tests/autotest-mp/*.txt` (skip `client.txt`):
     (a) `mphost`, `mpstart`, `end`, and `mp shieldplayers on` (or `noshield <reason>`) before first `step`.
     (b) Flag bare `wait <n>` (or `on <p> wait <n>`) directly after `mp `/`as `/`on `, suggesting `mp_sync` or `waitfor`, with `# lint: <reason>` opt-out.
     (c) Cap at 3 steps and 120 command lines per session (`# lint: <reason>` exception for the 1 short multi-step smoke session `coop-core.txt`).
     (d) Validate every `step <area>.<name>` prefix against real lowercase area folders in `src/HotCargo/` plus `autotest-affected.sh` aliases (`story`, `scavengers`, `edit`, `mechanics`).
2. Split `coop-core.txt`, `coop-economy.txt`, and `coop-combat.txt` (and move `events.*` out of `coop-friendly.txt`) into small, isolated 1–3 step sessions using `mp_sync`, keeping `coop-core.txt` as the 1 short multi-step `# tier: smoke` session (tunables -> heat -> hunters -> capture -> resync -> save/load).
3. Update `SESSION_WEIGHT` (6 -> 3) in `scripts/ci-test-set.sh` and update `tests/TIERS.md`.
4. Audit and drop clearly redundant single-player tests (`worlds-save`, `mechanics-claim-leave`, `missions-mayday-run`, `events-tow-carrier`, `mechanics-listening-follow`), preserving full spec/contract coverage.
5. Verify all new/modified co-op sessions on the Windows PC (never Mac sim) + run `coop-script-lint.py`, `check-rules.sh`, `test-affected-world.sh`, `test-coop-report.sh`, `test-pc-suite.sh`, `HotCargo.Tests`.
6. Delete `PLAN.md`, mark PR ready, wait for PR checks, and queue with `scripts/queue-pr.sh`.
