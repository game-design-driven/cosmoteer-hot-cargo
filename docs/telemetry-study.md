# Study: the open balance questions against playtest telemetry

Status: 2026-11-29. Answers the open questions of `docs/storyteller.md` (section 8, long stays), `BALANCE.md` (open questions 2 and 3), `spec/21-open-decisions.md` and `docs/loot-volume-study.md` with the telemetry of real play. Each answer gives its evidence strength. Section 7 lists the data that is missing.

## Sessions used

Only real play on the player's own game: no autotest session, no test slot. The co-op files are the host's; the host folder holds no client copies (`players/`), so every co-op number is the host's view.

| Run | Start (UTC) | Machine | Mode | Sessions | Game time | Real time | Mod build | Used for |
|---|---|---|---|---|---|---|---|---|
| `r20261112-190514-4968` | 2026-11-12 17:05 | PC | co-op, 2 players | 1 | 50:08 | 74:11 | 2026-11-12 | missions, money; closed in sector 1 |
| `r20261112-202017-423b` | 2026-11-12 18:20 | PC | co-op, 2 players | 4 (a 4 s load left out) | 118:44 | 130:44 | 2026-11-12 to 13 | all questions |
| `r20261114-212053-eb3e` | 2026-11-14 19:20 | PC | co-op, 2 players | 5 | 175:53 | 275:11 | 2026-11-14 | all questions |
| `r20261117-233107-1d34` | 2026-11-17 21:31 | PC | solo | 1 | 6:40 | 12:33 | 2026-11-17 | time use |
| `r20261117-234343-634f` | 2026-11-17 21:43 | PC | solo | 1 | 15:06 | 20:46 | 2026-11-17 | time use |
| `r20261125-231618-756d` | 2026-11-25 21:16 | PC | solo | 1 (crash) | 3:33 | 3:56 | 2026-11-25 | time use, building after fights |
| `r20261127-123213-ed54` | 2026-11-27 10:32 | Mac | solo | 1 | 0:19 | 1:05 | 2026-11-27 | nothing (too short) |

Left out: two co-op starts of 5 minutes on 2026-11-12 (`884b`, `fa34`), every autotest session and the test slots.

Limits that apply to every answer:
- **Two co-op runs** carry almost all the data: five sector visits, three of them finished. Patterns that show in all three are "consistent"; nothing here is "proven".
- **Old builds.** Both co-op runs predate the salvage cut and `MissionMoneyScale` (BALANCE.md finding 11), the run map of 6 steps (`spec/74-run-map.md`), the loot changes of 2026-11-24 and the time use events (requirements 1760 to 1763). Run `423b` also predates the smaller systems and the 3 heat stages.
- **Loads replay game time.** Run `423b` loaded an older save twice. The analysis keeps each session only up to the game time where the next session starts.
- **Proxies.** The co-op runs have no time use. Fight and repair time come from `combat.damage` windows: a 5 s window counts as fight when a player ship or a hunter took damage, and as repair when a player ship got repairs. Travel has no proxy.

## 1. Long stays (`docs/storyteller.md`, section 8)

### What the time went to

| Sector visit | Stay | Missions done | Stay per done mission | Fight windows | Repair windows | Exit |
|---|---|---|---|---|---|---|
| 12 Nov, sector 1 (tier 1) | 87:56 | 4 | 22.0 min | 36 % | 26 % | watched relay, 1:13 after the Strike began |
| 14 Nov, sector 1 (tier 1) | 57:54 | 6 | 9.7 min | 28 % | 22 % | clear relay at heat 99 |
| 14 Nov, sector 2 (tier 3) | 111:21 | 7 | 15.9 min | 51 % | 37 % | fleet destroyed in the Strike |
| 12 Nov, sector 2 (open) | 30:48 | 2 | – | 38 % | 15 % | fleet destroyed in a Strike wave |
| 12 Nov run 1, sector 1 (open) | 50:08 | 1 | – | 35 % | 24 % | game closed at heat 67 |
| Model | 17:30 | 6 | 2.9 min | – | – | – |

Fight and repair windows overlap (repairs during a fight), so the two shares do not add up.

The three short solo sessions on builds with time use (25 game minutes, all in sector 1, no mission done) split their stay into fight 28 %, build 25 %, travel 9 %, trade 2 %, repair 0 % and idle 36 %. Repairs were on for 16 % of the time, always under a higher activity.

### Why the stays were long

1. **Each mission took 3 to 8 times the model's time.** The players finished the model's count (4, 6 and 7 missions), so they did not stay to farm. They were slow at each mission: a median of 12 minutes from accept to end (section 3). Fights fill 28 % to 51 % of a stay and repairs 22 % to 37 %. These two are the largest measured blocks.
2. **The heat clock ran slower than the model.** The model holds 8 tech units, so time heat is 1.37 per game minute. The fleets held a median of 3, 6 and 1 units, so time heat was 0.92, 1.37 and 0.55 per minute (heat multiplier 0.77, 1.2 and 0.48, requirement 26). All three finished sectors ended at heat 99 or 100: the players stayed until the heat clock forced them out. Time heat gave 73 %, 76 % and 50 % of the heat gains (the model: about 25 %). So the stay length is about the time that the heat clock needs.
3. **The start cost most of the tech.** In all three co-op runs the fleet lost 5 of its 8 units in the first 90 game seconds. In the two 12 November runs, the getaway event took 1 unit and the first fight 4 (vault damage). In the 14 November run, the players sold 2 units at 15 seconds and the first fight took 3. Crews picked up 2, 2 and 3 units again. The 14 November run then sold 3 more units in sector 2. The two solo runs of 2026-11-30 also sold 3 and 4 units in the first 2 minutes (`tech.count` cause `sale`), so an early drop is not always a loss.

### Answer

Evidence: **weak to moderate.** The two causes show in all three finished sectors, but on old builds and without time use in co-op.

- **L1 (the system runs dry): not supported.** L1 removes a reason to stay longer for more pay. These players did not stay for more pay: they took the model's mission count and left when the heat reached 100. L1 would cut the pay of slow missions and change nothing about when they leave.
- **L2 (the corporation learns the system): not supported.** It adds pressure with time, and the heat clock already does that. The data shows that the clock sets the stay.
- **Fixes outside the storyteller that fit the data:**
  1. **Shorter missions.** Fights and repairs are the largest blocks. Candidates to measure first: the co-op enemy scale of mission targets (× 1.4 to 1.5 in these runs, `spec/28-co-op-enemy-scaling.md`) and the fight length against mission targets. Travel is not measured; the smaller systems were already in the 14 November run, and that run had the fastest sector (9.7 minutes per mission).
  2. **The held tech.** The model assumes 8 units; real fleets held 1 to 6. Either update the model to a real tech count (then it predicts long stays, and the balance numbers of BALANCE.md finding 4 move), or keep more tech in the fleet early (the start fight and the getaway event cost 3 to 5 units; early sales are the players' choice). A flatter `HeatMultiplierByUnits` at the low end also shortens stays, but it is "more time heat", which the user rejected.
- **Pillar 2204 (short co-op runs).** At the measured pace a run of 6 steps takes about 6 × 85 = 510 game minutes. The 14 November evening had 64 % of its real time as sim time, so that is about 13 real hours. No real run reached step 4.

Next step: one co-op playtest on the current `main`, which has time use (requirement 1760) and real time use (requirement 2010). It answers "what the time goes into" for each sector directly. Draft T1 (section 7) adds the split per mission.

## 2. Co-op rewards (`BALANCE.md`, open question 2)

- **Rewards split.** Each player gets half of a mission reward or less. Over 20 done missions both players together got 88 % of the reward that the mission showed. For example, a Bounty that showed 11,000 paid 3,500 to each player. Heat is one value for the run, and the enemy scale was × 1.4 to 1.5.
- **Income per player per finished sector:** 42,600 and 65,900 (12 Nov, tier 1: 0.7 and 1.1 × TVM(1)); 48,100 and 48,400 (14 Nov, tier 1: 0.8 × TVM(1)); 127,300 and 135,100 (14 Nov, tier 3: 1.4 and 1.5 × TVM(3)). Mission money was 24 % to 51 % of it; salvage sales most of the rest.
- **Fleets kept ahead of the tier.** At the end of the 12 Nov sector 1 the two fleets were 8.2 and 1.7 × TVM(1). At the end of the 14 Nov sector 2 they were 4.2 and 1.6 × TVM(3). The model needs about 0.5 to 0.75 × TVM per sector to follow the tier ramp.
- **Money was spent at once.** Both players stayed near 0 credits all run, and one player went into debt in each sector of the 14 November run. They rebuilt lost ships (building 162,000 and crew 121,000 in that run) and hired crew.

**Answer: no higher `RewardScale` for co-op now.** Evidence: **weak to moderate.** With half the mission money each, both co-op fleets stayed well above the tier ramp. Both runs predate the salvage cut (−40 %) and `MissionMoneyScale` 1.5, which together give about 83 % of the old income (BALANCE.md finding 11). Check again after one co-op run on the current `main`: if each player's income stays above 0.75 × TVM of the sector tier, keep `RewardScale`.

## 3. Mission times and base attacks (`BALANCE.md`, open question 3)

- **Mission time.** 20 missions done in 338 game minutes of stay: 16.9 minutes of stay per done mission (the model: 2.9). From accept to end: median 12.2 minutes, quartiles 2.6 and 30.9 minutes. The players held 2 to 3 contracts at a time.
- **Missions per sector:** 4, 6 and 7 in the finished sectors (the model: 6).
- **Base attacks.** 28 of 250 board offers (11 %, galaxy "visit" offers left out) were pirate or faction base attacks. The players took 1 of 40 accepted missions and finished 1 of 20 done missions as a base attack (asteroid field clears: 3 taken, 2 done). That one pirate base took 104 minutes from accept to end. It paid 57 reward fame, 36 % of the reward fame of all 20 missions, and 50,600 credits (19 %). Its fame raised the heat from 97 to 100 and started the Strike that destroyed the fleet.
- **Heat per mission.** Reward and kill fame added 2.8 to 5.1 heat per done mission (the model: 5.8 at multiplier 1.2). Time heat gave 50 % to 76 % of the gains (section 1).

**Answer.** Evidence: **moderate** for the mission time (20 missions, consistent in all sectors), **weak** for the base share (one base attack). The real mission takes about 10 to 22 minutes of stay, not 2.9; base attacks are rare picks, so the model's typical mission (which mixes base attacks in at their offer share) has more fame than real picks. No tunable change from this alone: the heat clock compensates (section 1). Update the model assumptions after one co-op run on the current `main`.

## 4. The Strike stage and the score (`spec/21-open-decisions.md`)

### How the runs ended

No real run ended with a win or a loss screen.

| Run | End |
|---|---|
| 12 Nov run 1 | Closed in sector 1 at heat 67 after 50 game minutes; the players began a new run at once. |
| 12 Nov run 2 | Strike in sector 2. The players beat the first Strike group (1 hunter destroyed, 4 surrendered and left within 80 s). The first repeat wave came 180 s later, and the fleet value fell from 140,000 to 19,000 within a minute. The players closed the game 2 minutes after the wave came, with 1 unit left. |
| 14 Nov | The pirate base reward started the Strike in sector 2. The two Strike hunters and two live hunters destroyed the fleet in 130 s (fleet value about 710,000, so not a weak fleet). One ship jumped with 0 units and died in the next system. The game closed after 6:38 with 0 units, and no loss came. |

### The Strike stage (requirement 35)

Three Strike stages started in real play:
- one escape: a jump 73 s after the Strike began, before any repeat wave;
- one fleet loss to the first repeat wave, after the players beat the first group;
- one fleet loss to the opening group within 130 s.

So the Strike already acts as "leave now or lose the fleet". The players who were ready to jump got away. The user found the 14 November wipe fair, because the players were not ready to jump (`docs/storyteller.md`, section 8).

**Recommendation: keep survivable waves and close the open decision.** Evidence: **weak** (3 Strike stages). A hard fail would take away the escape that worked, and pillar 2201 ("move on or burn") already holds: 2 of 3 Strikes ended the run in practice. The data cannot tell "could not jump" from "chose to stay"; draft T2 (section 7) adds that.

### The score (requirement 7)

**No data:** no real run reached the Buyer. The open decision line is stale: requirement 7 and `Journey/ScoreModel.cs` already count each delivered unit once (in the money) and each held unit at the Buyer price. The line in `spec/21-open-decisions.md` still says "delivered units count twice". This study does not change the spec; remove the line if you agree.

One look at what the score would reward: at the end of the 14 November sector 2 a unit was worth 58,700, so 234,800 at the Buyer price, against 26,600 in the players' banks. The held units dominate the score, as BALANCE.md finding 2 intends.

## 5. Building after fights (`docs/loot-volume-study.md`)

**No answer yet.** Since the loot changes of 2026-11-24 (requirements 2410 and 1835) the only real session is 3:33 game minutes of solo play with 1 fight (followed by building). The co-op runs before the change have no baseline either: they predate `combat.fight` and every build signal, and their building was paid from storage (BALANCE.md finding 11), which leaves no event.

The events now exist (`combat.fight`, `design.apply`, the build time of requirement 1761). This PR adds a report table "Building after fights": for each fight, whether a design apply or more build time follows within 5 game minutes and before the next fight. The baseline is the user's observation of 2026-11-24 ("after every fight"). The next co-op playtest gives the share; well below 100 % means the change worked.

## 6. Other findings

- **The start fight costs tech** (all three co-op runs): 3 to 5 of 8 units in the first 90 game seconds. Check this on the current build; it drives section 1.
- **No loss with 0 tech and no ships** (14 November run, build of 2026-11-14): 6:38 with 0 units and no ships, and no loss (`LossGraceSeconds` 180). The last ship jumped and left the tech in the wrecks; [#397](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/397) "leaving all tech behind loses the run" (2026-11-27) now loses the run at such a jump. Not checked: a fleet that loses its last ship and its tech in one system on the current build.
- **Mission pay below the board value.** Both players together got 88 % of the shown reward (section 2). The cause is not checked.
- **Real time.** The 14 November evening had 4:35 of real time and 2:56 of game time: 36 % of the evening had no sim time (pauses, loads, menus).

## 7. Missing data and the smallest additions

Drafts for `spec/36-telemetry.md`. Not built, no numbers taken.

- **T1. Time use per mission** (question 1, "per mission"). `mission.ended` gets `time_use`: the seconds of each fleet activity (requirement 1760) from the accept to the end. Missions overlap, so the report shows the split per mission and never adds missions together.
- **T2. Jump readiness at a stage** (question 3, the Strike). `heat.stage` gets `jump_ready`: for each human ship the jump ship fields of `run.jump` (fuel, capacity, `too_big`), with `cost` for the cheapest jump to a neighbour system. It tells "could not jump" from "chose to stay".

Questions 2 and 4 and the score need no new event, only runs: one co-op run on the current `main` that reaches step 3 or more (questions 1, 2, 3, 4), and one run that reaches the Buyer (the score).

## 8. Decisions for the user

1. Long stays: build neither L1 nor L2 now? And how to treat the slow heat clock of a fleet with few units: accept it, keep more tech at the start, or change the model.
2. Strike: close requirement 35 as "survivable waves"?
3. Score: remove the stale line from `spec/21-open-decisions.md`?
4. Plan one co-op playtest on the current `main` for every question above.

## How to repeat

1. `scripts/pull-telemetry.sh main`.
2. `cd tools/telemetry && uv run hc-telemetry --no-autotest --min-game-seconds 600`. The report has the sectors, missions, heat sources, the time use and building after fights.
3. The proxies of section 1 (damage windows), the canonical time line across loads and the mission durations from accept to end came from a one-off script on the same events; the report has the time use itself for newer runs.
