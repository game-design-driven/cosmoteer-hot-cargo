# Hot Cargo — agent instructions

Hot Cargo is a Cosmoteer career mod: C# Harmony code plus `.rules` content. Read `SPEC.md` and `spec/` (design and numbered requirements, one file per section) and `CONTRIBUTING.md` (layout, build, test) before you change anything. Feature docs: `EVENTS.md`, `MISSIONS.md`, `CHAINS.md`, `WORLDS.md`, `UX.md`, `TUNABLES.md`, `BALANCE.md`, `TELEMETRY.md`.

The whole workflow (agents, PRs, tests, the PC, releases) and which parts are generic: `docs/WORKFLOW.md`.

The design pillars (`spec/02-design-pillars.md`) decide every design question. A change that breaks a pillar needs the player's yes first.

Knowledge lives in three places only: this file (what every agent must always keep in mind), skills (situational procedures) and `spec/` (design and mechanics). No other notes.

Procedures are skills in `.claude/skills/`:
- `hot-cargo-testing`: build, unit tests, headless game tests, co-op tests, infrastructure failures.
- `hot-cargo-screenshots`: screenshots in a windowed test slot (never the player's game slot).
- `hot-cargo-part-art`: draw or change the art of a part or an item (vanilla layers by reference, own layers from `tools/sprites/`).
- `hot-cargo-install`: install a build into the player's own game.
- `hot-cargo-release`: publish a GitHub release.
- `hot-cargo-new-area`: add a feature area (entry point, tunables, rules, strings).
- `hot-cargo-tune`: change tunables in the player's running game on request (`scripts/tune.sh`), also as the co-op host.
- `hot-cargo-pr-flow`: from branch to merged PR (checks, tests outside CI, failures that look unrelated, install).
- `hot-cargo-pc`: manual PC work: slots, deploy, start, stop, logs, the player hold, slot locks.
- `hot-cargo-telemetry`: pull and read telemetry after a playtest, and turn findings into work.
- `hot-cargo-balance`: change balance defaults with the economy model, the balance tests and `BALANCE.md`.
- `hot-cargo-game-update`: bring the mod to a new Cosmoteer version.
- `hot-cargo-player-ships`: Tech Vaults in the player's saved ships or the starter ships (coordinator only).
- `hot-cargo-status`: the whole state in one run (`scripts/status.sh`): main, the queue, open PRs, releases, installed versions, the player hold, disk.
- `hot-cargo-coordinate`: briefs, the agent watch, merges and failures, the player hold and main-slot work (coordinator only).

## Git

- Feature work goes through a pull request: push the feature branch and open a PR with a short summary and screenshots of visible changes (`gh-pr-images` skill). CI checks it (build, unit tests, spec numbers; the game tests in the merge queue). Start PR descriptions and comments with 🤖; keep them short. Small fixes go through a short PR too. Conventional commits.
- Feature work happens in a worktree of the bare repo (`../.bare`), one branch for each feature, and reaches `main` only through its pull request.
- Owner-merged PRs: the agent that owns a PR merges it. CI runs the checks `build`, `spec-numbers`, `pr-text` (the rule checks, `scripts/check-rules.sh`) and `game-tests` (the PR's game test set in the headless sim on Linux; tests with the line `# runner: pc` stay on the PC). Before you push, choose the tests that your change needs and run them yourself (`scripts/autotest-sim.sh <names>`, `scripts/autotest-affected.sh`). The merge queue runs the PR's test set: by default the affected tests and a baseline. Change it in the `### Game tests` block of the PR text (`+ <test>`, `- <test>`, `all`, `none: <reason>`). The game test set of a PR and the full suite on `main`: CONTRIBUTING.md, Git. `main` requires the checks. `main` has a merge queue: it tests each PR on top of the newest `main` and the PRs ahead of it, then merges it. A PR does not have to be up to date with `main`. The flow:
  1. Run the game tests that the change needs, then push the branch and open the PR. Mark it ready (`gh pr ready`) before step 3: a draft PR does not merge. CI runs on PRs, in the merge queue and on request, so a branch without a PR gets no checks. A newer push cancels the PR's older run.
  2. Tests outside CI: `LIST_ONLY=1 RUNNER=pc scripts/autotest-affected.sh` lists the affected tests that CI does not run (the `game-tests` job summary lists them too). Run only those the merge depends on, on the PC (`scripts/autotest-all.sh 400 <names>`), and tick the box of the PR template. Lean toward the minimum.
  3. `scripts/queue-pr.sh <n>`: auto-merge, and the queue entry when `gh pr merge --auto` adds none after the checks pass. Watch the PR instead of polling it.
  4. When `main` moves, read what the new commits and PRs intend (`git log`, `gh pr view`). If they conflict with the change or change what it does, merge `origin/main` into the branch, adapt the change, and push. If a check fails in the merge queue, the queue removes the PR: fix it and do step 3 again.
- Tests a PR needs: what CI runs, the affected tests outside CI that the merge depends on, plus anything the change calls for (a new test, a co-op step for sim changes, screenshots for visible changes).
- A test runs once. A failure, incomplete result or unexplained stop blocks the merge. The PR owner keeps the first log and compares the same scenario on the base with the same runner and seed. Follow `hot-cargo-pr-flow`. Never remove coverage, requeue until green or bypass checks.
- Never push to `main` directly. Every change goes through a PR and the merge queue; a release only pushes a tag (`scripts/release.sh`).
- Never credit an AI, model or tool in commits or files.
- Never commit personal machine data (home paths, machine names, Steam IDs). No check blocks it, so read your diff.

## The game

- Cosmoteer 0.30.5a, .NET 10, Windows only. It runs on a Windows PC that `scripts/pc.local.sh` names (`PC_MACHINE`). You work on a Mac.
- A spec or doc line that says how the vanilla game behaves names the decompiled method or rules file it comes from. Check it there before you build on it.
- Ground truth for game code: the decompiled game in `../.game/decompiled/Cosmoteer/Cosmoteer/` and `../.game/decompiled/HalflingCore/Halfling/`. Read the definition of a game method before you call or patch it, and match its exact signature.
- Vanilla rules: `../.game/Data/`. Vanilla PNG files: on the PC, and on the Mac in the cosmoteer-macos game folder (`../../cosmoteer-macos/.game/Data/`). Never copy them into the repo.
- The build publicizes Cosmoteer and HalflingCore, so internal and private members are accessible.
- The C# code loads through a .NET startup hook before the game reads rules. Polymorphic rules types (`Type = X`) in our assembly are found by the game's serializer. Explicit bases (ObjectiveSpawner, Objective, RewardSpawner, SimSpawner, MPInput) need `[SerialDerivedType(TypeName = "...")]`.

## Shared IDs

- Resource `yarden_zamir.stolen_tech`. Part `yarden_zamir.tech_vault`. Hunter AI `HotCargoHunter`. Tags: Buyer `hc_buyer`, hunters `hc_hunter`. Mod folder `hot_cargo`, mod ID `yarden_zamir.hot_cargo`.

## Rules for code

- Simplest code that works. Look for an existing helper (ours or the game's) first. Shared helpers: `Core/SimQueries.cs`, `Core/ShipOrders.cs`, `Core/Errors.cs`, `Core/ShipBuilder.cs` (ships designed from vanilla parts), `Core/ShipDesigns.cs` (those designs as vanilla built-in ships that content names, spec 76), `Core/ShipCheck.cs` (the ship editor checks for designs), `Autotest.Teleport`, `Autotest.ClearSpotNear`, `Scaling.EnemyScale.Count`.
- Defensive code: null checks and guards. Unexpected input crashes, except a failing Harmony patch: it logs through `Core/Errors.cs` and shows in the overlay, and the game keeps running.
- Every hostile spawn count goes through `Scaling.EnemyScale.Count` (C#) or a hostile rules spawner (scaled by the scaling patch).
- Every designer number is a tunable with `[Serialize(Optional = true)]`, a default and a doc comment. The doc comment is the description in the in-game settings window. A tunable that does not apply at once gets an entry in `TunablesMenu/TunableTiming.cs`. Run `python3 tools/gen-catalog-docs.py` to refresh `TUNABLES.md` and `TELEMETRY.md`.
- Comments only where needed. A simpler approach with a known limit gets a comment that names the limit and when to revisit it.
- No regex unless no string method works. Modern C#.
- An area uses another area only through `Run.Hooks`, an event in `Core`, or an edge that `tools/area-deps.txt` lists. `tools/area-deps.py` (CI) fails on a new edge: use a hook, move the shared part to `Core`, or add the line with a reason and say so in Decisions.

## Co-op determinism (lockstep)

- Change sim state only from sim ticks (`EventHub.Tick`), `Run.Hooks`, rules spawners and MP inputs. Never from UI frames, except single-player debug keys.
- Randomness: `sim.Rand` or a `FastRand` seeded from sim data. Never `System.Random`, `DateTime` or `App.Clock` in sim logic. Iterate in a stable order.
- Positions: `Ship.DetWorldCenter` or `SimQueries.DetLocation`. Never `Ship.Location` or `ObjectiveTargetShip.Location` in sim logic: rendering moves them (spec 1512).
- Player choices that change the sim go through an `MPInput`, allowed in `CareerGameModeManager.AllowMPInput`.
- `tools/determinism-lint.py` (CI `build`) enforces these rules: it fails on unmarked clock, random, local-player, hash, thread or unsorted file-order lines in sim code. A line that never changes the sim gets an inline `// determinism: <reason>` comment.
- The invariant `sim_outside_phase` (spec 1009) fails every test in which frame code changes the run state, a player state or the sim random stream. Fix the code: move the change into a sim tick or an MP input. `SimPhase.Open` is only for code that never runs in co-op (test commands, single-player debug keys).
- Test sim changes with the co-op harness (see `hot-cargo-testing`).

## Text

- Player-facing text: short, clear, readable at a glance during play, FTL-like voice. Same terms everywhere: tech, vault, heat, Buyer, contract, hunters.
- Docs and comments: short sentences, active voice, simple tenses.

## Spec

- A change is done when the spec lines it touches are true. Patch stale lines in place. Never renumber requirements. A new feature gets a new file in `spec/` with the next free section number.
- Catalog tables and chain graphs in `EVENTS.md`, `CHAINS.md`, `MISSIONS.md`, `WORLDS.md`, `TUNABLES.md`, and `TELEMETRY.md` are generated from code by `python3 tools/gen-catalog-docs.py`. Never hand-edit inside `<!-- BEGIN GENERATED: ... -->` blocks; run the generator after changing content, tunables, timing, or world archetypes (`python3 tools/gen-catalog-docs.py --check` fails CI on drift).
- New requirements in `spec/<section>-<name>.md` use the file's prefix: `- S<section>-<n>. ...` (or `S<section>-<n>. ...`), starting at 1 with no leading zeros (for example `S77-1` in `spec/77-mission-content.md`, cited as `spec S<section>-<n>`). Existing plain numbers (such as `spec 1247`) stay valid as frozen legacy IDs; new plain numbers are rejected so parallel branches never collide. `scripts/check-spec-numbers.sh` (CI `spec-numbers`) checks uniqueness, matching file prefixes, and every reference. To renumber, write an `<old> <new>` map and run `python3 tools/spec_refs.py renumber <map>`: it changes the definitions and every reference, never values.

## Agents
- Never start, stop or restart the game in slot main (the player's game): no `vault-saved-ships.sh`, `run.sh`, `stop.sh` or deploy with `SLOT=main`. While `.state/player-hold` exists, the scripts refuse it (exit 3). They also refuse a windowed test slot (`screens.sh`, `screens-mp.sh`) while that file exists: a window could take focus from the player. Headless test slots stay allowed. Do not remove that file and do not work around it. Ask the coordinator for main-slot work; the coordinator runs it when the player says the PC is free.

- Hot Cargo is in beta: each run is a new save (user decision, 2026-11-24). Breaking old saves is fine. Write no save migration and no old-save compatibility code, and do not list a save break as a risk in a PR. Only the user changes this rule.
- An agent works only in its own worktree and branch. At the end it pushes its branch, opens a PR and merges its own PR with auto-merge after CI passes (Git section). It never pushes to `main` directly.
- Tests: run the unit tests and `scripts/autotest-affected.sh`. Use `LIST_ONLY=1` to see the set. Check changed fixtures in isolation and under suite load. Keep logic in a `*Model.cs` file with unit tests (`tests/TIERS.md`).
- Give each failure one owner. Include the first failing step, logs, build, runner, seed and reproduction command in handoffs. If the worker lacks PC access, the coordinator runs the same build through the slot scripts. Never borrow credentials or override the machine cap.
- Save progress so a crash or restart loses nothing:
  - In the first minutes, commit a short `PLAN.md` (design decisions, steps) to your branch, push it, and open the draft PR with a checklist of the steps. Delete `PLAN.md` before the final commit: the `pr-text` check fails a ready PR that still has it.
  - Commit and push after each step that builds. Tick the step in the PR checklist.
  - A restarted agent reads the branch, `PLAN.md` and the PR checklist first, and continues from there.
- PC tests run on the PC by themselves (`scripts/pc-suite.sh`; `autotest.sh`, `autotest-all.sh` and `autotest-affected.sh` use it). Only the start and the collection of results call the PC, so a suite survives the end of your turn and a drop of the link. For a long suite: `scripts/autotest-all.sh --detach <timeout> <tests>`, then `scripts/pc-suite.sh wait` in any later turn. Other PC calls (the start and the wait themselves, deploys, screenshots, `with-slot.sh`) work only while your turn is active: kitshn acts as your thread only while T3 gives it a kitshn identity, so a call from a thread with no active turn exits with code 3 (`pc` in `scripts/pc.sh`). This is about how you call Bash, not about the player: whether the player's own game runs only changes how many test slots exist (the scripts handle it), never whether you may run tests.
- Never end a turn while your own builds, Mac tests or screenshot runs go in the background. Ending the turn early leaves the work hanging. A PC suite is the exception: it runs on, and you collect it later (`scripts/pc-suite.sh wait`). How to wait:
  - Wait for local commands with the active tool's session handle. Keep the turn active until the command exits.
  - Check the shared limits in `../.state/slots.env` before assigning tests. A zero sim cap applies to delegates and direct host invocations too. Use the PC suite and give one agent responsibility for collecting its results.
- Decide with a reason. Initiative is welcome, but every choice that the brief did not make is visible: one line each (what and why) in the `### Decisions` block of the PR text, and again in the FINAL REPORT. Never hide a decision. The user or the coordinator can then override it. The required `pr-text` check fails a PR without the block (`scripts/check-pr-text.sh`).
- When a check of your PR fails, read its message and fix it yourself: the check output, and for rule checks the one comment that `pr-text` keeps on the PR (what is wrong and how to fix it; `scripts/check-rules.sh <n>` runs the same checks locally). Do not wait for the coordinator to relay it.
- Start only the last message with `FINAL REPORT`: what works with test results, what does not, decisions with their reasons, Core changes, spec changes, commits, merge notes.
