# Mission fidelity audit

Playtest 2026-11-13: "We had a delivery mission … we never picked anything up and never gave it. We just found the person and the mission was over."

Rule for every fix:
- If the text says that you carry something, it is a real item in your hold. It takes space, and you can lose it.
- If the text says that you give, take, board, scan or meet, the game has a real action for it: a comms button, a range condition, or a crew or part action. The action has a visible result.
- Use vanilla systems and the mod's own systems first: resources and storage, `DeliverResources`, ship comms pages (spec 767-771), shared choices (section 32), mission panel orders.
- A hand-over can carry one small choice or risk. No new big systems.

Priority: P1 = players see it often and the gap breaks the fiction. P2 = less often, or a smaller gap. P3 = rare, or an accepted abstraction.

## Gaps

| # | Content | Text says | Game does | Priority |
|---|---|---|---|---|
| 1 | Courier Job (`mod/events/spawns.rules`, `HotCargoCourier`) | Fly a sealed case to the contact, then come back. | `GotoShip` (done when a player ship sees the contact), then `ReceiveRewards`. No case, no hand-over. | P1 |
| 2 | Quiet Defector: Extraction (`ChainCarefulTarget`) | Get Sabine Okafor off the transport. The Debrief page has her drink your coffee. | Kill the escorts, keep the transport alive, collect pay. She is never picked up. The transport stays an enemy. | P1 |
| 3 | The Black Box: The Black Box (`ChainBlackBox`) | Get the flight recorder from the wreck. The broker wants it. | Kill the drone, collect pay. Nobody touches the wreck. The Playback page then plays a recorder you never took. | P1 |
| 4 | Prototype Retrieval (`HotCargoPrototype`) | Lift the core out and bring it to the broker. | The core part disappears when a ship is near it. You collect pay at the station without a core. | P2 |
| 5 | Repossession (`HotCargoCapture`) | The bank pays for the ship. | Capture completes the mission. You keep the ship and get the pay. | P2 |
| 6 | Hold the Pass (`HotCargoHoldPass`) | Hold the pass until the convoy is through. | A timer in a ring. No convoy exists. | P2 |
| 7 | The Black Box: Courier Run (`ChainCourierHit`) | Leave the courier whole: its hold has prototype parts. | Same careful-targeting mission as #2. Success adds +1 tech straight into a vault. | P2 |
| 8 | Quiet Defector: Okafor's Depot (`ChainDepot`) | Take the depot apart. | Success adds +1 tech straight into a vault. | P3 |
| 9 | Magpies: Take It Back (`ChainAmbush`) | Rook's ships have your processors in their holds. | Success adds 3 processors through the result row. The wrecks drop their own loot. | P3 |
| 10 | Boarding choices: Abandoned Ship, Derelict Survey Ship, Cold Hulk, Hunter Wreck, The Informant ("lean on him") | Send a team aboard. | A crew count is a need. No crew move. Loot is real resources. The trigger already needs a ship close by. | P3 |
| 11 | Sundive (`HotCargoSundive`) | Salvage the recorder, then get clear. | The objective remembers which ship "holds" it. No item. | P3 |
| 12 | Discreet Bounty (`HotCargoShadyBounty`) | The client says to come alone. | Nothing checks it. | P3 |
| 13 | Event resource gains (`Resources` outcomes) | Cargo drifts to your hull. | Checked: units that do not fit are lost, and a "no storage" result line says so (`EventRunner.ChangeResource`). | P3 |
| 14 | Signal wrecks: Derelict Survey Ship, Hunter Wreck (`Trigger = Signal` in `mod/events/events.rules`) | A dark survey ship; a hunter wreck with a blinking flight recorder. | The signal POI goes when a ship reaches it. No ship is there: the page is the whole event. Found 2026-11-29. | P2 |

Checked and true to the text: Convoy Duty, Joint Strike, Drone Siege, Sunside Ore, Salvage Rights, Storm Survey, Claim Jumpers, Listening Post, Raid the Lair, Tow Job, Freighter Under Fire, Rival Crew, bounty hunters, Salvage Race, Reactor Shielding, Clear the Lane, Navy Tender, Quiet Freight, station raids and ambushes, every tech cost (it comes out of a vault), hunter hand-overs (diplomacy moves real tech), the Buyer sale (normal trade), Relic ship.

## Fixes

### 1. Courier Job (P1)
- New resource `yarden_zamir.sealed_case`: 1 per storage slot, normal storage holds it, stations do not trade it. A destroyed storage drops it as a loose crate, like any cargo.
- Accept: the accepting player's nearest ship with a free storage slot gets the case. No room: the accept is refused with a reason, like the contract fee check.
- Hand-over: the contact ship has a comms line "Hand over the case." while a player ship is in comms range and the fleet holds the case. It opens a shared-choice page on the contact (spec 769, 771):
  - Hand it over: the case leaves your hold. The objective completes.
  - Opened case: the case opens in the hold, an item action (spec 1115). The contact may notice (spec 1118).
- Fail: the fleet holds no case before the hand-over (the storage was destroyed and nobody picked the crate up), or the time limit runs out.
- Then collect the pay at the station, as now.

### 2. Extraction (P1)
- After the escorts die, hail the transport: "Get Okafor out." Bringing her aboard needs a free bunk and adds 1 crew. The transport's hold is real processors; wreck it after the pickup to take them (spec 1120).
- The Debrief page then decides: keep her, hand her to the navy (−1 crew) or sell her (−1 crew).
- She dies with the transport: a transport destroyed before the pickup gives the `lost` result.

### 3. The Black Box (P1)
- New resource `yarden_zamir.flight_recorder` (1 per slot). It can serve Sundive (#11) later.
- The wreck holds exactly one recorder; a hull without storage gets one vanilla storage bay for it. Salvage the wreck (vanilla salvage), and crew carry the recorder home.
- Hand it to the station's broker in comms. The navigator keeps a copy, so the Playback page sells or uses the copy.

### 4. Prototype Retrieval (P2)
- The core is a real part: cut off, it floats as debris. Salvaged (salvage beam or crew), it always drops one Prototype Core item (`yarden_zamir.prototype_core_cargo`) loose; a player ship picks it up like any cargo. A surrendered carrier jettisons the same loose item. The players cannot build the core (spec 1973). Playtest 2026-11-30: the old lift put the item into the hold as soon as the core was cut off.
- Hand it to the broker in the station's comms; asking for more is a clear deal: more money, more heat (spec 1121). A lost core fails the mission.

### 5. Repossession (P2)
- After the capture, bring the freighter within 800 of the station and hail the bank. The hand-over waits until no player crew is aboard; the bank then takes the ship.
- A surrendered freighter stays in the system while the job runs, and its crew fly it to the station.

### 6. Hold the Pass (P2)
- Text fix: "hold the pass for N minutes". A real convoy is a bigger change; it only makes sense if the escort AI from Convoy Duty can drive it.
- Later: Close the Pass (requirements 2440 to 2444) added a real convoy that flies through a pass. See "Open gaps".

### 7. Courier Run (P2)
- When the escorts are dead, the courier's crew pushes the tech crate out of the airlock. It drifts loose beside the courier, and the crew picks it up (spec 1142). No straight +1 tech.

### 8-9. Depot and Take It Back (P3)
- The tech and the processors drift out of the nearest enemy wreck as crates (spec 1141, 1142). The result rows no longer put them into the hold. Seeding the cargo into the enemy ships was dropped: the depot guards are defense platforms, which can have no storage.

### 10. Boarding choices (P3)
- Keep the abstraction. The triggers already need a ship close by, and the loot is real. Revisit when crew boarding gets a sim action.

### 11-13 (P3)
- Sundive: the recorder becomes the item from #3 (spec 1144).
- Discreet Bounty: PR #18 dropped "come alone" from the text.
- Event resource gains: test with full storage; drop the surplus as loose cargo if the game does not. Checked: the game does not drop it. See "Open gaps".

## Status

Checked in code on 2026-11-29, on `main` at `fe980627` ([#421](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/421) "fix(ai, core): mod AI modules and worker-thread checks run guarded; nebula names fail at load"). Each row names the rules content and the C# that do it. Each test name is a file in `tests/autotest/`, and each file exists.

| # | State | Where in the code | Tests |
|---|---|---|---|
| 1 | Built | `Courier` in `mod/events/spawns.rules`: a `HotCargoHandOver` with `ResourceType = yarden_zamir.sealed_case` and page `courier_handover` (`mod/events/events.rules`). Objective: `src/HotCargo/Events/HandOverObjective.cs`. Requirements 1100 to 1104, 1115 to 1118. | `events-courier-handover`, `events-courier-lost`, co-op step `events.courier` (`tests/autotest-mp/coop-economy.txt`) |
| 2 | Built | `ChainExtraction` in `mod/chains/missions.rules`: the careful fight, then a hand-over on the transport with page `okafor_pickup`. The transport holds real processors (`ResourceLoadout`, requirement 1120). The Debrief page uses `CrewLeaves` (`mod/chains/pages.rules`, requirement 1109). | `chains-extraction` |
| 3 | Built | `mod/events/flight_recorder.rules`. The Black Box stage: a hand-over with `GiveOnAccept = false`, `SourceShipTag = hc_ch_recorder` and page `blackbox_broker`. Requirements 1107, 2381 to 2383. | `chains-later`, `chains-recover-marker`, `events-item-carried` |
| 4 | Built | `src/HotCargo/Missions/Mechanics/PrototypeObjective.cs` (`CargoResource`: the lift puts one `yarden_zamir.prototype_core_cargo` into the nearest ship with room), then a hand-over with page `prototype_broker` (`mod/missions/mechanics/sysgen_mechanics.rules`). Requirements 1108, 1121. | `mechanics-prototype` |
| 5 | Built | A ship hand-over (`ShipTag`, no `Page`) after `HotCargoCapture` in `sysgen_mechanics.rules`. Requirement 2380. | `mechanics-salvage` |
| 6 | Built (text) | `HoldPassDesc` in `mod/worlds/strings.en.rules` names no convoy. Requirement 1143. A real convoy is now possible: see "Open gaps". | none |
| 7 | Built | `ChainCourierHit` result row in `mod/chains/chains.rules`: `Tech = 1; DropNear = hc_ch_cargo`. Code: `EventRunner.DropNear`. Requirements 1141, 1142. | `chains-later` |
| 8 | Built | Okafor's Depot result row: `Tech = 1; DropNear = hc_ch_enemy`. | `chains-later` |
| 9 | Built | Take It Back result row: 3 processors with `DropNear = hc_ch_enemy`. | `chains-later` |
| 10 | Partly built | Abandoned Ship and Cold Hulk are no dialogs now. They are hulk kinds with real cargo in the hulk's storage (`mod/events/hulks.rules`, requirements 764, 1124 to 1126). Derelict Survey Ship and Hunter Wreck are still pages: gap 14. The Informant stays an abstraction. | `events-abandoned` |
| 11 | Built | `Recorder = yarden_zamir.flight_recorder` on the Sundive objective (`mod/worlds/sysgen_worlds.rules`, `src/HotCargo/Worlds/SundiveObjective.cs`). Requirement 1144. | `worlds-sundive`, `worlds-solar` |
| 12 | Built (text) | `ShadyBountyDesc` in `mod/missions/strings.en.rules`: "No faction, no questions. It can be a corporate trap." The change came with [#18](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/18) "fix: mission descriptions in two short lines". The trap is real (requirements 39, 40). | none |
| 13 | Built in [#425](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/425) "feat(events): signal wrecks are real wrecks; a full hold drops event gains loose" (requirement 2385) | `EventRunner.ChangeResource` (`src/HotCargo/Events/EventRunner.cs`): units that do not fit drop loose beside the chooser's ship (`DropNear`), and the result line says how many drift loose. | `events-outcomes` (full-hold step) |
| 14 | Built in [#425](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/425) "feat(events): signal wrecks are real wrecks; a full hold drops event gains loose" (requirements 2353 to 2355) | `derelict_survey` and `hunter_wreck` in `mod/events/events.rules` have a `Wreck` field: the signal spawns a real wreck with that hulk kind (`Hulks.SpawnSignalWreck`). | `events-abandoned`, co-op step `events.signal-wreck` (`tests/autotest-mp/coop-economy.txt`) |

Telemetry since the fixes: the main-slot files (`../.telemetry/main`, newest 2026-11-25) hold no run that played a fixed mission after its fix. The playtests of 2026-11-23 and 2026-11-24 led to requirements 2381 to 2383 (where the recorder is, a hand-over line over other pages, items that crew carry). Before the fix, run `r20261112-202017-423b` took 1 of 14 Courier Job offers and finished it in 2.7 game minutes: the job that started this audit.

## Open gaps

Decisions of the user on 2026-11-29: build gap 13 with option A and gap 14 as described. Gap 6 and gap 10 stay as they are.

### 13. Event resource gains with a full hold (P3)

What exists (checked in code):
- `ChangeResource` adds a gain to the human ships, by player index, then by ship ID. The rest is lost, and the result line says "no storage".
- An outcome with `DropNear` drops all of its gain loose instead (requirement 1141). Pirate's Honor (`cb_pirate_debt`) and the chain cargo of requirement 1142 use it.
- Evidence: no playtest note names a lost surplus (assumed rare). The telemetry event `event.result` does not record the lost units, so the count is unknown.

Options:
- 🟢 A: drop the surplus loose beside the ship of the player who chose, with the `DropNear` code and that ship as the anchor. The result line says how many units drift loose. New code: small, in `ChangeResource`, which already knows the units left. No new rules and no new UI.
- ⚪ B: keep the loss. The result line already shows it (requirement 2211 holds).

Decision (2026-11-29): option A.

Risk: requirement 2208 and `docs/loot-volume-study.md`. Loose cargo once made players build after every fight. A surplus drop comes only with a full hold, so it adds little loose cargo.

Test: in `events-outcomes`, fill the storage (`ev_storage_fill steel`), choose an outcome with a gain, and expect the surplus loose near the chooser's ship. The expect value for loose units of one resource is new; look at the `ev_recover_crate_marks` value first. Co-op: the drop runs in the choice input, in sim logic, like `DropNear`.

### 14. Signal wrecks (P2)

What exists (checked in code):
- `derelict_survey`: "Send a salvage team aboard." (`Need { Crew = 2 }`: steel and coil, or 0.6 money, or −1 crew) and "Cut it open from outside." (steel, or hull damage 0.3).
- `hunter_wreck` (`MinSector = 3`): "Pull the flight recorder." (`Need { Crew = 1 }`: heat −25, or heat −10 and hull damage 0.2) and "Strip its armor." (steel and tristeel).
- Blocks: hulk kinds with cargo (requirement 1124), the reactor blast `Blast` (requirement 1126), the flight recorder item (requirement 1100), item action handlers (requirement 2350), and a junk ship spawned from `spawns.rules` (`Abandoned.SpawnRelic`, requirement 765).

Fix:
- The signal spawns a junk ship at the POI with a named hulk kind. The players wreck or salvage it the vanilla way (requirement 1125). The page goes.
- Hulk kind `survey_wreck`: steel and coil (50 %), processors (25 %), or a reactor blast with less steel (25 %, `Blast = 0.3`). The 0.6 money outcome needs an item that stations buy, like the access codes (`codes_fence`); leave it out of the first version.
- Hulk kind `hunter_wreck`: steel and tristeel, and one Hunter Recorder, a new item. Its item action "Read the search pattern" cuts heat by 25 through a handler. 25 %: the recorder is wired to a charge (`Blast = 0.2`).
- Size: new code small (the Signal trigger spawns a junk ship with a named kind; one item action handler for a heat cut). New rules: 2 hulk kinds, 1 item, strings. New UI: none, because the item action button exists (requirement 1111). Art: one item icon (`hot-cargo-part-art` skill).

Decision (2026-11-29): build this fix. The pages go. The Hunter Recorder keeps −25 heat and works anywhere and at any time, not only in the system of the wreck. The spec notes the risk of requirement 2230 and when to revisit it.

Why a new item and not the flight recorder: an action on `yarden_zamir.flight_recorder` also shows on The Black Box recorder, and its `Becomes` form would count for that hand-over (requirement 1117).

Risks:
- Requirement 2230: a heat cut from an item is free, so the paid-cut falloff does not apply. A recorder that waits in the hold for the worst moment is stronger than the page is now. Keep −25, or tie the read to the system where the wreck lies.
- Requirement 2206 holds: the gamble moves from the page to the salvage (the charge).

Test: copy the `events-abandoned` pattern (`ev_hulk_force`, `ev_hulk_wreck`, `ev_hulk_stocked`). Add a signal step (`ev_signal`, then `ev_signal_goto`) that expects one junk ship with the kind. Co-op: the spawn runs in the sim tick, and the action goes through the item action MP input (requirement 1113).

### 6. A real convoy for Hold the Pass (optional)

The text fix closed the gap. Close the Pass (`src/HotCargo/Worlds/ClosePassObjective.cs`, requirements 2440 to 2444) now flies a raider convoy through a pass, with the module-less mission ship AI. A friendly convoy for Hold the Pass can reuse it: a faction allegiance, the shared arrival rule (requirement 1877) at the exit, and raiders that want the freighters (`EscortRaiderFocus`, requirement 36). Size: new code medium (a second mode of the convoy), new strings.

Decision (2026-11-29): not now.

🟢 Recommendation: do not build it now. Both missions sit at the passes of one Mining Belt system, and a friendly convoy makes them read alike. Revisit when a playtest says that Hold the Pass is a chore (`PLAYTEST.md`, Worlds, point 6).

### 10. The Informant (kept)

A station page: crew lean on a dock worker. The crew do not leave the ship. Keep it: the station is the stage, and the outcome is a heat change only.

Decision (2026-11-29): kept as an abstraction.

## Content after the audit

Checked in code on 2026-11-29 for text that promises a thing the game does not do. True to the text:
- Mayday (requirements 2430 to 2434): a real fight and a real victim.
- Close the Pass (requirements 2440 to 2444): a real convoy.
- Mining Escort (requirements 1860 to 1870) and Blind Courier (requirements 1890 to 1896): real ships that fly.
- Goods deliveries (requirement 2384): every delivery is a comms hand-over of real units.
- Events from ships (requirements 1815, 2420): every event with a ship in its story comes from that ship. Exceptions: Freighter Under Fire (its ships spawn with the mission) and the Signal wrecks (gap 14).
- Callbacks (requirements 2500 to 2510): the ship comes back by name. Pirate's Honor drops its pod beside the ship.
- Friendly encounters (requirements 1360 to 1371): joins, hires and trades move real ships and resources.
- Collect a Debt (requirement 1422): a real fight.

Accepted abstractions: the Listening Post scan starts from the mission panel (requirement 140), and the scout is the scanner. The Corporate Checkpoint scan is a page roll on the customs cutter that hails.

Stale claim fixed with this audit: `MISSIONS.md`, Sunside Ore, said that the players sell the ore with vanilla `DeliverResources`. The game uses the goods hand-over in comms (requirement 2384).
