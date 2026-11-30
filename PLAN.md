# Plan: missions left behind (spec 78)

Playtest 2026-11-30, user requests 1 and 2.

## Design
- New area `Settle` (`src/HotCargo/Settle`), spec 78 (requirements 2700 to 2719).
- Past sector: on the run map, in Hot Cargo mode, a mission in progress is left behind when every system that it still needs is behind the furthest band (spec 2557). Check at each arrival. Core hook `Run.Hooks.SectorOf` (Journey fills it).
- Kind, derived from the active objectives:
  - Unpaid: only the pay step is left. Late pay record.
  - Guard: a guard objective is left (ProtectShips, escort meeting, HoldOut, HoldPass). Later news: blame, reputation loss with the client, gain with its enemy (corporate ally and rival, spec 640).
  - Job: other client job. Later news: a small reputation loss.
  - No client faction: it ends.
- News: `NewsDelaySeconds` game seconds after the abandon. Chat, banner, run log, telemetry.
- Late pay: the first time a human ship comes near a station of the client faction, one roll. Chance 65 % to 85 % and share 50 % to 80 % of the reward, by standing (reputation share, less heat). Hit: the station pays at once (chat and banner line from the station). Miss: a line that it has no record. Telemetry.
- Replaces spec 2567 (pay lost on a relay jump). The ENGAGE dialog line says what the jump leaves behind.
- Stash and missions like it: a mission without a pay step gets no completion bonus (spec 102). The stash drops its station step: loot pays at the site, empty pays nothing. Sundive: the station takes the recorder (a real hand-over page, spec 52).

## Steps
1. Spec 78 and patches (26, 43, 74, 52), docs (MISSIONS, BALANCE, PLAYTEST, TELEMETRY, TUNABLES, CONTRIBUTING, spec 17).
2. Settle area: model and unit tests.
3. Settle area: abandon, news, late pay, autotest commands. Remove LeftPayments.
4. Contracts: no bonus without a pay step. Stash: no station step. Sundive hand-over.
5. Game tests: settle-left, stash-rolls, worlds-sundive, journey-line; co-op step settle.left.
6. PR text, checks, queue.
