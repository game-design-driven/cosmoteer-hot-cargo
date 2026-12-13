---
name: hot-cargo-coordinate
description: Coordinator work on Hot Cargo. Brief and watch the agents, set and clear the player hold, assign failures, and run work in the player's game slot. Use when you coordinate several Hot Cargo agents, or when an agent asks for main-slot work.
---

# Coordinate

The whole workflow and which parts are generic: `docs/WORKFLOW.md`. Each rule below has its reason after "Reason:".

## Watch the agents

- For the whole state (main, the queue, open PRs, releases, installs, the player hold, disk), run `scripts/status.sh` (`hot-cargo-status`).
- Run `scripts/agent-watch.sh` from the working checkout, by hand or from a scheduled check. It prints one line for each agent worktree, and the count of held test slots and the main-slot lock. The report marks paths shared with this checkout and shows the free slot count. For a machine-readable exit code, use `uv run tools/ownership.py --fail-on-overlap`. Exit 1 means this checkout overlaps. Exit 2 means the report failed.
- Signs that an agent needs a message:
  - No commit for a long time, with no running tests.
  - Commits that are not pushed (ahead).
  - Refused logs: kitshn refused the agent's PC calls, because its identity or permission was missing, or waited for approval (CLAUDE.md, Agents). A test suite is not lost by that: `scripts/pc-suite.sh wait` in its worktree collects it.
  - Slots held for hours: a PC suite that nobody collects. Its locks end when the suite ends on the PC, at the latest at its time limit; `scripts/pc-suite.sh stop` in its worktree ends it sooner.
- To reach a running agent thread, send with `t3_thread_send` mode `steer`. Put "do this after your current step" in the text for follow-up work. Use `auto` only for idle or finished threads. Reason: a queued message waits for the end of a long turn, and T3 often drops it.

## Brief the agents

- One agent for each area, with a queue of its features. Never start two agents on features that touch the same files. Reason: parallel edits of one file end in merge conflicts in the queue.
- Include the current runner limits and who runs and collects tests in each brief. When the sim cap is zero and a delegate lacks PC access, the parent runs the integrated PC suite.
- Point every brief that ends in a PR to `hot-cargo-pr-flow`.
- When the player's words have two readings (a size, a count, a layout), write "I read this as: ..." in the reply that starts the agent. The agent starts on that reading. Reason: a 2x2 vault brief was read the wrong way, and an agent built the wrong part.
- New requirements use each spec file's own `S<section>-<n>` prefix (`CLAUDE.md`, Spec), so agents working on different spec files need no reserved number block. When two parallel briefs add new spec files, assign them distinct next section numbers. Reason: a global block registry caused merge conflicts and cross-branch number clashes; `scripts/check-spec-numbers.sh` enforces per-file prefixes and rejects newly added plain numbers.
- Before you brief a new player-facing mechanic from a brainstorm pick, write 2 or 3 lines of what the player sees and does, and wait for the player's yes. Tuning, fixes and features that the player described in their own words need no extra check. Reason: a one-line brainstorm option is not a design approval, and a surprise feature once cost a build, a removal and a playtest.
- Risky actions and gambles happen in the game world (a button on a part, an item, a ship), with a visible result and a message that names the outcome. Dialogs only offer clear deals. Reason: the player found dialog-only choices unclear and boring.
- Tests in a brief: a unit test for logic, rolls and math; a game test only for critical, complex or bug-prone areas, with a reason in the PR (`tests/TIERS.md`). Reason: a large sim suite made CI slow and flaky.

## Stability first

- Before you call a build playable or ask for a playtest, the CI `full-suite` check on that commit must be green. It holds the invariant checks (spec 44) and the no-cheat `core-playthrough`. Reason: once about 100 green tests passed and the game was still not playable.
- When the player reports bugs, freeze features and merge only fixes until the bug list is clear. Reason: bugs piled up while about ten feature agents ran.
- When the player reports a bug mid-session, read the live game log and telemetry first (`hot-cargo-telemetry`).
- Each bug that the player reports becomes a GitHub issue with the `bug` label: `gh issue create --label bug --title "bug: <what>" --body <what happened, expected, where and when>` (the form: `.github/ISSUE_TEMPLATE/bug.yml`). The brief of the fix names the issue. Reason: a bug in a chat gets lost; an issue stays open until a PR fixes it.
- Check that the full suite runs on `main`: `gh run list --workflow check.yml --branch main --event workflow_dispatch --limit 5` (also `--event schedule`). Reason: GitHub once skipped the scheduled run, and a break stayed hidden.

## Merges and failures

- Rule failures (PR text, Game tests block, spec numbers, determinism) reach the PR owner from the `pr-text` check itself: its output and its one PR comment say what to fix. Do not relay them. Reason: the user wants the rule to ask, not the coordinator.
- Agents merge their own PRs (`hot-cargo-pr-flow`). The GitHub merge queue of `main` orders the merges. No agent runs a merge queue of its own.
- Watch each queued PR with `watch_pull_request`. The agent watch only reports state. Never bypass the queue or cancel another owner's checks.
- The PR owner keeps the first log and follows `hot-cargo-pr-flow`. Assign shared failures to one owner across PRs. Include the runner, revision, seed, first failed step and logs.
- If a worker lacks PC access, run the tests from that worktree yourself. Collect an existing suite by ID before you schedule another. Respect the slot caps and the player hold.
- Releases: `hot-cargo-release`.
- After a batch of merges, remove merged worktrees: `scripts/prune-worktrees.sh` (`--dry-run` lists them). It keeps detached, dirty, busy and fresh worktrees. Reason: old worktrees filled the disk.

## The player hold

- `scripts/player-hold.sh on` when the player plays or says the PC is theirs. `off` only when the player says the PC is free. `status` shows it. Reason: an agent once stopped the player's co-op session and used the slot; a "game closed" check is only a snapshot and can be wrong.
- While the hold is on, the scripts refuse slot main and windowed test slots. Headless test slots stay allowed.
- Never brief an agent to do main-slot work. Do it yourself in a free window.

## Work in the player's game slot

Only the coordinator does this, and only while the hold is off:

- Vaults in ship designs: `hot-cargo-player-ships`.
- A new loader version, which needs every game on the PC closed once: `hot-cargo-game-update`.
- Installs need no hold check: `hot-cargo-install`. Keep the newest `main` installed on the PC (`scripts/install-player.sh`) and in the Mac app (`hot-cargo-install`, The Mac app) after merges. Reason: the player plays the newest build without asking for it.
