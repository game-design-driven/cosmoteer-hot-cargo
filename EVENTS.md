# Hot Cargo events

FTL-style choice events for the Hot Cargo run. Spec requirements 67 to 87 (`spec/22-events.md`) describe the system. This file holds the design and the catalog.

## 1. Goals

- Each event asks one question about the core loop: **hold or sell** the tech, **move on or burn** time and heat, **risk the cargo** or pay to keep it safe.
- Events feel like the game: comms-style window, vanilla ships and missions, vanilla resources, reward lines in the game's colors.
- Choices matter: a sure cost on the button, a hidden roll behind it, and conditions that unlock better options (FTL's blue options).
- Text is short and readable at a glance: 2 to 4 sentences, second person, no lore dumps.

## 2. How events work

### Triggers

| Trigger | When | Limits |
|---|---|---|
| Arrival | `ArrivalDelaySeconds` (6 s) after the first arrival in a system, with chance `ArrivalEventChance` (60 %). | Cooldown, per-system cap. |
| Signal | A player ship comes within `SignalTriggerDistance` (900) of a signal POI ("?" icon). The POI goes away. A signal wreck (13, 15) opens no page: a real wreck spawns at the signal (spec 2353). | None: the player chose to go there. 1 to 2 signals spawn in 80 % of systems. |
| Station | The first trade station that a player ship comes within `StationTriggerDistance` (1,500) of, once per system visit, with chance `StationEventChance` (50 %). | Cooldown, per-system cap. The Buyer station never triggers it. |
| Callback | The Arrival point of a new sector, before the Arrival roll, while a memory waits (spec 2504). The picked callback rolls its own `CallbackChance`. | The pacer kind `Callback` (4 per run, 900 s gap), each kind once per run, cooldown, per-system cap. |

- Cooldown: Arrival and Station events wait `CooldownSeconds` (120 game s) after the last triggered event of any kind, and after the start of a run. No event opens at the start of a run.
- First system of a run: it has no jump in, so its Arrival roll comes when the start cooldown ends (120 game s). Its Arrival and Station chances are × `FirstSystemChanceFactor` (1.5): 90 % and 75 %. Its Station roll waits for the start cooldown instead of being used up. System 1 then has an event in about 97 % of visits that reach a station (1 − 0.10 × 0.25), 90 % without a station. Before: about 50 % (the Station roll alone, and less when a station sat inside the start cooldown).
- Per-system cap: `MaxEventsPerSystem` (2) Arrival and Station events per system, all visits together.
- A trigger picks one eligible event by weight. Eligible means: the trigger matches, the event has not reached `MaxPerRun` (default 1), and its `Need` is met.
- Players see one event page at a time. A signal, relic, Wanted or chain page opens over a hail that nobody has open; the hail comes back after it (spec S22-1). Arrival and Station rolls wait while a hail waits.

### Choices and outcomes

- 1 to 4 choices. Each choice has an optional sure **Cost** (shown on the button and always paid), an optional **Need** (greys the button out with the reason, or hides it), and 1 or more weighted **Outcomes**.
- The game rolls the outcome when a player chooses. Weight = `Weight + WeightPerHeat × heat + WeightPerTech × fleet tech`, never below 0. The roll seed comes from the sim when the page opens, so all co-op clients get the same result.
- Outcome effects: money, money in tech value, fame (gain or loss), heat, reputation with the system's faction, the Buyer price, tech units (through the vaults), crew, vanilla resources (what a full hold does not take drifts loose beside the chooser's ship, spec 2385), hull damage, spawned ships (content spawns, some with a mission), story flags, and a follow-up page (`Next`).
- Needs can also check how old a flag is (`FlagAges`, in sectors) and how many sectors are left before the Buyer (`MinSectorsLeft`, `MaxSectorsLeft`). A cost can grow with heat (`MoneyPerHeat`).
- After the choice, the window shows the outcome text and one line per effect, in the colors of vanilla reward lines.
- Co-op: each player sees which option the others hover. A mode button switches between "first pick decides" and a vote (spec requirements 600 to 608, `spec/32-shared-choices-in-co-op.md`).
- Story chains (CHAINS.md) use the same window for their pages. Chain pages live in the chain pages of `mod/content/Chains` (spec 77), have no trigger, and each outcome gives a `ChainResult` that the chain stage handles.

### Units and balance

- **Event money unit**: 1 = the middle of a standard mission's pay at the sector tier, times the economy reward factor and `RewardScale`. On the default economy it is about 5,000 credits at tier 1, a third of one Stolen Tech at the start (15,000). It grows with the tier, so late events stay relevant.
- **Fame unit**: 1 = a standard mission's fame. Fame adds heat through spec 25, like a mission.
- **Heat**: plain heat points. A stage starts every 25.
- **Resources**: `Amount + PerTier × (tier − 1)`.
- Rewards stay below a vanilla mission of the same tier (0.3 to 0.8 units) unless the player pays with risk or tech. An event takes seconds, not minutes, so it must not replace missions.
- A new career starts with about 10,000 credits after the starter ship. Costs at sector 1 stay at 0.5 units or less.
- Every choice that pays tech also needs 1 tech left over (`Need { Tech = 1 }` next to the cost), so a click never sells the last crate by accident. Fights can still lose it.

## 3. Catalog

Generated from `mod/content/Events/*.cs` (`python3 tools/gen-catalog-docs.py`). Percentages are at default weights; `w` shows heat- or tech-dependent outcome weights.

<!-- BEGIN GENERATED: events-catalog — tools/gen-catalog-docs.py (do not edit by hand) -->
### Arrival (27)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **A Lab That Won't Take No**<br>`research_shakedown` | w 6+0.1×heat; carrier `LabShip`; ResearchTrade; sector 2+; 2+ tech | **Trade {value} (worth {value}) for research worth {value}** (cost: offer crates; need: 1+ tech): unlocks research<br>**Pay them to forget you** (cost: 0.6 money): nothing<br>**Refuse**: heat +20 |
| **Apprentice**<br>`apprentice` | w 5; carrier `Recruit` | **Let them follow**: effect `apprentice`<br>**Not now**: nothing |
| **Corporate Checkpoint**<br>`corporate_checkpoint` | w 8+0.15×heat; carrier `CustomsCutter`; sector 2+; heat 10+; options: A private fee for the inspector (0.6 money), One crate as a "seized sample" (tech, sure), Transmit the forged transponder codes (sure, heat -10, clear `fake_codes`) | **Settle it quietly** (options ≥1; gamble): 80%: heat -10 / 20%: heat +10<br>**Submit to the scan and hope** (gamble): w 60 -8×tech: nothing / w 20 +8×tech: → `checkpoint_caught`<br>**Run the checkpoint** (gamble): 60%: heat +15 / 40%: heat +10, spawn `CorporatePatrol` |
| **Data Broker**<br>`research_buyer` | w 6; carrier `BrokerShip`; ResearchSale; sector 2+ | **Sell copies for {value}** (gamble): w 80: nothing / w 20 +0.2×heat: heat +15<br>**Keep your data**: nothing |
| **Dead in Space**<br>`broken_down` | w 8; carrier `BrokenFreighter`; options: Steel plating (25+5/tier steel), Coils (5+1/tier coil) | **Hand over the selected parts** (options ≥1): 0.5 money, fame +0.3, rep +0.5<br>**Tow them to the nearest station** (need: part: tractor_beam_emitter): mission `tow_job`<br>**Strip their cargo while they cannot run**: heat +10, rep -1, steel<br>**Leave them for someone else**: nothing |
| **Distress Beacon**<br>`distress_beacon` | carrier `BrokenFreighter` | **Answer the call** (gamble): 40%: 0.4 money, fame +0.3 / 20%: fame +0.3, crew +1 / 20%: spawn `Raiders` / 20%: → `broken_down`<br>**Scan the tender before you go in** (need: part: sensor_array; gamble): 55%: 0.5 money, fame +0.3 / 25%: nothing / 20%: → `broken_down`<br>**Ignore it. You have your own problems**: nothing |
| **Freighter Under Fire**<br>`siege` | sector 2+ | **Go help them**: mission `freighter_siege`<br>**Stay out of it. A fight means attention**: nothing |
| **Join Request**<br>`join_request` | w 5; carrier `Recruit` | **Take them in** (cost: 1 money): effect `join`<br>**Not now**: nothing |
| **Pirate Toll Gate**<br>`toll_gate` | carrier `TollGunship`; sector 2+; options: Credits (0.3 money), Steel (30+6/tier steel), Crew who join them (crew) | **Pay the toll** (options ≥1): nothing<br>**Pay double, and they report you heading the wrong way** (options ≥2): heat -20<br>**Run the gate**: heat +15, spawn `TollGuards` |
| **Refugee Convoy**<br>`refugee_convoy` | carrier `ConvoyLead`; sector 2+; options: Take refugees aboard (fame +0.15, heat +5, rep +0.5, crew +1), Fuel and food for the trip (15+3/tier hyperium, fame +0.3, rep +1) | **Help them** (options ≥0.5): nothing<br>**Sell their position to the corporation**: 1 money, fame -0.5, heat -15, rep -2<br>**Wish them luck and fly on**: nothing |
| **Riddle Ship**<br>`riddle_dark` | w 1; carrier `RiddleShip`; heat 10+; no flag `riddle_met` | **Silence**: heat +3, set `riddle_met`<br>**A mirror**: heat +3, set `riddle_met`<br>**Darkness**: set `riddle_met`, effect `halve_heat`<br>**No time for games**: nothing |
| **Riddle Ship**<br>`riddle_egg` | w 1; carrier `RiddleShip`; heat 10+; no flag `riddle_met` | **A vow**: heat +3, set `riddle_met`<br>**An egg**: set `riddle_met`, effect `halve_heat`<br>**A mirror**: heat +3, set `riddle_met`<br>**No time for games**: nothing |
| **Riddle Ship**<br>`riddle_hole` | w 1; carrier `RiddleShip`; heat 10+; no flag `riddle_met` | **A hole**: set `riddle_met`, effect `halve_heat`<br>**A debt**: heat +3, set `riddle_met`<br>**A shadow**: heat +3, set `riddle_met`<br>**No time for games**: nothing |
| **Riddle Ship**<br>`riddle_keys` | w 1; carrier `RiddleShip`; heat 10+; no flag `riddle_met` | **A map**: heat +3, set `riddle_met`<br>**A keyboard**: set `riddle_met`, effect `halve_heat`<br>**A prison**: heat +3, set `riddle_met`<br>**No time for games**: nothing |
| **Riddle Ship**<br>`riddle_stamp` | w 1; carrier `RiddleShip`; heat 10+; no flag `riddle_met` | **A stamp**: set `riddle_met`, effect `halve_heat`<br>**A comet**: heat +3, set `riddle_met`<br>**A ghost**: heat +3, set `riddle_met`<br>**No time for games**: nothing |
| **Running on Empty**<br>`stranded_freighter` | carrier `DryFreighter`; options: Hyperium (20+5/tier hyperium) | **Give them the fuel** (options ≥1): fame +0.4, heat -10<br>**Sell it to them at three times the price** (options ≥0.25; gamble): 70%: 0.8 money / 30%: 0.8 money, heat +8<br>**Take their cargo instead** (gamble): 60%: heat +15, steel, coil / 40%: heat +10, spawn `Raiders`<br>**Leave them**: nothing |
| **The Buyer's Agent**<br>`buyers_agent` | w 40; carrier `BuyerCourier`; 1–2 sectors before Buyer; 1+ tech | **Take a small advance: the Buyer pays 80% at delivery**: 1.5× tech value, Buyer ×0.8<br>**Take a large advance: the Buyer pays 60% at delivery**: 3× tech value, Buyer ×0.6<br>**Decline. You will be paid in full or not at all**: nothing |
| **The Debtor**<br>`debtor` | w 5; carrier `Recruit` | **Buy their debt** (cost: 1.5 money): effect `debtor`<br>**Not my problem**: nothing |
| **The Defector**<br>`defector` | carrier `EscapePod`; sector 2+ | **Bring her aboard** (gamble): w 75: heat -20, crew +1, set `defector` / w 25 +0.2×heat: heat +25, spawn `CorporatePatrol`<br>**Turn her in for the reward**: 1 money, heat +15<br>**Leave the pod drifting**: nothing |
| **The Magpies**<br>`rival_crew` | carrier `RookShip`; sector 2+; 2+ tech; options: One crate (tech, set `magpies_paid`), Credits (1.5 money) | **Pay Rook off** (options ≥1): nothing<br>**Fake a vault breach on your own transponder** (need: part: sensor_array; gamble): 60%: nothing / 40%: → `rival_crew_bluff`<br>**Tell Rook to come and take it**: mission `First` |
| **The Magpies Return**<br>`magpies_return` | w 30; carrier `RookShip`; 3+ tech; flag `magpies_paid` (2+ sectors); options: Crates (tech), Credits (2 money) | **Pay Rook** (need: 1+ tech; options ≥1): nothing<br>**Hand over a crate that Varga rigged to blow** (cost: 1 tech; need: 1+ tech, flag `defector`): fame +0.5, heat +5, clear `magpies_paid`<br>**Not this time. Come and take them**: mission `Return`, clear `magpies_paid` |
| **The Odd Merchant**<br>`odd_merchant` | carrier `OddMerchant` | **Buy the crate** (cost: 0.5 money; gamble): 35%: processor / 20%: diamond / 20%: crew +1 / 15%: nothing / 10%: heat +15<br>**Offer him one tech crate for his whole hold** (cost: 1 tech; need: 1+ tech): 0.6 money, processor, steel<br>**No thanks**: nothing |
| **The Troublemaker**<br>`troublemaker` | w 5; carrier `Recruit` | **Take them aboard**: effect `troublemaker`<br>**Not our problem**: nothing |
| **Varga's Old Office**<br>`defector_contact` | w 30; sector 3+; 2+ tech; flag `defector` | **Sell one crate through her assistant** (cost: 1 tech; need: 1+ tech; gamble): w 80: 1.6× tech value, heat -10 / w 20 +0.2×heat: heat +25, spawn `CorporatePatrol`<br>**Ask her to clean the tags one more time instead**: heat -20, clear `defector`<br>**Too risky**: nothing |
| **Vault Coolant Leak**<br>`vault_coolant_leak` | Unavoidable; no run limit; 2+ tech; options: Vent one crate (tech), Crew with extinguishers (crewwork, hull damage 7.5%), Emergency coolant from a station tug (0.5 money) | **Stop the leak** (options ≥1): nothing<br>**Let it run hot**: hull damage 15% |
| **Wandering Trader**<br>`wandering_trader` | w 5; carrier `Trader`; options: 40 steel for 1 processor (40 steel, processor), 10 coils for 10 tristeel (10 coil, tristeel), 40 hyperium for 1 diamond (40 hyperium, diamond) | **Make the trades** (options ≥1): nothing<br>**Not today**: nothing |
| **Wanted Broadcast**<br>`wanted_broadcast` | w 6+0.1×heat; sector 2+; heat 60+ | **Pay the broadcaster to pull the bounty notice** (cost: 1 money): heat -10<br>**Jam the nearest buoy and broadcast static** (need: part: sensor_array; gamble): 70%: heat -5 / 30%: mission `bounty_hunters`<br>**Let them come. Bounty hunters have bounties too**: mission `bounty_hunters`<br>**Ignore it and keep moving** (gamble): w 50: nothing / w 50 +0.3×heat: mission `bounty_hunters` |

### Station (5)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **Smugglers' Den**<br>`smuggler_den` | sector 2+; heat 20+ | **Pay for a new transponder and a repaint** (cost: 1 money; gamble): w 85: heat -35 / w 15 +0.15×heat: heat +10<br>**Trade a crate for the full treatment, no questions** (cost: 1 tech; need: 1+ tech): heat -50<br>**Leave**: nothing |
| **The Archive**<br>`research_trade` | w 8; ResearchTrade; 2+ tech | **Trade {value} (worth {value}) for research worth {value}** (cost: offer crates; need: 1+ tech): unlocks research<br>**Keep the crates**: nothing |
| **The Fence**<br>`the_fence` | 2+ tech; options: Crates to sell (tech, 0.75× tech value, heat -15) | **Sell through the fence** (need: 1+ tech; options ≥1): nothing<br>**Not today**: nothing |
| **The Informant**<br>`informant` | sector 2+ | **Pay for the information** (cost: 0.3 money): heat -15<br>**Lean on him until he talks** (need: 3+ crew; gamble): 55%: heat -15 / 45%: heat +15<br>**Tell him to get lost**: nothing |
| **The Scientist**<br>`scientist` | w 5 | **Welcome aboard**: effect `scientist`<br>**No passengers**: nothing |

### Signal (4)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **Derelict Survey Ship**<br>`derelict_survey` | — | — |
| **Ghost Signal**<br>`ghost_signal` | w 2; no run limit | **Sweep the debris**: steel<br>**Move on**: nothing |
| **Hunter Wreck**<br>`hunter_wreck` | sector 2+ | — |
| **Old Handshake**<br>`old_handshake` | — | **Let the stolen tech answer** (need: 1+ tech; gamble): 35%: tech +1 / 35%: spawn `Drone` / 30%: heat +20<br>**Record it and sell the recording**: 0.3 money<br>**Move on**: nothing |

### Wanted (2)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **A Clean Record**<br>`clean_record` | options: Credits (0.4 money), One crate (tech, sure, heat -5) | **Buy the clean record** (options ≥1; gamble): w 80: clears wanted / w 20 +0.2×heat: heat +15<br>**Handle it yourself**: nothing |
| **Decoy Run**<br>`decoy_run` | — | **Hire the decoy** (cost: 0.5 money; gamble): w 70: heat -10, clears wanted / w 30 +0.3×heat: nothing<br>**Fly the decoy yourself: a sensor ghost on the far side** (need: part: sensor_array; gamble): w 60: clears wanted / w 40 +0.2×heat: heat +5<br>**No thanks**: nothing |

### Callback (6)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **An Old Debt**<br>`cb_spared` | 40% chance; recalls `Spared`; carrier `Returning` | **Fly with us** (cost: join price (or free)): effect `join`<br>**Share what you can spare**: 0.5 money<br>**Tell the patrols you saw us go the other way**: heat -10<br>**Go in peace**: nothing |
| **Pirate's Honor**<br>`cb_pirate_debt` | 40% chance; recalls `SparedPirate`; carrier `Returning` | **Take the crates**: processor, steel<br>**Keep your crates**: nothing |
| **Sold Out**<br>`cb_route_sold` | 20% chance; recalls `PaidOff`; carrier `Returning` | **Top it** (cost: 0.5 money): nothing<br>**Come and take it**: spawn `CorporatePatrol`<br>**Let them talk**: heat +15 |
| **Thank-You Run**<br>`cb_rescued` | 50% chance; recalls `Rescued`; carrier `Trader` | **Take the cargo**: steel, coil<br>**Put in a quiet word for us**: heat -10<br>**Tell your friends about us**: fame +0.3 |
| **That Wasn't All**<br>`cb_bluff_grudge` | 15% chance; recalls `Bluffed`; carrier `Returning` | **Hand over a crate** (cost: 1 tech; need: 1+ tech): nothing<br>**Come and take it**: spawn `CorporatePatrol` |
| **Unfinished Business**<br>`cb_pirate_grudge` | 25% chance; recalls `SparedPirate`; carrier `Returning` | **Pay the boss** (cost: 0.6 money): nothing<br>**Come and take it**: spawn `TollGuards` |

### Relic (1)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **Dead Courier**<br>`relic_ship` | no run limit; no flag `relic_taken` | **Recover the crate** (gamble): w 85: tech +1, set `relic_taken` / w 15 +0.1×heat: tech +1, spawn `CorporatePatrol`, set `relic_taken`<br>**Leave it for now**: nothing |

### Hail (8)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **Delivery**<br>`deliver_goods` | no run limit; hail contact; options: Unload (resource, sure) | **Hand it over** (options ≥1): nothing<br>**Not yet**: nothing |
| **Off the Books**<br>`codes_fence` | no run limit; hail station | **Sell the codes** (cost: yarden_zamir.access_codes): 0.5 money<br>**Not now**: nothing |
| **Off the Books**<br>`off_books` | no run limit; hail station; 2+ tech | **Set up the meet** (need: 1+ tech): effect `off_books_meet`<br>**Changed my mind**: nothing |
| **Patrol Chatter**<br>`hunter_intel` | no run limit; hail factionship; heat 10+ | **Pay for their patrol logs** (cost: 0.2 money): heat -8<br>**Never mind**: nothing |
| **The Black Box: The Broker**<br>`blackbox_broker` | no run limit; hail contact | **Hand it over** (cost: yarden_zamir.flight_recorder): nothing<br>**Not yet**: nothing |
| **The Fence**<br>`off_books_meet` | no run limit; hail contact; options: Crates to hand over (tech) | **Hand them over** (need: 1+ tech; options ≥1): effect `off_books_sale`<br>**Not yet**: nothing |
| **The Hand-Over**<br>`courier_handover` | no run limit; hail contact | **Hand over the sealed case** (cost: yarden_zamir.sealed_case): nothing<br>**Hand over the opened case** (cost: yarden_zamir.opened_case; gamble): w 40: nothing / w 30: nothing / w 15 +0.15×heat: nothing / w 15 +0.1×heat: nothing<br>**Not yet**: nothing |
| **The Quiet Defector: The Airlock**<br>`okafor_pickup` | no run limit; hail contact | **Bring her aboard**: crew +1<br>**Not yet**: nothing |

### Follow-up and scripted (7)

| Event | Meta & conditions | Choices and outcomes |
|---|---|---|
| **A Challenge**<br>`scientist_partner` | no run limit; slot `Scientist.Partner` | **We accept**: effect `partner_accept`<br>**We decline**: effect `partner_decline` |
| **Corporate Checkpoint**<br>`checkpoint_caught` | — | **Hand over one crate as evidence and take the fine** (cost: 1 tech; need: 1+ tech): heat +5<br>**Break away and fight**: heat +20, spawn `CorporatePatrol` |
| **I Yield**<br>`scientist_partner_yield` | no run limit; slot `Scientist.PartnerYield` | **Welcome aboard**: effect `partner_join`<br>**Go home**: effect `partner_home` |
| **Mayday**<br>`station_attack` | no run limit; slot `StationAttack.Hail` | **Understood**: nothing |
| **Revenge**<br>`scientist_revenge` | no run limit; slot `Scientist.Revenge` | **Bring it on**: nothing |
| **The Magpies**<br>`rival_crew_bluff` | — | **Hand over one crate** (cost: 1 tech; need: 1+ tech): set `magpies_paid`<br>**Fight**: mission `First` |
| **The Wayfarers**<br>`pay_it_forward` | no run limit; slot `PayItForward.Hail` | **We will**: effect `wayfarers_leave` |
<!-- END GENERATED: events-catalog -->

### World and non-page event mechanics

Some events happen in the world without an event page (or pair a world mechanic with a page above):

- **Signal wrecks (spec 2353 to 2355):** Derelict Survey Ship (`survey_wreck`) and Hunter Wreck (`hunter_wreck`) spawn real wrecks at signals instead of opening a page. Break open the hold for loot; the Hunter Wreck carries a Hunter Recorder (`Read the search pattern`: heat −25).
- **Abandoned ships (spec 764 to 765, 1124 to 1126):** 60 % of vanilla abandoned ships carry Hot Cargo loot (`mod/events/hulks.rules`): Abandoned Ship (steel/processors, hyperium, nothing, or corporate trap with a Tracer Beacon, spec 1116) and Cold Hulk (hyperium, or tanks that blow on hull breach).
- **Wanted and hunted (spec 470 to 473):** When vanilla police hunt you at heat stage 1+, a warning names ways out and opens a Wanted event above with chance `WantedEventChance` (70 %).
- **Research offers (spec 760 to 763):** Offers are built dynamically from the vanilla tech tree (`ResearchRate` 1.5, minimum `ResearchMinRate` 1.2, up to `ResearchMaxTechs` 3 techs).
- **Patrol Chatter listen (spec 1122 to 1123):** Select a sensor array within 1,500 of a faction ship and press "Listen to patrol chatter" (8 s bar; interrupted by distance > 1,500 or fire within 800). Success: heat −4; failure: heat +5 (chance falls linearly from 100 % at heat 0 to 60 % at heat 100).
- **Rescue Beacon (spec 2350 to 2352):** Trade stations sell 1–2 for 0.3 money units. Firing it from storage (fee 0.4 money units, heat +10) summons a tug (`rescue_tow`) to tow the ship to the nearest non-hostile trade station.
- **Friendly encounters (spec 1360 to 1371, 480 to 499):** Friendly ships carry their pages above in comms; Pay It Forward drops in during outclassed fights (at most once per run, 15 % chance) and hails afterward (`pay_it_forward`).
- **Callbacks (spec 2500 to 2510):** Returning ships from remembered surrenders, payoffs, bluffs, or rescues hail at arrival (at most 4 per run, 15 game minutes apart, once per kind).
- **Station under attack (spec 90 to 98):** From sector 2, the first trade station approached in a new system can come under attack (20 %, at most 2 per run). Help drive off the raiders for 1 money unit and 1 reputation; afterward the station pulls in nearby wreckage to rebuild.

## 4. Content rules for authors

- Pages are C# content (spec 77): a story file in `mod/content/Events`, a `Page` field with `[Id("<event id>")]`, and `Is(new() { ... })` in `Define()`. `docs/content-guide.md` shows how. The game test `content-check` checks them.
- Do not write counts that live elsewhere (the starting tech, spawn counts in the content spawns): they drift. Use `{Token.Crates}` for the live fleet tech count. Counts that the same choice's Cost sets are fine.
- Do not number the choices: the UX area draws the key numbers next to the buttons.
- A page that a ship should say (a hail, a demand, a deal) gets a `Carrier` or is a `Hail` line, so it shows in that ship's comms.
- A carrier whose story needs a ship that vanilla does not have uses a mod design (spec 76): its spawn names `Ship = hc_<design>`, or `ShipCriteria { UseLocalFactionWeights = true; Tags = [hc_<design>] }` for the local faction's copy. Add the design in `Events/EventShips.cs`.
- Keep text to 2 to 4 short sentences. Name concrete things (a crate, a cutter, a forger), not abstractions.
- Put the cost on the button (`Cost`), not in the text. The window adds "(-10,000 credits)" for you.
- Hide story options (`HideIfUnmet = true`) when a flag gates them. Show part and crew options greyed out, so players learn what to build.
- Give every event a safe "leave" choice as the last choice. The exception is the Unavoidable category (spec 87): put such events in `Category = Unavoidable`, so the per-run cap applies.
- Use `Need { Tech = 1 }` next to every tech cost.
- Weights that depend on heat or tech make the core loop visible: more tech held, worse scans; more heat, more traps.
- A change to a page needs a game restart: the game compiles the content at start. Compile errors and content check errors show in the overlay with the file and the line; the event validation runs at the first event.
- A choice whose outcomes differ in more than their text is a gamble: it needs `Gamble = true` (spec 2622).
