## 77. Missions as data

**Status: design draft. Nothing here is built yet.** The draft PR asks the user the open questions at the end.

A mission, a page and a chain stage are content in `.rules` files. The code holds a small, tested set of building blocks: steps, triggers, roles and outcome effects. A new mission that only combines known blocks needs no C#.

### Why

`tools/missions-inventory.py` lists what exists, from the code and the rules (run it; do not copy its output into docs). On `main` at `26d8fd81` it found:

- 41 mission blocks in rules, 4 missions made in code (`new Mission(`), 74 events and pages, 6 chains with 28 stages.
- 17 C# objective classes (`HotCargo*` objectives) and 14 C# outcome effects.
- 802 test commands, 256 of them in the mission areas (Events, Missions, Friendly, Chains, Stash, Journey, Worlds).

Three formats are already data, and they load with checks: pages (`EventRules`, spec 22), chains (`ChainRules`, spec 25) and the vanilla mission spawner tree. The gaps are in the missions:

- Each new mission behavior is a new C# objective. 16 of the 17 classes repeat 5 patterns, and 2 of them use two: "a ship arrives" (5 classes), "a human ship stays near a place" (6), "a roll when the players arrive" (2), "an item moves" (3), "a ship is taken" (2). The 17th, Mayday, is a vanilla fight with a ship that runs to the players.
- A mission cannot use the outcome effects of pages (heat, flags, spawns, memories, a follow-up page). It has vanilla rewards and 3 special reward types (`HotCargoScaled`, `HotCargoEscortCover`, `HotCargoChainStage`).
- Offer chances and mission numbers are split between rules and C# tunables. `RewardScaleTunable` and `HoldOutProfile` are lists in C# that name missions.
- Four missions are made in code (Mayday, the goods delivery, the Buyer, a test mission).

### Format

2610. **Rules, not a new syntax.** Mission content uses Cosmoteer `.rules` with the mod's own types (`[SerialDerivedType]`). The game serializer reads it, so content gets types, references (`&`), inheritance (`: base`) and rules math with no new parser. A new syntax would duplicate the vanilla spawner tree, which already places ships, areas and rewards. Reason: the three existing formats are rules; one more reader is cost without a gain in errors or duplication.
2611. **One vocabulary for effects.** The outcome of a page choice (`OutcomeRules`, spec 22) is the one effect format. Page outcomes, chain result rows, mission results (2621) and step triggers (2618) all use it. A new effect is a new field of `OutcomeRules` or a named C# effect (`EventRunner.Effects`, spec 1360), never a new reward or objective type.
2612. **Pay stays at a station.** A mission result or a trigger gives no `Money`, `Fame`, `Reputation` or `MoneyTech` directly: the load check (2625) refuses them. It adds pay with `Pay [ <vanilla reward spawners> ]`, and the mission's vanilla `ReceiveRewards` pays it at a station (requirement 2252). Example: the shady trap survival pay and the stash loot.

### Steps

2613. **The step set.** A mission's objectives are vanilla objectives (`Sequential`, `AnyOrder`, `TimeLimit`, `DefeatShips`, `ProtectShips`, `DeliverResources`, `GotoShip`, `ReceiveRewards`) and these 3 mod steps. Each step has a defined result for co-op, saves and stasis (2626, 2627).

| Step | Completes when | Replaces |
|---|---|---|
| `HotCargoReach` | a ship is at a place (2614) | Escort, Lead, Tow, SalvageTow, MiningEscort (its legs), Survey, FindLair, HoldPass, HoldOut, ClosePass (its trigger), the Sundive dive and escape, the ShadyTrap and Stash arrival |
| `HotCargoItem` | an item reaches its target (2615) | HandOver, the Prototype core lift, the Sundive recorder |
| `HotCargoTake` | a ship becomes the players' (2616) | Capture, the Prototype surrender |

Mayday becomes `DefeatShips` and `ProtectShips` with the `Victim` role (2619).

2614. **Reach.** `Who`: the player fleet (default) or a tagged ship. `Where`: a place (2620). `Radius`. `Seconds`: 0 completes at arrival; above 0, the time at the place adds up over visits. `Count`: how many places of a multi place must complete. `NeedsPart`: a part kind that the ship must have working (the survey sensor). `LostSeconds`: the step fails after the place stays empty this long, after the first visit (Hold the Pass). `Outside`: the ship must be out of the place, not in it (the Sundive escape out of every heat zone). `Hidden`: the HUD shows a search circle round the place, not the place (Find the Lair). A delivery (`Who` is a tagged ship) uses the arrival rule of requirement 1877.
2615. **Item.** `Item`: a resource. `From`: `Accept` (the accepting player's ship gets it), a tagged ship's hold, a part on a tagged ship (lifted when a human ship is within `Range`), or loose. `To`: a contact ship through its page (HandOver, requirement 1102), a place, or the fleet. The step fails when no unit is left in the players' ships or loose in the system (requirement 1101). When the mission leaves the log, the unit goes back (`MissionCargo`).
2616. **Take.** `Target`: a tagged ship. Completes when it surrenders to the players or becomes a player ship. Fails when it is gone. A wreck that nobody claims is not a failure.

### Triggers, roles and places

2617. **Steps stay small.** A behavior that only one mission has is a role (2619) or a named effect (2611), not a step option. A new step needs two missions that use it, or one mission that the existing steps cannot express. Reason: the 17 classes grew one per mission.
2618. **Triggers.** A step has `When [ ... ]` rows. A row has `At` (`Start`, `Arrive`, `Share <0..1>` of a route or a clock, `Every <seconds>` while the step runs, `End`), an optional `Chance` with `PerHeat` and `PerMinute` (minutes since the offer), `Max` (how often it fires), and weighted `Outcomes` (2611). A roll uses a random stream from the mission ID and the row index (`OwnRandomStream`, requirement 1897). Examples: the convoy ambush at a share of the route; hold-out waves every N seconds; the shady trap roll at arrival; the stash roll (loot, empty, ambush) with a chance that grows with time. A step line can show a row's chance with `{chance}` (pillar 2211).
2619. **Roles.** A role is a C# behavior for a tagged ship that a step needs: `Escort` (meet, hail, wait for Ready, fly the route, the alone rule, requirements 1850 to 1855 and 1881 to 1883), `Lead` (follow the nearest player ship), `Miner` (mine the field, come back), `Victim` (run to the nearest player ship), `Scout` (follow the players until the scan starts). The content names a role on the ship spawner: `Role = Escort`. The load check refuses an unknown role.
2620. **Places.** A place is a tag (a vanilla `SpawnedObjectSearch`) or a computed point: `RouteShare` of the gate ring with a sun clearance (requirement 36), `NearestStation` at least `MinDistance` away, or every object with a tag (a multi place, for survey markers). One resolver serves every step, so a route rule changes in one place.
2633. **Ships.** Every ship of a mission spawns from a vanilla `Ships` spawner in its content. A mod design is named like a vanilla ship, with `Ship = <id>` or a `ShipCriteria` tag (spec 76, requirements 2600 to 2606), and the load check of requirement 2602 covers these names. A role (2619) goes on that spawner. So no step and no role spawns a ship in C#. The C# spawns that requirement 2603 names as a limit (the Mining Escort miner, the Blind Courier) move to spawners in their migration batch.
2621. **Mission results.** A mission has `Results` rows with the shape of chain result rows (`On`, `IfFlags`, `NotFlags`, `Effects`, `SetFlags`, `ClearFlags`, `Story`; requirement 166 names the results). A chain stage keeps its own rows; they apply after the mission's rows. So a board mission can set a flag, add heat or record a memory without C#.
2622. **Offers.** Where a mission comes from is content too: a sysgen group (board offers, with `Chance`), a station chain stage (spec 25), a page outcome (`Spawn`), or an `Arrival` offer with a chance and a pacer kind (the mayday, requirement 2430). The C# code that writes chances into spawner groups (`MechanicsArea`) goes away.

### Numbers, text and checks

2623. **Numbers.** A number field takes a value or a tunable path, for example `Seconds = "T:Mechanics.SurveyScanSeconds"`. The load check resolves each path with `TunablePath` and refuses an unknown path or a wrong type. The value is read at use time, so a tunables change applies to the next read; `TunableTiming.cs` and `TUNABLES.md` name the timing of each path that a mission reads at spawn. Limit: a new number still needs a C# tunable field. Revisit when the first new mission needs a number that no tunable has (question Q2).
2624. **Text.** Titles, briefings, step lines and outcome text are inline in the content, like pages and chain stages. Tokens: the ones that pages have (spec 22), and `{ship}`, `{place}`, `{chance}`, `{left}` for steps. The same terms everywhere (CLAUDE.md, Text).
2625. **Checks at load.** One loader reads every mission, page, chain and spawn file and checks every reference before the first run starts, next to the ship check of requirement 2602: tags that a step names are made by a spawner of the same mission; `Spawn`, `Carrier`, `Page`, `Next`, `Effect`, `Role`, resources, parts and tunable paths exist; trigger shares lie in 0 to 1; pay follows 2612. A failure names the file and the entry, shows in the overlay, and turns that content off. The game test `missions-content` loads all content and fails on any error.

### Co-op, saves, telemetry and tests

2626. **Co-op.** Steps, triggers and roles run in the sim tick. Positions use `DetWorldCenter`. Rolls use the stream of 2618, never `Sim.Rand`. Player orders on a mission (the hold-out orders, requirement 141) go through one MP input that names the mission and the order. A choice that two players share goes through spec 32. Each step and role has one co-op step in a session of `tests/autotest-mp/` before its first migration batch merges.
2627. **Saves and stasis.** Step state is part of the vanilla mission save. Each step states its stasis rule: `Reach` counts a ship in stasis at its last position; a part check (`NeedsPart`, an `Item` part source) waits until the ship is live; an `Escort` role in stasis is lost (requirement 1883).
2628. **Telemetry and the run log.** Telemetry adds `mission.step` (mission, step index, step type, why: start, complete, fail) and `mission.trigger` (mission, row, roll, chance, outcome index), next to `mission.offered`, `accepted` and `ended` (spec 36). Trigger outcomes write run log lines like page outcomes (requirement 731).
2629. **Tests from data.** Generic test commands work on any mission: `ms_force <mission>` (offer and accept it here), `ms_step` (finish the active step the way a player would: move the ship, fill the clock, give the item), `ms_when <row>` (fire a trigger row with a fixed roll). Fields: `ms_step`, `ms_result`, `ms_trigger_<row>`. They replace the per-mission commands that a batch migrates. A mission test is a script of these commands; a co-op step uses them with `mp`.
2630. **Same behavior, checked.** Each migration batch records a trace of each migrated mission before and after: the active step, the step state, markers, spawns and pay, every 5 sim seconds, from the same seed and script (`ms_trace on`). The batch PR shows that the traces match, or lists each difference with its reason.
2631. **Migration.** One PR per batch, by area. A batch moves its missions to the steps, deletes the C# that they replace, and keeps every game test and co-op step green. No old path stays.
2632. **Inventory.** `tools/missions-inventory.py` derives the lists of this section from the code and the rules. A batch PR quotes its counts before and after.

### Open questions for the user

- **Q1. Format.** Rules with the mod's types (2610), or a new syntax?
- **Q2. Numbers.** First version: tunable paths to the existing C# tunables (2623). Later, when a new mission needs a number: a mission declares its numbers in its rules, and the tunables menu shows them as rows by mission ID (like `Worlds.SystemTypeWeights`). OK to wait for that?
- **Q3. Proof mission.** Rumoured Stash and the shady trap first: two classes become one `Reach` with a `When` row, and they test rolls, pay and spawns. Or Mayday, the mission made in code?
- **Q4. One file per story.** Today a story is spread over `events.rules`, `spawns.rules`, `pages.rules`, `chains.rules` and `missions.rules`. Move each story to one file (`mod/stories/<id>.rules` with its mission, pages and spawns)? It is easier to read, and it is a large move of content.
