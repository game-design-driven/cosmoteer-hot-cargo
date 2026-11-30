# Plan: escorts keep pace with their guards; Close the Pass gives time to kill the convoy

Playtest 2026-11-30: a chain escort flew far ahead, through raiders that did not shoot it, then waited far away and went on early.

## Findings
- Vanilla direct-fire weapons reach 150 to 350 (median 260 at tiers 1 to 6). The guard radius was 1,500.
- Ambush raiders spawned 1,800 ahead of an escort that could be 1,900 ahead of the player: past the 2,500 live range, so in stasis. Frozen raiders do not shoot.
- Vanilla move orders have no speed cap (`MatchArrivalTimesOf` needs the same team).

## Decisions
- Pace: the escort's move point leads the nearest guard by `EscortPaceGap` along the route, so vanilla move orders match the guard's speed.
- Numbers from `ship_stats` (all vanilla combat ships per tier): pace gap 260 (weapon range), leash 400 (control room sight), ambush lead 1,500 (raiders spawn live).
- Hysteresis: alone past the leash, guarded again only within the pace gap.

## Steps
1. Measurement command `ship_stats`.
2. Pace model + unit tests; EscortGuard pace and hysteresis; Convoy Duty, chain escorts, Mining Escort legs.
3. Ambush lead and spring only while guarded; raiders live.
4. Game test: slow guard, escort keeps pace; raiders live and attack. Co-op step.
5. Close the Pass: convoy time to the exit from reach time + kill time.
6. Specs and docs.
