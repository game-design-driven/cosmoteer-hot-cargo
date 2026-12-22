# Hot Cargo balance

A balance audit of Hot Cargo against vanilla Cosmoteer 0.30.5a, and the tuning that follows from it.
`docs/balance.html` shows the same numbers as charts. `spec/35-balance.md` (requirements 300 to 304) holds the rules.

## Method

- **Vanilla rules.** `tools/balance/model.py` reads the game data: `TierValueMaximums` and the standard money and fame tables (`modes/career/tier_tables.rules`), the Fast economy (`modes/career/career.rules`) and every blueprint cost (`modes/career/techs.rules`).
- **Measured.** Two game scripts in `tests/balance/` run headless on the PC:
  - `balance-census.txt` follows the main route for 7 sectors. In each system it loads every station, then logs each offer (money and fame in standard mission units, contract terms), the station fuel stock and the map distances.
  - `balance-hunters.txt` spawns 3 hunters at each tier, logs their mass, value and fuel, destroys them and logs the salvage value.
- **Model.** The script models one run with the measured mission mix: 6 missions and 17.5 minutes per sector along the bands of the run map (tiers 1, 3, 5 with the default 3 steps; the model reads `RunSectorCount` and `FinalSectorTier` from the code and uses the tier rule of spec 2552), 8 tech units held, 1.5 hunters destroyed per sector (the Warning scouts). The logs are in `tools/balance/logs/`. To refresh:

```
HOT_CARGO_SLOTS=8 scripts/autotest.sh tests/balance/balance-census.txt 500 > census.log
HOT_CARGO_SLOTS=8 scripts/autotest.sh tests/balance/balance-hunters.txt 300 > hunters.log
uv run --no-project tools/balance/model.py ../.game/Data <census before> <hunters> <census after>
uv run --no-project tools/balance/render.py
```

With the committed logs, `scripts/check-balance.sh` runs the model and the page and checks them (requirement 306).

Units: **std** = one standard mission's money (or fame) at the sector tier, with the economy factors and `RewardScale`. **TVM(T)** = the vanilla ship value maximum of tier T (tier 1: 60,000; tier 7: 230,000; tier 12: 800,000).

Limit: the model is a single representative run. It does not model travel time, failed missions or ship losses. Telemetry records real runs (TELEMETRY.md); check these numbers against it.

## Findings

### 1. Rewards and `RewardScale`

- A mission offer pays 3.6 std money on average (deliveries left out). Bounties pay 2.1, faction hunts 3.6, pirate base attacks 6.5.
- With `RewardScale` 2 on the Fast economy, six missions pay about **4 × TVM(T) per sector**. A fleet of even power needs about 0.5 to 0.75 × TVM(T) per sector to follow the tier ramp. So money was 5 to 8 times the need, and the bank grew to about 12 million by the Buyer.
- With `RewardScale` 1 (the vanilla Fast rates), six missions pay about **2.2 × TVM(T) per sector**: about twice the need. The margin pays for repairs, a lost ship, blueprints and fuel.
- Hunter wrecks already pay: a destroyed hunter drops about **10 % of its ship value** in salvage (measured 9 % to 10 % at every tier, Fast economy). That is about 1 std at `RewardScale` 1.
- **Change:** `RewardScale` 2 → **1**. The Normal and Slow economies now make a tighter run, so the economy choice matters again. (Finding 11 brings mission money back halfway to the `RewardScale` 2 level, to make up for a salvage cut.)

### 2. Money against ship power

| Sector | Tier | Income (before) | Income (after) | Income ÷ TVM (after) | Tech unit ÷ TVM | Tech unit in typical missions (after) |
|---|---|---|---|---|---|---|
| 1 | 1 | 214,000 | 107,000 | 2.1 | 0.32 | 1.1 |
| 3 | 5 | 536,000 | 268,000 | 2.2 | 0.45 | 1.4 |
| 5 | 9 | 1,501,000 | 750,000 | 2.2 | 0.59 | 1.9 |
| 7 | 12 | 3,109,000 | 1,554,000 | 2.2 | 0.72 | 2.2 |

- **Tech sale value** follows the spec targets with the new heat: 0.32 of a ship at the start, about 0.5 mid-run, 0.79 at the Buyer. One or two units still buy a ship of even power. The tech value does not use `RewardScale`, so a sale is now worth 1 to 2.4 typical missions (was 0.6 to 1.2). Selling is a real bail-out again.
- **Contract fees** are 0.3 to 0.8 std, so they scale with `RewardScale` and keep their weight. Starting money after the starter ship is 10,000 = 2 std at tier 1: enough for 2 to 6 early fees, or 2 to 4 early blueprints. No change.
- **The Buyer factor 4.** At the Buyer one unit is worth 4 × 0.79 × TVM(12) ≈ 2.5 million. Eight held units are 20 million, the bank about 6 million. So the score rewards the tech that the players bring, and money is the tie-breaker. A unit sold at sector 1 for 19,000 costs 2.5 million of score. That is the "hold or sell" pillar. No change; the user confirmed the factor 4 on 2026-11-23.

### 3. Blueprint costs

- Vanilla blueprints: 95 techs, base techs 546,500 in total, overclocks 4,195,000. Against the old income (13 million a run), all base techs cost 4 % of a run. They were not a decision.
- **Change:** new tunable `Journey.TechCostScale` = **2.5** (requirement 301). Base techs now cost 1.37 million, about 19 % of a run's income (7 million). Overclocks cost 10.5 million, more than a run earns, so a player picks a few. Early blueprints stay cheap: a basic weapon or the small hyperdrive costs 2,500, half a tier 1 mission.

### 4. Heat budget and mission density

**Bug:** the vanilla fame cap hid heat. A mission or a kill pays fame only up to the MaxFame of its tier (tier 1: 40, tier 5: 310, tier 12: 2,510), and heat came from the fame gained. With `RewardScale` 2 the players reached the cap after 2 or 3 missions in most sectors. After that, missions added no heat at all. Before the cap, one typical mission (3.4 std fame) added 3.4 × 15 × 1.2 = 61 heat, so the Strike came after 1 or 2 missions. **Change:** heat counts the uncapped fame (requirement 302).

A typical mission pays 3.4 std fame (median), not 1: vanilla missions pay the kill fame of their targets and their own fame reward. The old `HeatPerStandardMission` 15 assumed 1.

Heat sources and sinks in one sector (8 units held, multiplier 1.2, after the change):

| Source or sink | Rule | Heat per sector |
|---|---|---|
| Carried in | a jump removes 75 % (watched relay) or 85 % (clear relay) of the heat (requirement 650) | about +25 or +15 |
| Missions | 6 × 3.4 std fame × 1.425 × 1.2 | +35 |
| Time | 17.5 min × 1.14 × 1.2 | +24 |
| Contracts | 6 × (flat heat 1.5 + informant 0.75 × 10 % × 15) | +16 |
| Trail | open weight above 3 | about 0 (a player keeps 2 to 3 open) |
| Events | outcomes −50 to +25, chosen by the player | about 0 on average |
| Convoy cover | −8 per completed Convoy Duty (45 % of systems) | −4 on average |
| **Total at the end of the sector** | | **about 96: the Strike after about 6.4 missions in 18.5 minutes** |

Heat stages and missions. One typical mission adds about 11.8 heat: 5.8 from fame, 2.7 from its contract, 4.0 from its 2.9 minutes, −0.7 from convoy cover. Missions before a stage = (stage heat − carried heat) ÷ 11.8. The charts in `docs/balance.html` leave out convoy cover, so they show the Strike after 6.0 missions, not 6.4. The jump kind sets the carried heat (requirement 650): a jump from heat 100 keeps 25 or 15.

| Stage (heat) | Watched relay (75 % cut, 25 kept) | Clear relay (85 % cut, 15 kept) |
|---|---|---|
| Warning (40) | 1.3 missions, 4 min | 2.1 missions, 6 min |
| Hunt (75) | 4.2 missions, 12 min | 5.1 missions, 15 min |
| Strike (100) | 6.4 missions, 18.5 min | 7.2 missions, 21 min |
| With no missions: Warning, Hunt, Strike | 11, 37, 55 min | 18, 44, 62 min |

- Three stages give three clear steps: scouts (Warning), a real fight (Hunt), then repeat waves until the players jump (Strike). Warning is above the highest carried heat (25), so the scouts always come after the players arrive. Hunt starts with the station markup (75, requirement 655).
- Before the 5 % cut, the Strike came after 6.1 and 6.9 missions. The cut gives about 0.3 more missions in each sector. A very fast player who picks low-fame missions (bounties, 2.5 std fame) does about 8.
- A clear relay is earned (a relay without hunters near it), and it stays inside "about 6, a fast player more".
- **Hot zones and route choice** (requirements 641 to 643 and 664). Time heat in corporate ally space × `AllyHeatFactor` **1.2** (was 1.5; user decision 2026-11-27: "way too harsh"), offer money × `AllyMoneyFactor` **1.2** (was 1.3; user decision 2026-11-27, so the hot zone is not always the better route). The model compares the zones (`zones` in `model.json`, the table in `docs/balance.html`): one sector after a watched relay to the Strike, without convoy cover, salvage or fences. Total value per sector (mission money and the tech value gain of 8 held units) against neutral: hot zone **+16 %** (5.7 missions, money ×1.2, notoriety ×1.5), shelter **+13 %** (6.9 missions, heat ×0.6), corporate watch **−3 %**. With money ×1.3 the hot zone was +22 %. So the hot zone and a shelter pay about the same. The hot zone costs safety (local ships do not fight the hunters and take no hire contract); shelter costs reputation. The model fails when a zone beats neutral by more than `ZONE_LEAD_LIMIT` (20 %, requirement 306), and CI `build` runs it through `scripts/check-balance.sh`, which also fails when the committed `model.json` or `docs/balance.html` is out of date: with money ×1.4 the hot zone is +31 % and the check fails.
- **Smaller systems** (requirement 105, `SystemScale` 0.5, was about 0.7). Measured in `worlds-rings`: trade stations at 4,200 to 6,800 from the center (was 7,500 to 11,000), gates at 9,400 to 11,250 (was 13,500 to 16,000), sites from the center at half the vanilla radius. A trip between stations is about 0.6 as long; a trip from a station to a gate is about 4,000 (was about 5,500), because the stations moved in with the gates. Short hops next to a station keep their length. If travel is half of a mission's 2.9 minutes and gets 0.4 shorter, a mission takes about 2.3 minutes and adds about 0.8 less heat (11.0), so the Strike after a watched relay comes after about 6.8 missions (was 6.4). That stays inside "about 6, a fast player more". No retune; check it with telemetry.
- **Changes:** `HeatPerStandardMission` 15 → **1.5** (per std fame unit). `HeatPerGameMinute` 2 → **1.2**. `EscortHeatChange` −15 → **−8** (the old value was one old mission; it would now be three). Later: both heat rates −5 % (`HeatPerStandardMission` **1.425**, `HeatPerGameMinute` **1.14**), and 3 heat stages in place of 4 (Patrol removed).
- **Boards.** Each system offers 20 to 26 missions on its station boards (about 4 per station), plus 50 galaxy "visit" offers in a separate list. Hot Cargo adds 4 to 6 of them; the largest share was story chains (2 to 3 per system, one at every station). With 6 missions per sector, a board of about 3 × 6 = 18 to 24 offers is enough choice. **Change:** chains start at 60 % of stations and at most 2 per system (`Chains.StationChance` 1 → 0.6, new `Chains.MaxNewChainsPerSystem` = 2). Measured after: 0 to 2 chains and 3 to 4 Hot Cargo offers per system, 20 to 25 offers in total. Mechanics missions already average under 1 per system (they need asteroids, storms or a single sun). No other cut. Since finding 10, Hot Cargo shows about twice as many offers: 4 to 10 per system (24 to 43 % of the board) on the measured route.

### 5. Fuel

- **Every jump to another system costs fuel.** The ships fly to a relay (gate), and a human ship needs FTL drives and the map jump fuel (`FtlManager`: the spin-up checks `GetTotalFtlMapJumpFuelCost` for a gate jump of a human ship). Cost: about mass × light years ÷ 1,000 (vanilla). So fuel is the travel currency and the escape from a Strike, and a fleet without fuel is stuck.
- Vanilla fuel was not a decision: a tier 12 jump cost about 17 fuel = 850 credits, 0.2 % of a mission. Stations sold 180 to 1,900 fuel per system.
- **Changes** (requirement 300, `mod/balance/actions.rules`): price 50 → **150**; stack 20 → **10** (a tile or a crew trip holds half); station stock 80–90 % → **25–40 %** of typed fuel tiles and 0–10 % → **0–2 %** of untyped tiles; jump fuel cost **× 2**; hunters carry **60** fuel (was 40).
- Vanilla stations hold less than their trade target: after the target, `CareerSimModeManager.OnShipSpawned` scales every NPC fuel storage by 25 % to 75 % (`NpcSpawnedResourceFractions`).
- Measured after, same map seed, before the floor below: stations hold **19 to 300 fuel per system** (was 180 to 1,940). A tier 12 jump of 7.5 LY costs about 33 fuel at full drive efficiency (more with poor drive coverage). A destroyed hunter drops about 30 fuel, a salvaged wreck 60. So late in the run a station sells 1 to 9 jumps, and each hunter kill pays about one jump.
- **Fuel floor** (requirement 304, `Balance.StationFuelPerMillion` 100, `StationFuelMinimum` 10): every trade station keeps at least one worst-case relay jump for sale: a fleet of the next tier, 10 LY, 70 % drive efficiency. That is 10 fuel at tier 1, 30 at tier 7 and 100 at tier 12. A system has 2 or 3 trade stations (the start 1), so it always sells enough for the next jump, and the random stock adds more. Trade ships do not take the floor away; players can buy all of it. So a run never gets stuck on fuel, and fuel above the floor (an escape, a spare) still comes from hunters, mining and lucky stations.
- Money is not the limit (a jump costs about 2 % of a mission); the stock is. Hunters and hyperium asteroids are now the best sources above the floor.
- Factions (requirements 655 and 657): from heat 75, stations charge up to 2 × for fuel, and from heat 90 each station refuses with chance 0.5. A player who stays until heat 90 can lose the floor of a refusing station. Buy the next jump before the Hunt stage (75).
- Hyperium events cost 20 + 5 per tier fuel (80 at tier 12, about 2.5 jumps). That is now a real price. No change.

### 6. System scaling

The run map of spec section 74 replaced the open galaxy that these findings measured: every system now has the tier of its band (1, 3, 5, 8, 10, 12 with 6 steps), there are no faction home systems, and the hunter floor is the peak tier (requirement 305). Requirement 303 (the peak tier cap) is removed. The findings below stay as the record of why.

- Measured run map (`maptiers`): by jump distance the low tiers are 1 | 1–3 | 3–5 | 6–7 | 9 | 10–11 | 10–12 | 9–12. The main route reaches tier 12 after 6 jumps. `HotCargoTierCap` holds for all normal systems.
- **Bug:** faction home systems (tier 13 or more) keep their tier and can sit 2 jumps from the start. A short visit raised the peak tier from 5 to 13 and so the tech value four-fold (and the Buyer score with it). **Change:** the peak tier counts a system only up to start tier + 2 × (sector index − 1) (requirement 303). A home system stays dangerous: its hunters use its own tier.
- The new economy keeps a fleet of tier T + 1 affordable in each sector (income about 2.2 × TVM(T), fleet step about 0.5 to 0.75 × TVM(T)), so the +2 tier step per jump fits.
- **Danger at the Buyer:** hunters used the tier of the current system, so a player who took low side routes met weak hunters late, and could meet the Buyer in a tier 9 or 10 system. **Change:** hunters (every stage response and strike wave) start from at least the main route tier of the sector index, the same route tier as the peak tier cap, up to the final sector tier (`Hunters.RouteTierFloor`, requirement 305). Missions in a low side system still pay its lower tier, and the peak tier (so the tech value and the score) stays low, so a side route is now the harder and poorer path, as in FTL.

### 7. Hunter bounty

- Hunters give no fame (no kill fame, measured 0 at every tier) and no money reward, but their wrecks pay about 10 % of their value in salvage (1 std at `RewardScale` 1), and 30 to 60 fuel.
- **Recommendation: no bounty.** Kill fame would add heat, so a fight would call the next wave (a loop). A money bounty would make repeat Strike waves (every 180 s, up to 12 hunters) a farm. Salvage already pays, and it takes time to collect under pressure, which is the trade-off we want.

### 8. The Pursuit (spec 900 to 949)

The Pursuit changes hunter strength and adds heat events. The budget above still holds: the Strike comes after about 6.3 to 7.5 missions per sector.

Modelled with the numbers of section 4 (8 units, multiplier 1.2: one typical mission is about 11.8 heat with its contract and its time, time 1.37 heat per minute):

| Pursuit part | Rule | Heat per sector | Missions before the Strike |
|---|---|---|---|
| Reporting scout | `ScoutChance` 0.5 × `ScoutReportHeat` 15 × an escape share of about 0.5. Warning (40) starts in every sector, because it is above the highest carried heat (25). | +3.75 | −0.3 |
| Natural outage | 120 s without gains: time 2.7 + about 0.7 missions (6 missions in 17.5 min) × 8.5 (fame and contract) = about −9 in the sector where it runs. 1.9 per run (`PursuitModel.ExpectedCapped(6, 0.5, 2)`), so about −2 per sector on average. | −9 there | +0.7 there |
| Hacker outage | 240 s: about −17 in that sector. It comes in 82 % of runs (1 − 0.75⁶), at most once, and costs 0.5 × TVM: 1 to 1.5 typical missions of money. | −17 there | +1.5 there, if bought |
| Ramp and fleet factor | Fewer hunters early (× 0.75 in sector 1, × 1 at the Buyer), ± 15 % by fleet value. Hunters give no fame, so no heat change. | 0 | 0 |
| Blockade | No heat change. Parked ships make the relay a watched relay (−75 % instead of −85 %): about +10 heat in the next sector if the players do not lure them away. At most 2 per run. | +10 next sector, rare | −0.8 there |

- Run average: scouts (+3.75 per sector) and outages (−2 per sector) leave about +1.7 heat per sector. The Strike comes about 0.15 missions earlier than in the section 4 table: about 6.3 missions after a watched relay. A sector with an outage gives about 0.7 more, a sector with an escaped scout about 1.3 fewer. That is the spread that the Pursuit wants: the heat clock varies, the budget holds.
- Limit: the escape share of scouts and the hacker buy rate are guesses. Check them against telemetry (`TELEMETRY.md`, heat events by source) when real runs exist.

### 9. Relay lockdowns and the stash (spec 950 to 976)

Units as above: one event money unit is about one standard mission's pay before `MissionMoneyScale` (requirement 73; since finding 11, two thirds of a mission's pay); a typical mission pays 3.6 std.

- **Lockdowns are rare:** `ChancePerSystem` 0.15 per unvisited neighbour, at most 2 per run and 1,200 game seconds apart (the Pursuit pacer), from sector 2. With 2 to 3 unvisited neighbours per system, a mark comes about every 2 to 3 sectors, so a run of 8 sectors sees 1 or 2. The players see the mark and can route around it.
- **Closed:** 7 minutes of waiting is about 8 heat (1.2 per minute × 1.2). That is small; the price is time.
- **Toll:** 0.6 + 0.006 × heat units: 0.6 std at heat 0, 1.2 std at heat 100. Less than half a typical mission. A fleet that cannot pay stays and loses. The toll rises with heat, so a hot fleet pays more.
- **Pirates:** price 1.2 std (a third of a typical mission). A sure deal at the full price; half the price never works. Cargo counts at 0.8 × its buy price, so fuel bribes cost more than credits. The fight is 2 to 3 ships at the system tier (more in co-op), with salvage (about 1 std each, finding 7).
- **Stash:** loot = a cache ship whose hold has processors worth 3 std money at their buy price (requirement 973; was 3 std money) + twice a standard mission's fame (finding 10), and with chance 0.5 one tech unit (1.1 to 2.2 typical missions, so about 4 to 8 std). Expected loot when not found first: about 3 + 0.5 × 6 = 6 std. Found first: 10 % at the offer, +4 % per minute, so the expected value is 5.4 std at once, 3.9 std (a typical mission) after 6 minutes and 0.6 std at the cap. Half of the found-first cases are an ambush of 2 hunters (tier + 1). The stash pays more than a mission only when the players go quickly, which is the decision we want.
- Heat: the loot fame (2 std) adds about 3.4 heat (1.425 per std fame × 1.2). The contract adds flat heat 2. No retune of the heat budget.

### 10. Hot Cargo mission pay and offers

The co-op playtest of 14 and 15 November logged 20 Hot Cargo station offers in 11 types, and the players took 2 of them (a chain stage and a Discreet Bounty). They took vanilla bounties, asteroid fields and pirate bases. At its own tier, Fleet Assault paid 1.46 std money (a pirate base 2.22) and Escort 1.92 (a station rescue 2.31). Survey, the chain stages and the Courier Job paid 1.0 to 1.25 std money, about as much as an exploration, with more risk.

`tools/balance/missions.py` reads the content list from a log of the game test `content-check` (each content mission's money and fame factors, its offer chance and its gates, at the default tunables) and the vanilla multipliers from the game data, and prints the table below. The vanilla peer of each type is a design judgment (same risk and time); the script names it in one list.

- **Rule: pay at least the vanilla peer, at the mission's own tier.** Vanilla station rescues and base attacks spawn 1 to 4 tiers above the system, so on the board they show more money in system-tier std (measured: a pirate base 5.3, a rescue 3.3), and their enemies are that much stronger. A Hot Cargo fight at the system tier compares at its own tier.
- **Kill fame.** Vanilla targets also pay kill fame (a typical mission: 3.4 std fame, about 1.4 of it from kills). Outpost Siege, Claim Jumpers, Listening Post and Mining Escort fight C# waves that pay none, so their reward fame is 3 (the peer's 2 plus about 1 for the kill fame).
- **Changes:** Escort, Fleet Assault, Outpost Siege, Repossession, Claim Jumpers, Listening Post and the chains' station stages: 2× money, 2× fame (3× for the three wave missions). Prototype fame 2×. Survey 1.25× money, 1× fame. Courier fame 1× (was 0.5). Stash loot fame 2× (half the stashes are empty, so 1× expected). Event missions: Freighter Under Fire 2× and 2×, the event bounty 1× money, tows 1× fame. Unchanged, already at or above their peer: the Discreet Bounty (2×), Sunside Ore, Salvage Rights, Hold the Pass, Sundive, Raid the Lair, Collect a Debt.
- **Claim Jumpers time and pay** (spec 137). Since the playtest of 2026-11-30, the goal is ore, not time: the barge's free room, at most `ClaimJumpers.OreGoal` 60. With the Ore Tender's measured rates (requirement 1870: 35 ore in about 70 s of hyperium, 50 s of sulfur, 25 s of iron) that is about 2 minutes of hyperium, 85 s of sulfur, or 40 iron (a full hold) in 30 s, plus the fight with three waves; the job ends only when the last raider is dead. So a claim takes about 1.5 to 3 minutes on station, near the typical 2.9-minute mission of the model, and the old 4-minute hold-out was longer. The pay stays 2× money and 3× fame; leave early pays the ore share. Iron fields are the short end; revisit the goal for each ore if telemetry shows that iron claims end too soon.
- **Heat.** Fame is heat (1.425 per std fame × the tech multiplier), so a Hot Cargo mission now adds about the heat of a vanilla mission of its kind. The Survey and the Courier Job lose their low-heat character: one more std fame, about 1.7 heat. The model's typical pick (3.57 std money, 3.42 std fame) does not change, so the Strike still comes after about 6 missions per sector.
- **Offers. Rule for enough types:** no Hot Cargo type shows in more than half of the systems (spawn chance at most 50 %), so the players meet a type at most every other system on average. No Hot Cargo mission has a tier gate (the only tier-like condition, `IsInitNode`, keeps the Deep Space nebula out of the start system, which is never a Deep Space system), so every tier offers the same types: 12 board types with a plain per-system chance, plus the Courier Job (50 % at the first trade station), the chains, the debt collection and the 3 archetype missions. So every tier has enough types. **Change:** every one of the 12 to 50 % (was 15 % to 60 %; the Discreet Bounty went down from 60 %), and the Stash offer to 50 % (was 35 %). The archetype missions keep 75 to 80 %: each defines its rare system type, so it does not repeat from system to system.
- **Measured** (`balance-census`, the same route as before): 4 to 10 Hot Cargo offers per system, 24 to 43 % of the board (was 3 to 4, 12 to 20 %). The boards hold 17 to 28 offers (was 20 to 25). On this route Prototype showed in 6 of 7 systems and Escort and Fleet Assault in 5 of 7 (expected 3.5 at 50 %): within chance for one route (Prototype about 6 %); telemetry over more runs will show it.

### 11. Salvage against missions

In the co-op playtest of 14 and 15 November, salvage and captures were 72 % of the players' wealth, and missions and tech sales 28 %. The players paid 84 % of their building from storage. Over systems 1 and 2 (both players, `wealth.py` of the playtest report): salvage builds about 528k, mission money 186k (25.0k + 24.0k + 72.4k + 64.4k).

- **Salvage cut** (spec 1247): a part that breaks on a ship that the players did not build drops 40 % less loose salvage (`Debris.SalvageDropFactor` 0.6), in every tier. Expensive components (base price 1,000 or more: enriched uranium, processor, diamond) drop only 15 % less (`SalvageComponentDropFactor` 0.85, spec 1832). This cut is for weapon breaks only since 2026-11-24: a laser break drops 90 % of a part's resources for sure, and steel and coil roll with `LaserBaseDropFactor` 0.75 (spec 1834). Measured on "fast" with 4 pirate ships cut up by salvage beams: the loot value rises about 2.4× at tier 1 and 1.9× at tier 3, mostly from enriched uranium, coil2 and processors. Weapon-broken ships drop as before. Deconstruction refunds, storage contents and parts that float free do not change.
- **Mining** (spec 1248): asteroid ore +20 % for a break by weapons or a collision (`MiningYieldFactor` 1.2), +30 % in total for a mining laser (`LaserMiningYieldFactor` 1.3). The game tells the two apart: a laser drops ore at 100 %, a weapon at 10 %.
- **Mission money** (spec 4): × `Journey.MissionMoneyScale` 1.5, for every mission (vanilla and Hot Cargo), on top of finding 10. Fame (heat), fees, event money, the Buyer and tech value do not change.
- **Math.** After the cut, the same salvage pays 0.6 × 528k = 317k (211k less). The playtest players keep their total when f × 186k = 186k + 211k, so f = 1 + 0.4 × 528 / 186 = 2.14. Vanilla uses 2 when salvage is off (`SalvagingDisabledMoneyRewardFactor`). Chosen (Yarden): **1.5**. Then the playtest mix earns 317k + 279k = 596k, 83 % of 714k. A player who only salvages earns 60 %; a player who only follows missions earns 150 %.
- **The model** counts only hunter salvage (1.5 kills per sector, about 7 % of its income), so its mission player earns about 1.5 times as much: 2.8 to 3.0 × the tier's ship value per sector (was 1.9 to 2.1), and a tech unit is worth 0.7 to 1.6 typical missions (was 1.1 to 2.4). The Strike still comes after about 6 missions, because fame does not change. Finding 1 cut `RewardScale` 2 → 1 because six missions paid about 4 × TVM per sector; 1.5 goes halfway back. The difference: finding 1 counted mission money only, and the playtest showed that salvage, not missions, paid for most of the building. Risk: money becomes less of a limit for a player who only does missions, and tech sales matter less next to missions. Check with telemetry; the factor is a tunable.

### 12. Six steps to the Buyer (spec section 74)

The run map has 6 steps by default (was 8 sectors on the open galaxy), and the tier rises from 1 to 12 in 5 jumps (1, 3, 5, 8, 10, 12). Each sector still has the same heat, missions and time, so the per-sector findings hold: about 6 missions to the Strike, income about 3 × the tier's ship value per sector, and the fleet keeps up with the tier.

- **Run totals.** Income 5.6 million (was 9.4 million with 8 sectors), 1.75 hours of play (was 2.3). The base blueprints now cost 24 % of a run's income (was 15 %), so a player unlocks fewer of them. No change: a shorter run with fewer unlocks is the intent.
- **Tech value.** The value grows with game hours and notoriety, so a run of 6 sectors ended at 0.65 × TVM(12) at the Buyer, not the target 0.8, and the score fell by a quarter. **Change:** `TechShipFractionPerGameHour` 0.10 → **0.14** and `TechShipFractionPer100Notoriety` 0.05 → **0.07**, both × 1.4 (7 jumps of the old run ÷ 5 of the new one). Now 0.34 of a ship at sector 1, 0.53 at sector 3, 0.81 at the Buyer; a unit at the Buyer is 4 × 0.81 × TVM(12) ≈ 2.6 million, and the model score is 25 million (was 28.5).
- **Pursuit events.** The natural outage rolls in sectors 2 to 5: 4 rolls at 0.5 with a cap of 2 give about 1.6 a run (was about 1.9 with 6 rolls). The hacker rolls in the same 4 sectors. No change; check with telemetry.
- **The lockdown line** (spec 2557 to 2566) adds heat only through closed systems: a jump into one keeps all heat, and hunters wait there. A run that moves forward meets neither, so the heat budget of finding 4 holds.

### 13. Missions left behind and late pay (spec section 78)

Playtest 2026-11-30: missions of past sectors stayed in the log, and pay that waited at a station was lost with the jump (requirement 2567). Now a mission that falls behind the line ends (requirement 2700), and finished work can still pay.

- **Late pay.** Expected value of a finished job that the players leave unpaid = chance × share of its money. Neutral standing at heat 0: 0.75 × 0.65 ≈ 0.49 of the pay. Best case (top reputation, heat 0): 0.85 × 0.8 = 0.68. Worst case (hated, heat 100): 0.65 × 0.5 ≈ 0.33. So collecting at the station always pays more than leaving (pillar 2209): a late pay saves the trip back, not money. Fame and reputation of the mission never come late, so the heat budget (finding 4) does not change.
- **Standing loss.** A guard job left behind costs 1 standard mission reputation with the client, about one mission's gain; another job costs 0.25. The corporate ally and rival trade 0.5 for a guard job. These are small next to the 500 reputation of shelter (spec 643): leaving one job does not close a shelter that the players earned.
- **Stash and paid contracts.** A paid stash rumour no longer pays a bonus of 2 × the fee at the station (requirement 977): the fee (0.2 std) is the price of the lead. Expected stash value at once falls from 5.4 std + 0.2 std net to 5.4 std − 0.2 std; the stash still pays more than a mission when the players go quickly (finding 9).
- **Stash as cargo.** The 3 std of money became processors at their buy price in a cache ship (requirement 973). The players get less than that: a wrecked hold drops only part of its cargo (vanilla drop rates and `Debris.SalvageDropFactor`, finding 11), crew salvage costs time, and a station buys below its sell price. A careful salvage keeps the most. So the cash value is about 2 std, less with a rough wreck. Open: raise the cache `Value` in `mod/events/hulks.rules` if telemetry shows that the stash stops being worth the detour.

### 14. Escort distances from the game (spec 64)

- **Playtest 2026-11-30:** a chain escort flew far ahead of the player, through raiders that did not shoot it, waited far away and went on before the player came close.
- **Measured** (`ship_stats`, all 800 vanilla combat ships of tiers 1 to 18): direct-fire weapons reach 260 (median, tiers 1 to 6) to 450 (tiers 13 to 18), the control room sees about 410, radar reaches 1,800 to 2,450, the median top speed is 77. The guard radius was 1,500: six weapon ranges.
- **Cause of the silent raiders:** the ambush spawned 1,800 ahead of an escort that could be 1,500 ahead of the player, so past the game's live range (2,500) of every player ship: frozen in stasis.
- **Changes:** the escort keeps the pace of the nearest player ship, at most `EscortPaceGap` 260 ahead (one weapon range); it waits alone past `EscortGuardRadius` 400 (the control room's sight) and goes on within 260; `EscortAmbushLead` 1,800 → 1,500, so every raider spawns live (requirements 1887 to 1889).

### 15. Close the Pass: time to kill the convoy (requirement 2446)

- **Playtest 2026-11-30:** "too hard; it should take them a bit more time to reach their destination, otherwise I can't feasibly kill them in time." The tier 3 convoy ran its 2,600 to the exit ring in about 40 s.
- **Measured** (`kill_time`, one combat ship of the sector tier against one freighter): 29 to 61 s when the hull fits the tier (median 40 s), 110 to 142 s at tier 3 and 206 to 596 s at tier 1, where the freighters are tier 3 hulls (vanilla has no smaller trade ships). Trade hulls fly 54 to 84.
- **Change:** the convoy's run time = 1.5 × (29 s to reach it + 2 freighters × 40 s) = `ClosePassRunSeconds` 165 s, × `ClosePassRunFactorPerHullTier` 2.6 per tier the hulls are above the convoy tier (429 s at tier 3). A speed cap, not more health or weaker raiders.

### 16. Three sectors, one evening

- **Why.** No recorded run has reached the Buyer. The three finished sectors of the co-op playtests of 12 to 14 November took 58 to 111 game minutes each, against 17.5 in the model, so six sectors do not fit one evening (`Journey.RunSectorCount`, spec 2204).
- **Change:** `RunSectorCount` 6 → **3** and `FinalSectorTier` 12 → **5**. The tier still rises by 2 a jump (1, 3, 5), so each sector plays as before and the danger that players meet at the Buyer is what they met in the old third sector. The middle band has 3 systems, so the route stays a choice.
- **Not changed:** heat, pay, blueprint prices, tech value. The model below keeps 17.5 minutes a sector, so its run totals (income, tech value at the Buyer, score) are low for the real pace. Tune them after a finished run, not before.
- **Pacing.** The natural outage and the hacker roll in sector 2 only. A relay lockdown never comes: the Buyer's system never locks and the roll starts in sector 2.
- Co-op uses the shipped defaults for the galaxy (spec 2414), so this change is the only way to play three sectors in co-op.

### 17. Dialog gambles become clear deals (requirement 2622)

A page choice no longer rolls. Each deal keeps about the average of its old roll. Where the sure result is better, the price went up; where it is worse, the choice says so. Averages at heat 50 and 4 tech; money in event money units.

| Choice | Old average | New, for sure |
|---|---|---|
| Checkpoint: private fee | 0.6 money: heat −6 | 0.7 money: heat −10 |
| Checkpoint: scan | caught 65 % (no tech: 25 %) | caught with any tech, free with none |
| Checkpoint: run | heat +13, 0.4 patrols | heat +10, the patrol |
| Data Broker: sell copies | the price, heat +4 | the price |
| Running on Empty: overcharge | 0.8 money, heat +2.4 | 0.95 money, heat +8 |
| Running on Empty: take cargo | 18 steel, 6 coil, heat +13, 0.4 raider groups (tier 1) | 20 steel, 6 coil, heat +15 |
| The Defector: bring her aboard | 0.7 crew, heat −6, 0.3 patrols | 1 crew, heat −10 |
| Wanted Broadcast: jam | heat −3.5, 0.3 bounty hunter fights | heat −5 |
| Wanted Broadcast: ignore it | a fight 57 % of the time | removed: "Let them come" is the same fight |
| Smugglers' Den: transponder | 1 money: heat −26 | 1 money: heat −28 |
| The Informant: lean on him | heat −1.5 | heat −15, reputation −0.5 |
| Old Handshake: answer | 0.35 tech, 0.35 guards, heat +6 | 1 tech, the guard, heat +20 |
| A Clean Record: credits | 0.9 money: 73 % clear, heat +4 | 1.0 money: clear |
| Decoy Run: hire | 0.5 money: 61 % clear, heat −6 | 0.65 money: clear, heat −10 |
| Decoy Run: sensor ghost | 55 % clear, heat +2 | clear, heat +5 |
| Dead Courier: recover | 1 tech, 0.2 patrols | 1 tech, the patrol |
| Vault Coolant Leak: crew | 0.4 crew and 15 % hull damage | 1 crew |
| The Black Box: offer to the corporation | heat −10, 0.65 ambushes one system later | heat −30, the same as the whole hunter route branch (−15 twice) |

- **Not equal on purpose.** The scan, the run and the Dead Courier are harder than before for a fleet with tech: the fight is now the stated price. Old Handshake gives more tech, because all three old results happen at once. The Black Box deal is better than its old average. Check these four in a playtest first.
- **The Magpies:** the bluff with a sensor array is gone (60 % free, 40 % one crate or a fight). Pay or fight stay.
- **The Fence's Ledger:** Mara buys one crate at 1.33 × the tech value, once, instead of any number of crates on later visits. The run map has no way back, so the later visits did not happen.

## Changes

| Tunable or rule | Before | After | Requirement |
|---|---|---|---|
| `Journey.RewardScale` | 2.0 | 1.0 | 4 |
| `Journey.TechCostScale` (new) | 1 (vanilla) | 2.5 | 301 |
| `Heat.HeatPerStandardMission` | 15 | 1.425 | 25 |
| `Heat.HeatPerGameMinute` | 2 | 1.14 | 24 |
| `Heat.Stages` | Warning 25, Patrol 50, Hunt 75, Strike 100 | Warning 40, Hunt 75, Strike 100 | 30 |
| Heat for fame above the cap | none | uncapped fame heat | 302 |
| Peak tier | any system tier | at most start tier + 2 × (sector − 1); removed with the run map (every system has its band's tier) | 303 |
| `Missions.EscortHeatChange` | −15 | −8 | 36 |
| `Chains.StationChance` | 1 | 0.6 | 160 |
| `Chains.MaxNewChainsPerSystem` (new) | no limit | 2 | 160 |
| `Hunters.MinFuel` | 40 | 60 | 192 |
| `Hunters.RouteTierFloor` (new) | system tier | at least the route tier of the sector index; since the run map, at least the peak tier | 305 |
| Hyperium price | 50 | 150 | 300 |
| Hyperium stack | 20 | 10 | 300 |
| Station fuel stock (typed, untyped) | 80–90 %, 0–10 % | 25–40 %, 0–2 % | 300 |
| Jump fuel cost (map, local) | 1 per 100 mass per 10 LY, 25 km | per 5 LY, 12.5 km | 300 |
| `Balance.StationFuelPerMillion`, `StationFuelMinimum` (new) | no floor | 100 per million of the next tier's ship value, at least 10 | 304 |
| `Pursuit.EarlyShipFactor`, `LateShipFactor` (new) | 1 | 0.75 in sector 1 → 1 at the Buyer | 901 |
| `Pursuit.EarlyIntervalFactor`, `LateIntervalFactor` (new) | 1 | 1.5 → 1 (repeat Strike waves) | 901 |
| `Pursuit.FleetFactorPerDoubling`, `FleetFactorMax` (new) | none | ± 15 % hunter ships by fleet value | 902 |
| `Pursuit.ScoutChance`, `ScoutReportHeat` (new) | none | 0.5, +15 heat | 910, 912 |
| `Pursuit.OutageChance`, `OutageSeconds` (new) | none | 0.5 per sector, at most 2 a run, 120 s | 920, 921 |
| `Pursuit.HackerChance`, `HackerOutageSeconds`, `HackerPriceShare` (new) | none | 0.25, 240 s, 0.5 × TVM | 930, 931 |
| Hot Cargo mission money × std (Escort, Fleet Assault, Outpost Siege, Repossession, Claim Jumpers, Listening Post, chain station stages) | 1 to 1.75 | 2 | 139, 160 |
| Mining Escort money and fame × std (new) | none | 2 and 3 (its waves pay no kill fame), peer: station rescue | 1867 |
| Hot Cargo mission fame × std (same, Prototype) | 1 to 1.5 | 2; 3 for waves without kill fame | 139 |
| Survey, Courier Job, Stash loot fame × std | 0.75, 0.5, 1 | 1, 1, 2 | 85, 139, 973 |
| Survey money × std | 1 | 1.25 | 139 |
| Event missions: Freighter Under Fire money and fame, event bounty money, tow fame × std | 1.5 and 1, 0.75, 0.75 | 2 and 2, 1, 1 | — |
| `Mechanics.<Mission>Chance`, Escort, Fleet Assault, Discreet Bounty spawn chance | 15 to 60 % | 50 % | 131 |
| `Stash.OfferChance` | 0.35 | 0.5 | 970 |
| Stash money loot (`Stash.LootMoneyFactor`, removed) | 3 × std money, paid at the site | a cache ship with processors worth 3 std at buy price (`stash_cache` `Value` in `hulks.rules`); the tech unit floats as a crate | 973, 1127 |
| `Debris.SalvageDropFactor` (new) | 1 | 0.6 | 1247 |
| `Debris.SalvageComponentDropFactor`, `SalvageComponentPrice` (new) | 1, — | 0.85, 1000 | 1832 |
| `Debris.MiningYieldFactor`, `LaserMiningYieldFactor` (new) | 1, 1 | 1.2, 1.3 | 1248 |
| `Journey.MissionMoneyScale` (new) | 1 | 1.5 | 4 |
| `Journey.RunSectorCount` | 8 | 3 (finding 16; was 6) | 2550 |
| `Journey.FinalSectorTier` | 12 | 5 (finding 16) | 2552 |
| `Tech.TechShipFractionPerGameHour`, `TechShipFractionPer100Notoriety` | 0.10, 0.05 | 0.14, 0.07 | 19 |
| `Factions.AllyHeatFactor` | 1.5 | 1.2 | 641 |
| `Factions.AllyMoneyFactor` | 1.3 | 1.2 | 642 |
| Convoy reward sort value | int.MinValue (the sum wrapped) | 0 | — |
| Pay that waits in a system the players leave | lost on the relay jump | when the system falls behind: one roll at the next station of the client, 65 % to 85 % chance, 50 % to 80 % of the money (`Settle.LatePay*`) | 2567, 2705 |
| Contract bonus of a mission without a pay step (stash, Off the Books) | 2 × fee | none | 102, 977 |
| `Missions.EscortGuardRadius` | 1,500 | 400 | 1881, 1888 |
| `Missions.EscortPaceGap` (new) | escort at full speed | 260 ahead of the nearest player ship | 1887, 1888 |
| `Missions.EscortAmbushLead` | 1,800 | 1,500 | 1889 |
| `Worlds.ClosePassRunSeconds`, `ClosePassRunFactorPerHullTier` (new) | convoy at its own speed (about 40 s) | 165 s, × 2.6 per hull tier above the convoy tier | 2446 |

## Dependencies on other areas

- **Run modes (spec 680 to 683):** the difficulty table multiplies these defaults at each read (heat rate, hunter ships and tiers, fees, tech value). The vanilla defaults (Easy, Fast, Standard) are 1, so the numbers here hold for them. On the Normal economy, missions pay half of Fast, fees cost 1.2 × and the tech value is 0.9 ×: income is then about 1.1 × TVM(T) per sector, close to the need.
- **Vault (Tech Vault of 1 tile, 4 units per vault, 2 vaults at start; spec 1540):** the start stays at 8 units, so the heat multiplier (1.2) and the budget above hold. If the start changes, check `Heat.HeatMultiplierByUnits[start units]`: the budget scales with it.
- **Scaling (enemy count multiplier for co-op):** more hunters per wave means more salvage and fuel, and more danger. The heat budget is per sector, not per player, so co-op income per player drops (rewards split). Revisit `RewardScale` for co-op with telemetry.
- **AI2:** the salvage numbers assume destroyed hunters. Hunters that flee (requirement 195) take their fuel and drop nothing.

## Open questions

1. Resolved: hunters use a floor of the main route tier (requirement 305). The fame title prototype of run modes is removed.
2. Co-op: rewards split between players, but heat and hunter counts do not. Telemetry should show if co-op needs a higher `RewardScale`.
3. The model assumes 6 missions in 17.5 minutes. Telemetry should give the real mission time and the real share of base attacks (the biggest fame and heat).
