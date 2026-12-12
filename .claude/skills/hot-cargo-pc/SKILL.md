---
name: hot-cargo-pc
description: Operate the Windows PC that runs Cosmoteer for Hot Cargo. Slots (main against test slots), deploy, start, stop, logs, mod on and off, the player hold, slot locks and detached runs. Use for manual PC work outside a test or screenshot script, and before you write code that finds or stops games on the PC.
---

# The PC

Every PC script sources `scripts/pc.sh`. Its header names the settings: `PC_MACHINE` (from `scripts/pc.local.sh`), `SLOT`, `PS_PATHS` and `Get-SlotProcess`. Tests: `hot-cargo-testing`. Screenshots: `hot-cargo-screenshots`.

## Slots

- `SLOT=t1` to `tN`: test games. Each runs headless with `--nosteam` and its own save folder `%USERPROFILE%\HotCargoSlots\<slot>`. `HOT_CARGO_SLOTS` in `../.state/slots.env` sets N.
- `SLOT=main`: the player's own game, save folder and Mods folder. An empty `SLOT` is main too. So always set `SLOT=tN`.

## The player's game (slot main)

- Never start or stop the game in slot main (CLAUDE.md, Agents).
- While `../.state/player-hold` exists, the scripts refuse slot main and windowed test slots (exit 3). Do not remove the file and do not work around it. `scripts/player-hold.sh status` shows it. Only the coordinator sets and clears it (`hot-cargo-coordinate`).
- Allowed in slot main: `scripts/install-player.sh` (`hot-cargo-install`). It copies files only while the game is closed. `scripts/pull-game.sh` and `scripts/pull-telemetry.sh` only read files.

## Scripts

- `scripts/with-slot.sh <command> [args]`: takes a free test slot lock, exports `SLOT`, runs the command, then stops the game and frees the slot. The scripts below take no lock, so run manual test slot work through it. Example: `scripts/with-slot.sh bash -c 'scripts/deploy.sh && scripts/run.sh 60'`.
- `scripts/stage.sh <dir>`: builds and stages the mod with a content hash. It makes no PC call.
- `scripts/deploy.sh`: stages (or uses `HOT_CARGO_STAGE`) and installs into the slot. The PC caches builds by hash, so it uploads a build only once. The PC side is `scripts/slot-install.ps1`. It ships inside the build, because `pc` takes a script of at most about 12,000 characters.
- `scripts/run.sh [seconds]`: starts the slot's game. With seconds, it waits and then prints the logs.
- `scripts/stop.sh`: closes the slot's game.
- `scripts/logs.sh [lines]`: the Hot Cargo log and the newest game log of the slot.
- `scripts/mod-toggle.sh on|off`: turns the mod on or off in the slot's settings. The game must be closed.
- `scripts/pc-suite.sh start|wait|run|stop|list`: game tests as a suite that the PC runs by itself (`hot-cargo-testing`). Its folder on the PC: `%USERPROFILE%\HotCargoSlots\_suites\<id>` (`runner.log` tells what the suite did; folders older than 2 days go at the next start).
- `scripts/detach.sh <name> <command>` and `scripts/suite-wait.sh <log> [timeout]`: a Mac run in its own session, with its log in `../.state/suites/`. A detached run loses PC access when the Bash call that started it ends. Use it only for runs without PC calls.

## Locks (on the Mac, in /tmp)

- `hot_cargo_slot_<n>.lock`: one for each test slot, with `owner` (the worktree) and `pid`, or, for a slot of a PC suite, `suite` (the suite id) and `until` (its time limit); its `pid` is a holder process that only sleeps, for worktrees with older scripts. A suite lock ends when its suite ended on the PC or at that time. `take_slot` and `take_slots` in `scripts/autotest-lib.sh` take them. Co-op takers queue on `hot_cargo_slot_pair.lock`.
- `hot_cargo_main_slot.lock`: `install-player.sh` and `vault-saved-ships.sh` take it.
- `hot_cargo_build_<hash>.lock`: one build at a time in each worktree (`stage.sh`).
- A lock whose pid is gone is stale, and the next taker takes it over. Never remove a lock whose owner process lives.
- After a change to the lock code, run `scripts/test-slot-locks.sh`.

## Games on the PC

- Find a slot's game only with `Get-SlotProcess`. It finds a test slot's game by its `--rootsavepath` folder `HotCargoSlots\<slot>`, and the player's game as each game without that path. Never use a pid file or a process id: Windows reuses ids, and a stale id can name the player's game.
- Never kill Cosmoteer processes by hand. Use `SLOT=tN scripts/stop.sh`.
- Never print process command lines.
- `pc` in `scripts/pc.sh` runs each PowerShell script with `kitshn run` on the PC (`PC_MACHINE`), as your thread. Its header names the limits. Exit code 3: kitshn refused the call or waits for the owner's approval, and the output has the /ask link. `scripts/check-pc-link.sh` checks the link and starts no game.
- Until a kitshn fix is live on the PC, kitshn cuts long output off. `pc` then fails with "cut off" (the cut-off guard in `scripts/pc.sh`), so large downloads fail: `pull-game.sh`, screenshots, `pull-telemetry.sh` of large files, and suite results with large logs (`pc-suite.sh wait` tries them again).
- PC calls work only while your turn is active (CLAUDE.md, Agents). Game tests do not need the link while they run.
- The display, sleep and hibernate timeouts on AC are "never": the old T3 link dropped when the display turned off, even when the PC did not sleep. If kitshn shows the PC offline after some idle minutes, check them first (`powercfg /q`).
