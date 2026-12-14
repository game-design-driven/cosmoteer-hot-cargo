---
name: hot-cargo-testing
description: Build Hot Cargo, run unit tests, game tests and co-op tests (in the headless sim on this Mac, in CI, and on the Windows PC), and tell infrastructure failures from game failures. Use before every commit that changes code or rules, and when a test fails.
---

# Testing Hot Cargo

## Build and unit tests
- Co-op determinism lint: `python3 tools/determinism-lint.py` (seconds; CI runs it in `build`).
- Area dependency ratchet: `python3 tools/area-deps.py` (seconds; CI runs it in `build`). It fails on a new use of one area by another (spec 17, Rules).
1. Build: `dotnet build src/HotCargo/HotCargo.csproj -c Release -nologo -v quiet`.
2. Unit tests (pure math only, no game types): `cd tests/HotCargo.Tests && dotnet run`. Pure math goes in a file named `*Model.cs` with no game types; the test project picks up every such file.

## Headless game tests
- .NET 10 on a Mac: the headless sim, the unit tests and the Mac screenshot runner need the .NET 10 runtime. Harmony refuses CoreCLR 11 ("CoreCLR version 11.0.0 is not supported"). When `dotnet --list-runtimes` shows no `Microsoft.NETCore.App 10.x`, put the local copy first: `PATH="$PWD/../.state/dotnet10:$PATH" DOTNET_ROOT="$PWD/../.state/dotnet10"` (from a worktree). Never commit a path to that folder.
- Where tests run: CI runs the PR's game test set in the headless sim in the merge queue, and every test on `main` after merges (see "Before a merge"). On this Mac, run them in the headless sim (`scripts/autotest-sim.sh`, `tools/headless-sim`, `docs/headless-sim.md`). The PC runs the tests with `# runner: pc`, screenshots, and checks against the real game. Manual PC work: `hot-cargo-pc`.
- One test on the PC: `scripts/autotest.sh tests/autotest/<name>.txt [timeoutSeconds]`. It is a suite of one test (below): it takes a free headless slot on the PC (own save, settings and cache folders, no window), runs your worktree's build and the script. Exit 0 means pass.
  - The PC caches each build by a hash of its content. A build that the PC already has is not uploaded again.
  - It prints a `== timing` line: seconds for wait (slot), deploy, start (to the first script line), script and teardown.
  - Exit code 3 ("PC SUITE LINK REFUSED"): kitshn refused a PC call, because your turn was not active, or it waits for the owner's approval (the output has the /ask link). The test still runs on the PC. Collect it in an active turn, or after the approval: `scripts/pc-suite.sh wait`.
  - It prints only the lines that explain a failure. The full log stays in `../.state/logs/<worktree>/` (it survives restarts) for `HOT_CARGO_TEST_OUTPUT_HOURS` (default 24; the newest run of each worktree stays longer), and its path is in the output.
  - Each test runs once. Preserve the first log. For failures follow `hot-cargo-pr-flow`. Use a condition for readiness and a fixed wait only to test elapsed time.
- Several tests: `scripts/autotest-all.sh 400 <name> <name> mp:<coop name>`. They run in parallel as one suite, also from one worktree. The suite builds once, and every test runs that build. At the end it prints the seconds per phase (sum, median, max).
- A PC suite runs on the PC by itself (`scripts/pc-suite.sh`, PC side `scripts/pc-suite.ps1`). The Mac only starts it and collects the results, so the suite survives the end of your turn, a dropped link (kitshn shows the PC offline) and a restart of this Mac.
  - Long suite: `scripts/autotest-all.sh --detach 400 <names>` starts it and prints the suite id. `scripts/pc-suite.sh wait [id]` collects the results (without an id: the newest suite of this worktree). Run it in any later turn, as often as needed; it prints the results that it has and waits for the rest. Exit code 124: still running.
  - Short suite: run `scripts/autotest-all.sh 400 <names>` in the foreground or wait on its command session.
  - `scripts/pc-suite.sh list` shows the suites of this worktree. `scripts/pc-suite.sh stop [id]` stops one; run `wait` after it for the results of the tests that ran.
  - A suite keeps its test slots until it ends. Other worktrees see the slots as busy; an abandoned suite frees them when it ends on the PC, at the latest at its time limit.
- `scripts/autotest-affected.sh --detach` starts the PC tests as a suite (collect: `scripts/pc-suite.sh wait`) and the Mac tests in their own session (it prints the `scripts/suite-wait.sh <log>` line for them).
- headless sim (no PC): `scripts/autotest-sim.sh 400 <name> <name>` runs tests on this machine in parallel (co-op sessions too: `mp:coop-core`), same pass rule, logs in `../.state/logs/<worktree>/*.sim.log`. It needs the game files from `scripts/pull-game.sh`. Screenshots and real-time single-player checks need the PC; a test or session with the line `# runner: pc` stays there. A Mac-only failure can be a sim difference: compare with `scripts/autotest.sh` on the PC.
- A test that passes in the sim and fails on the PC: run it with frame jitter, `SIM_JITTER=1 scripts/autotest-sim.sh <name>` (another seed gives another frame pattern; `docs/headless-sim.md`). The sim then runs script lines between sim ticks like the PC does. Run a new test once with it before the push.
- The tests that your change touches: `scripts/autotest-affected.sh` (base `origin/main`). It runs tests in the headless sim on this machine, co-op sessions included, and tests with `# runner: pc` on the PC at the same time (`AUTOTEST_SIM=0`: all on the PC; `RUNNER=pc` or `RUNNER=sim` keeps one kind). A test belongs to an area when its name starts with the area folder name in lowercase (`tech-start` for `src/HotCargo/Tech`). Name new tests that way. It runs the smoke tier (`tests/TIERS.md`): each touched area runs its smoke test (the line `# tier: smoke`) and all its co-op tests; a change in Core or shared UI runs every smoke test. `AUTOTEST_TIER=full` runs every test of the touched areas. `LIST_ONLY=1` prints the list.
- A new logic rule goes in a `*Model.cs` file with a unit test. A game test checks only what needs the game (`tests/TIERS.md`).
- All tests: `scripts/autotest-all.sh 400`. A full clean pass on a clean tree writes `../.state/autotest_pass_<sha>`.
- Find the commit that broke a test: `scripts/bisect-autotest.sh <name> <good commit> [bad commit]`.
- While the player's game runs, tests use at most 4 slots (`HOT_CARGO_SLOTS_WHILE_PLAYING`; shared settings in `../.state/slots.env`), so the player keeps a smooth frame rate.
- Respect the shared sim cap even for probes and delegated tests. At zero use the PC. Wait for local runs with the command session handle.
- Game log of a slot: `SLOT=tN scripts/logs.sh`. A rules error usually shows there at load. Failed runs also save the vanilla log in their log file.
- Script commands live in `src/HotCargo.Dev/Dev/Autotest.cs` (base) and each area's `Register()`. Useful: `newgame run`, `wait s` (game seconds while a run ticks), `waitreal s`, `waitfor field op value seconds`, `heat n`, `expect field op value`, `save name`, `load name`, `godmode on`, `ev_set Enabled false` (turns random events off), `ev_pause on` (an event window pauses the game; autotests do not pause by default).
- Invariants (spec 44) run in every test: a broken rule logs `ERROR invariant <name>: <details>` and fails the test. Read the rule in `src/HotCargo/Dev/Invariants.cs` before you change it. A rule that a correct game breaks is a wrong rule; otherwise the bug needs a fix. The `Invariants.Enabled` tunable turns them off.
- `core-playthrough` plays to sector 2 without cheats (only `pt_*` commands that stand in for one click). It runs in the full suite only. Both runners reserve direct single-player waits plus 60 seconds at normal speed. Use `# timeout: <seconds>` for longer generated steps. The PC allows 150 seconds for host startup before the script budget starts.
- For `startup-timeout`, inspect deployment and the first host lines. For `script-timeout`, inspect the last command and both peers in co-op. Compare first failures and durations with `uv run tools/test_history.py` or pass directories of CI logs. Resume an interrupted wait by suite ID.
- A single-player test world has no random Hot Cargo board missions, chains, stash or courier offers (spec 1700). A test that needs them at the release odds has the line `# missions: random`. Tests that force a mission (`ms_offer`, `ms_force`, `chain_force`) need no line.
- A test reads what the game shows, not our own value source. For UI, check the vanilla widget's text or state (for example the tooltip text the game stores), and take a screenshot when the result is visual.

## Before a merge (CI)
- CI (`.github/workflows/check.yml`) runs game tests and co-op sessions in the headless sim on Linux, in up to 6 jobs of 3 sims each (`scripts/ci-sim-tests.sh`): the set of the PRs for each merge queue group, the full set for manual and three-hourly checks, and a separate twice-daily stress set. The check `game-tests` passes when every shard passed. The game test set of a PR and the full suite on `main`: CONTRIBUTING.md, Git. Each shard's job summary lists its results; the logs are an artifact (`scripts/ci-check-logs.sh` lets only text logs in).
- Not in CI: tests with the line `# runner: pc`. That one marker is the only skip of a test. `LIST_ONLY=1 RUNNER=pc scripts/autotest-affected.sh` lists the affected ones; the `game-tests` job summary of a PR lists them too. The owner runs only those the merge depends on, on the PC, and ticks the box of the PR template.
- Then `scripts/queue-pr.sh <n>` (CLAUDE.md, Git). The merge queue tests the PR on the newest `main`. When `main` moves, merge it into the branch only for a conflict or a change that the PR must adapt to.
- Game files for CI: the private repo `cosmoteer-hot-cargo-game-refs` (`Bin/`, `Data/`, `StandardMods/example_mod/`). After a game update: `scripts/pull-game.sh`, then `scripts/refresh-game-refs.sh --push`.
- A shell error before startup invalidates suite timings. Read the shard summary and the original worker output.
- The schedule and release use the latest non-skipped result per check. A newer failure supersedes a pass.
- A release tags a tested commit: `scripts/release.sh <version>` takes the newest commit on `origin/main` whose required checks and `full-suite` check all passed (`--commit <sha>` picks one), and builds the zip at that commit. No merge freeze is needed.

## Co-op tests
- Co-op tests are sessions in `tests/autotest-mp/<session>.txt`. In the headless sim: `scripts/autotest-sim.sh 400 mp:coop-core` (one session: `scripts/autotest-sim-mp.sh tests/autotest-mp/coop-core.txt`, or every sim session with `scripts/autotest-sim.sh --mp`). On the PC: `scripts/autotest-all.sh 400 mp:coop-core`, or every session with `scripts/autotest-all.sh --mp [timeout]`. Two headless instances play host and client over UDP on 127.0.0.1. The session file holds all choreography; the client follows (`client.txt`).
- Check both process exits in the sim and the report from the two logs: `scripts/coop-report.sh <host log> <client log>` (no PC calls, so it works for logs of every runner).
- Each `step <area>.<name>` reports on its own. The summary gives one reason: join failed, steps failed, desync, start world differs, state differs, PC link. A state difference names the step and the `RunState` members that differ. A start world difference (spec 1513) names the game and the parts of the world that differ.
- `as 1 <command>` runs a command in the sim as the client player. `on 1 <command>` runs it on the client's machine (its UI, its real inputs). Details: CONTRIBUTING.md, Co-op tests.
- On the Mac both processes keep the real-time clock (`SIM_REALTIME=1`): network requests and lockstep read the game clock. The headless sim can run slower than real time when the Mac is busy, so give waits that depend on crew or flight time some margin.
- Share a session only when steps need the same state. Start fresh if an earlier step leaves enemies, cargo, missions or changed settings. Use `mp_sync` for delivered inputs and `waitfor` for their effects on each machine.
- 3 players: `scripts/autotest-all.sh 400 mp3:<session>` (or `PLAYERS=3 scripts/autotest-mp.sh ...`). It needs 3 slots, so run one at a time. Every client follows; `on 1` and `as 1` address the first client. `mpstart {PLAYERS}` starts with the player count, and a line that starts with `@3p ` or `@2p ` runs only with that count.
- Frame and tick cost of Hot Cargo code: `selfprof on|reset|report <label>` (test `telemetry-stress`, session `coop-stress`). Headless slots draw nothing, so `frameprof on|report <label>` calls the draw-time hooks once per frame and logs time and bytes per frame.

## Reproduction and coverage

- Read `uv run tools/reliability.py ../.state/test-history` for recurring failures and slowdowns. Save the original history and logs. Check the revision before interpreting a change in pass rate.
- From a clean matching checkout, use `uv run tools/test_history.py --replay FILE.history.txt` to inspect the original selection. Add `--execute` for a separate diagnostic sample. A replay cannot clear the first result.
- Use `uv run tools/test_audit.py --json` to find the checks that cite a requirement. Review shared steps for leftover ships, cargo, missions and settings. Use `uv run tools/content-coverage.py LOGS` for observed content paths.

## Infrastructure failures
- After a change to the slot locks in `scripts/autotest-lib.sh`, run `scripts/test-slot-locks.sh`: dummy takers on this Mac, in their own lock folder (no PC, no game).
- After a change to `pc` in `scripts/pc.sh`, `scripts/pc-suite.sh` or the suite locks, run `scripts/test-pc-suite.sh` (CI runs it in `build`): a stand-in answers the PC calls, so it needs no PC. A change to `scripts/pc-suite.ps1` needs a real run on the PC. After a change to `pc` or a kitshn update, run `scripts/check-pc-link.sh`: it checks the link on the real PC and starts no game.
Check the first cause before you repeat any work.
- For a dropped link or a refusal during a suite, resume with `scripts/pc-suite.sh wait <id>`. The PC keeps the result.
- For an offline PC, failed upload or memory refusal, confirm the fault in the deploy log. Fix it before a new start.
- A deadline, missing log or early exit needs investigation. Check the worker, deploy, game and process logs.
A game failure shows `CHECK FAILED`, `ERROR` or `MP DESYNC` in the log.

Odd rsync, git or install errors on the Mac: check the free disk space first (`df -h /System/Volumes/Data`). Reason: the disk ran full twice from test output and run copies.

## Rules
- The PC is shared with other agents and with a person. Use only the scripts. They never take focus.
- Do not change PC settings, files or saves except through the scripts.
