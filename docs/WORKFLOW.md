# Development workflow

This page is the map of how Hot Cargo is built: who works, where, and how a change reaches the player. It links to the detailed docs and skills and does not repeat them.

Each section has two parts:

- **Generic**: the pattern. It works for any project with parallel coding agents, a GitHub merge queue and tests that need a real machine.
- **Hot Cargo**: the parts that depend on this mod, Cosmoteer or the Windows PC.

## Overview

```
coordinator thread ── briefs ──► one agent per area (own worktree, own branch)
                                   │ local tests (unit, headless sim, PC)
                                   ▼
                                 PR ── CI on the PR: build, unit tests, spec numbers, test set check
                                   │ scripts/queue-pr.sh <n>
                                   ▼
                                 merge queue ── the PR's game test set in the headless sim
                                   ▼
                                 main ── full suite (safety net) ── release ── install into the player's game
```

## Agents and areas

Generic:
- A coordinator thread briefs the agents, watches them, judges failures and does the work that needs the player's machine. Rules and reasons: `.claude/skills/hot-cargo-coordinate/SKILL.md`.
- One agent owns one area and has a queue of its features. Two agents never work on features that touch the same files.
- Each agent saves its progress so that a restart loses nothing: a `PLAN.md` on its branch, a draft PR with a checklist, a push after each step that builds (`CLAUDE.md`, Agents).
- An agent ends with one message that starts with `FINAL REPORT`.
- Procedures live in skills (`.claude/skills/`). `CLAUDE.md` lists them. A skill gives the order of steps and links to the doc that holds the rules.

Hot Cargo:
- Beta: each run is a new save. Breaking old saves is fine. Agents write no save migration and no old-save compatibility code, and a PR does not list a save break as a risk (`CLAUDE.md`, Agents).
- An area is a folder `src/HotCargo/<Area>/` and `mod/<area>/` with its own entry point, tunables and rules (`CONTRIBUTING.md`, Layout; skill `hot-cargo-new-area`). Areas own separate files, so parallel work rarely edits the same file.
- The agents run as Claude threads in T3 Code. PC calls go through kitshn as the calling thread and work only while that thread has an active turn (`CLAUDE.md`, Agents). Game tests run on the PC by themselves and need the link only for their start and for the results (`scripts/pc-suite.sh`).

## Branches and worktrees

Generic:
- The clone is a container folder: `.bare/` (the git repository), `_shared/` (local files that every worktree links), and one folder for each branch.
- Each agent works only in its own worktree: `git --git-dir ../.bare worktree add ../<name> -b <type>/<name> origin/main`.
- Branch names and commits use conventional commits (`feat/`, `fix/`, `docs/`, `ci/`, `test/`). Never credit an AI, a model or a tool.
- Local state that is not code lives next to `.bare/`, outside git:

| Folder | Holds |
|---|---|
| `.state/logs/<worktree>/` | full test logs |
| `.state/suites/` | logs of detached Mac runs (`scripts/detach.sh`) |
| `.state/player-hold` | the player hold (see "The player's machine") |
| `.state/installed_sha` | the commit in the player's game |
| `.state/slots.env` | the number of PC test slots |

Hot Cargo:
- `.game/` holds the game files and the decompiled game (`scripts/pull-game.sh`). `.game-refs/` is the clone of the private game files repository for CI (`scripts/refresh-game-refs.sh`). `.telemetry/` holds pulled telemetry.
- `_shared/scripts/pc.local.sh` names the PC (`PC_MACHINE`).
- The `play` worktree is a detached checkout of `origin/main` for installs (`scripts/install-player.sh`).

## PR flow and the merge queue

Generic:
- Every change goes through a PR. Nobody pushes to `main`.
- The agent that owns a PR merges it: mark it ready, then `scripts/queue-pr.sh <n>` (auto-merge, and the queue entry if `gh pr merge --auto` adds none). Never bypass required checks.
- `main` has a GitHub merge queue. It tests each PR on top of the newest `main` and the PRs ahead of it. A PR does not have to be up to date with `main`.
- `main` gets one merge commit for each PR, titled with the PR title. Read the history with `git log --first-parent --oneline`. Squash merges are off, because they broke stacked branches.
- PR text starts with 🤖, stays short, and shows images of visible changes.
- Steps, failures and queue traps: skill `hot-cargo-pr-flow`. Rules: `CONTRIBUTING.md`, Git.

Hot Cargo:
- Required checks: `build`, `spec-numbers`, `game-tests` (`.github/workflows/check.yml`).
- The PR template has the boxes for local tests and tests outside CI (`.github/pull_request_template.md`).

## Tests

Generic:
- Three kinds: unit tests for logic, rolls and math; game tests for what only the real game shows; manual playtests (`PLAYTEST.md`).
- Tiers: each area has one smoke test. A change runs the smoke tests of the areas it touches; the full tier runs every test (`tests/TIERS.md`).
- A new game test needs a reason: a critical, complex or bug-prone area (`tests/TIERS.md`, Rules).
- The area of a test comes from its file name, so no list maps areas to tests (`scripts/autotest-affected.sh`, header).
- Each test runs once. Every selected name needs one PASS. The PC scheduler must also finish normally.

Hot Cargo:
- Unit tests: `tests/HotCargo.Tests`, every `*Model.cs` file.
- Game tests: `tests/autotest/*.txt` and co-op sessions `tests/autotest-mp/*.txt`. They run in three places:

| Runner | Where | Script |
|---|---|---|
| headless sim | the Mac and CI (Linux) | `scripts/autotest-sim.sh`, `docs/headless-sim.md` |
| PC test slots | the Windows PC, headless | `scripts/autotest.sh`, `scripts/autotest-all.sh` |
| PC only | tests with the line `# runner: pc` | `LIST_ONLY=1 RUNNER=pc scripts/autotest-affected.sh` lists them |

- Before a push: `scripts/autotest-affected.sh` runs the affected tests in the sim and the PC-only ones on the PC. Details: skill `hot-cargo-testing`.

## CI test sets

Generic:
- A PR run builds and runs unit tests and checks, but runs no game test. The merge queue runs the PR's game test set.
- The default set comes from the changed files: none for docs, all for a change to the test harness, else the affected tests and a baseline.
- The PR text can change the set in a `### Game tests` block (`+ <test>`, `- <test>`, `all`, `none: <reason>`).
- A full suite runs on `main` at most 3 hours after a merge. It is the safety net for the small queue sets, and a release needs it green.

Hot Cargo:
- `scripts/ci-test-set.sh` (the set), `scripts/ci-change-kind.sh` (the kind of change), `scripts/ci-sim-tests.sh` (one shard), `.github/workflows/full-suite-trigger.yml` (the full suite after merges). The rules: `CONTRIBUTING.md`, Git.
- Game files for CI come from a private repository through a read-only deploy key. They never go into a cache or an artifact (`check.yml`, header).

## Ownership and evidence

Run `scripts/agent-watch.sh` from the checkout you plan to edit. The ownership report compares each local worktree with the local upstream tip. Refresh the tip before assigning work. It counts committed and local paths, including renames. A shared path needs review. Identical upstream changes are ignored. The slot count comes from the same reservations as the test runners. Only a runner can acquire a slot.

| State | Start or resume | Effect on results |
|---|---|---|
| Worktree overlap | Identify the writer and queue any overlapping edits | No test starts from the report |
| PC suite active or disconnected | Resume the existing wait by ID | The original inputs stay with the suite |
| Suite collected | Read the saved results | A second wait does not add a sample |
| Abnormal stop or incomplete set | Inspect the original evidence | Block the merge and exclude timings |
| Replay of a clean tracked suite | Verify revision and script hashes before execution | Keep separate from first attempts |
| Dirty, external, pre-staged or old inputs | Inspect logs and recover the exact source manually | Automatic replay refuses mismatched inputs |
| Lock disappeared or timestamp unavailable | Leave it alone and check again on the next acquisition | No timestamp enters arithmetic |
| Owner appeared during the age check | Keep the reservation | No second owner |
| Ownerless lock older than 60 seconds | Reclaim under the cleanup lock | A new job can reserve the slot |
| Worker exits before launch | Keep its shell error and fail the shard | Exclude suite timings |
| Latest non-skipped full suite passed | Skip the scheduled full suite | Release still requires each other check to pass |
| Latest full suite failed, cancelled, pending or absent | Plan the full suite even after an older pass | Block normal release of this revision. The existing `FORCE=1` override applies only with an explicit `--commit` and a successful lookup |
| Check lookup failed | Stop the planner and report the error | Do not select a release |
| Scheduled stress | Run the selected cases once with a fresh jitter seed | Never satisfy or suppress a full suite |

CI runs the stress set twice daily at 02:43 and 14:43 UTC. The Linux runner varies single-player frame timing. Co-op keeps real time. The stress set runs in one shard under the normal slot limit. The full suite and merge queue retain their existing test sets.

CI keeps compact first results for 90 days and raw logs for seven. The reliability job compares up to 30 first-attempt shard archives from the latest 100 repository artifacts. The report groups jittered single-player samples together. The record keeps the actual seed. A slowdown needs three earlier passes and three recent passes, a median increase of at least 20 percent and at least two seconds. A mix of passes and failures can also mean that a bug was fixed between revisions. Check the linked evidence before diagnosing a flake.

### Gaps in game tests

The citation audit checks references. A reference alone does not prove that a test exercises every branch. Review these gaps in order.

| Priority | Requirements | Missing assertion |
|---|---|---|
| First | 74, 606 | Drain the first voter's funds before resolution. Check one charge to the next eligible payer. With no payer, check zero charges, cleared votes, an open page and a successful retry. |
| First | 607 | End the run or remove the crew with a vote outstanding. Check that the next page has no votes on either peer. Normal save and timeout use `coop-sharedchoice-restore`. |
| Next | 760–763, 766 | Restore a research offer. Verify exact vault debit, unlocks, buyer payout split, retained research and both tracker outcomes. |
| Next | 165, 172, 175 | Restore a pending page and remaining stage delay without resetting the timer as `chains-fail` does. Force a placement failure and check one retry on revisit. |
| Next | 1364–1366 | Check resource deltas after repeated trades and decline. Check heat, memory and eligibility for correct, wrong and skipped riddles. Screenshots only show appearance. |

## Flakes and failures

The PR owner follows `hot-cargo-pr-flow`. The coordinator assigns one owner across PRs for a shared failure. The watch only reports state. Compare first results with `uv run tools/test_history.py`. Pass directories of downloaded CI logs to compare shards. A repeated wait reads the same result.

| Result | Action | Merge |
|---|---|---|
| All selected tests pass once and the suite finishes | Keep the result | Require the other checks |
| PC startup-timeout | Check deployment and the host log for the first script line | Block |
| PC script-timeout | Check the last command, each peer and the phase times | Block |
| Assertion, crash or desync | Preserve the first logs and compare the same base, seed and load | Block until fixed |
| Missing, duplicate or conflicting result | Inspect the runner and recover evidence | Block |
| PC link lost or refused | Resume the same suite by ID | Wait for the result |
| PC suite stopped, dead, missing, failed or past its deadline | Inspect the scheduler and workers | Block even if all available logs pass |
| Confirmed infrastructure fault | Correct the fault and rerun the affected job | Require a clean result |

A later pass alone does not resolve an intermittent failure. Keep both logs. Never remove a test to get a green check.

## The player's machine

Generic:
- The person who plays also owns the test machine. Their game slot is never started or stopped by an agent.
- A hold file blocks every script that could disturb the player. Only the coordinator clears it, and only when the player says the machine is free.
- Find a game process by its own data folder, never by a process id: ids get reused.

Hot Cargo:
- Slot `main` is the player's game. Slots `t1` to `tN` are headless test games with their own save folders (skill `hot-cargo-pc`).
- `scripts/player-hold.sh on|off|status`. While `.state/player-hold` exists, the scripts refuse slot `main` and windowed test slots (exit 3). Headless test slots stay allowed.
- Slot locks on the Mac (`/tmp/hot_cargo_slot_<n>.lock`) let many agents share the PC (skill `hot-cargo-pc`, Locks).

## Install and release

Generic:
- The player's game always runs the newest `main`. Install after each merge, never into a running game.
- Every push to `main` publishes an untested dev prerelease. A tested release takes the newest `main` commit with every required check and a green full suite, so releases need no merge freeze.

Hot Cargo:
- Install: `scripts/install-player.sh` (skill `hot-cargo-install`).
- Release: `scripts/release.sh <version>` (skill `hot-cargo-release`). Dev builds: `.github/workflows/dev-release.yml`.
- A new Cosmoteer version: skill `hot-cargo-game-update`.

## Spec numbering

Generic:
- The spec is one file per section in `spec/`, with numbered requirements that are unique across all files (`SPEC.md`).
- A change makes the spec lines it touches true in the same PR. Patch stale lines in place. Never renumber.
- New requirements use the file's prefix `S<section>-<n>` (no global registry needed); before picking a new section number, check open PRs.
- CI fails when two files share a section number, two requirements share an ID, a prefixed ID does not match its file, or a new plain number is added (`scripts/check-spec-numbers.sh`). In the merge queue this finds a clash between two PRs.

## Screenshots

Generic:
- An agent takes its own screenshots of a visible change and puts them in the PR. Never in the player's game.

Hot Cargo:
- `scripts/screens.sh` runs a script from `tests/screens/` in a windowed, minimized test slot, or on this Mac with `RUNNER=mac` (skill `hot-cargo-screenshots`). How it draws without focus: `UX.md`, Screenshots.
- Repo images go to `docs/screenshots/` as JPEG, with personal data cropped out.

## Public repo hygiene

Generic:
- No personal data in tracked files: no home paths, machine names, IDs or tokens. Machine settings go in an ignored local file.

Hot Cargo:
- No game files in git or in a release: no DLLs, no `Data/`, no decompiled code. CI reads them from the private game files repository.

## Coordinator tools

- `scripts/agent-watch.sh`: one line for each agent worktree (commits, pushes, dirty files, test runs, slots, refused PC calls).
- `scripts/player-hold.sh`: the player hold.
- Rules for briefs, merges, flakes and the player: skill `hot-cargo-coordinate`.

## Every script

Each file in `scripts/` and `.github/workflows/` starts with a header: what it does, its inputs, its exit codes and who calls it. Read the header before you run a script.
