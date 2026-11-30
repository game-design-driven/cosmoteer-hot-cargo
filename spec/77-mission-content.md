## 77. Mission content

**Status: design draft. Nothing here is built yet.** The draft PR asks the user the open questions at the end. User decision 2026-11-30: content is C#, not rules, YAML or a script language.

A mission, a page and a chain stage are content: C# source files that only call a small, tested set of building blocks (steps, triggers, roles and outcome effects). The game compiles the content of every enabled mod at start, Hot Cargo included. A new mission that only combines known blocks needs no change to the mod's code.

### Why

`tools/missions-inventory.py` lists what exists, from the code and the rules (run it; do not copy its output into docs). On `main` at `26d8fd81` it found:

- 41 mission blocks in rules, 4 missions made in code (`new Mission(`), 74 events and pages, 6 chains with 28 stages.
- 17 C# objective classes (`HotCargo*` objectives) and 14 C# outcome effects.
- 802 test commands, 256 of them in the mission areas (Events, Missions, Friendly, Chains, Stash, Journey, Worlds).

The gaps:

- Each new mission behavior is a new C# objective. 16 of the 17 classes repeat 5 patterns, and 2 of them use two: "a ship arrives" (5 classes), "a human ship stays near a place" (6), "a roll when the players arrive" (2), "an item moves" (3), "a ship is taken" (2). The 17th, Mayday, is a vanilla fight with a ship that runs to the players.
- A mission cannot use the outcome effects of pages (heat, flags, spawns, memories, a follow-up page). It has vanilla rewards and 3 special reward types (`HotCargoScaled`, `HotCargoEscortCover`, `HotCargoChainStage`).
- Offer chances and mission numbers are split between rules and C# tunables. `RewardScaleTunable` and `HoldOutProfile` are lists in C# that name missions.
- One story is spread over up to 5 files of 3 formats (`events.rules`, `spawns.rules`, `pages.rules`, `chains.rules`, `missions.rules`), and references between them are strings that only the load check finds.

### Format

2610. **C# content.** Content is C# source in the `content` folder of a mod (2634). A content file declares missions, pages, chains and spawns with the builders of the public namespace `HotCargo.Content`, and nothing else (2635). References between content (a page, a spawn, a place, a tunable) are typed values, so the compiler finds a wrong name. Reason: user decision 2026-11-30; a typed format turns most load checks into compile errors, and content can build the vanilla spawner objects (`ShipSpawner`, `DoodadSpawner`) directly, with no mapping layer.
2611. **One vocabulary for effects.** An `Outcome` is the one effect type. Page choices, chain results, mission results (2621) and step triggers (2618) all use it. It holds what page outcomes hold today (`OutcomeRules`, spec 22: text, heat, flags, spawns, crew, tech, a follow-up page). A new effect is a new `Outcome` builder in `HotCargo.Content`, never a new reward or objective type.
2612. **Pay stays at a station.** An outcome in a mission gives no money, fame or reputation directly: `Outcome.Pay(...)` adds vanilla rewards, and the mission's `Step.CollectPay` (vanilla `ReceiveRewards`) pays them at a station (requirement 2252). A page outside a mission keeps its direct effects. Example: the shady trap survival pay and the stash loot.

Example, the Rumoured Stash (spec 970 to 976) in this format. It replaces `Stash/StashObjective.cs` and most of `Stash/StashArea.cs`:

```csharp
sealed class RumouredStash : Content
{
    static readonly PlaceId Site = new("site");

    public override void Define(ContentSet set) => set.Mission(new("rumoured_stash", "Rumoured Stash", """
            A drunk at the bar sells you coordinates in the {mission_location} system: a smuggler's
            stash, credits and maybe tech. Others heard the rumour too. Go now, or the corporation
            gets there first.
            """)
    {
        Offer = Offer.AtStation(Tags.TradeStation, Board.Bounty, chance: t => t.Stash.OfferChance),
        Terms = new() { AcceptFee = 0.2f, FlatHeat = 2, InformantChance = 0 },
        Places = { [Site] = Place.Marker(distance: 3000..12000, hidden: Hidden.Fog).AwayFrom(Tags.Sun, 6000).AwayFrom(Tags.Station, 4000) },
        Steps =
        [
            Step.Reach(Site, radius: 1200)
                .Line("Find the stash. Found first: {found}%. Tech: {tech}%.")
                .OnArrive(Roll.Chance("found", t => Chance.Grows(t.Stash.FoundFirstBase, t.Stash.FoundFirstPerMinute, t.Stash.FoundFirstMax))
                    .Hit(
                        Outcome.Weight(t => t.Stash.EmptyWeight).Say("Empty. Someone got here first."),
                        Outcome.Weight(t => t.Stash.AmbushWeight).Say("The corporation got here first. It's a trap!")
                            .Spawn(Spawns.ShadyAmbush).Defeat("Survive the ambush ({killed}/{count})"))
                    .Miss(
                        Outcome.Say("The stash is still here.")
                            .Pay(Pay.StandardMoney(t => t.Stash.LootMoneyFactor), Pay.StandardFame(2))
                            .Then(Roll.Chance("tech", t => t.Stash.LootTechChance).Hit(Outcome.Tech(t => t.Stash.LootTechUnits))))),
            Step.CollectPay,
        ],
    });
}
```

### Steps

2613. **The step set.** A mission's steps are the vanilla objectives (`Sequential`, `AnyOrder`, `TimeLimit`, `DefeatShips`, `ProtectShips`, `DeliverResources`, `GotoShip`, `ReceiveRewards`) and these 3 mod steps. Each step has a defined result for co-op, saves and stasis (2626, 2627).

| Step | Completes when | Replaces |
|---|---|---|
| `Step.Reach` | a ship is at a place (2614) | Escort, Lead, Tow, SalvageTow, MiningEscort (its legs), Survey, FindLair, HoldPass, HoldOut, ClosePass (its trigger), the Sundive dive and escape, the ShadyTrap and Stash arrival |
| `Step.Item` | an item reaches its target (2615) | HandOver, the Prototype core lift, the Sundive recorder |
| `Step.Take` | a ship becomes the players' (2616) | Capture, the Prototype surrender |

Mayday becomes `DefeatShips` and `ProtectShips` with the `Victim` role (2619).

2614. **Reach.** `who`: the player fleet (default) or a tagged ship. `where`: a place (2620). `radius`. `seconds`: 0 completes at arrival; above 0, the time at the place adds up over visits. `count`: how many places of a multi place must complete. `needsPart`: a part kind that the ship must have working (the survey sensor). `lostSeconds`: the step fails after the place stays empty this long, after the first visit (Hold the Pass). `outside`: the ship must be out of the place, not in it (the Sundive escape out of every heat zone). `hidden`: the HUD shows a search circle round the place, not the place (Find the Lair). A delivery (`who` is a tagged ship) uses the arrival rule of requirement 1877.
2615. **Item.** `item`: a resource. `from`: the accept (the accepting player's ship gets it), a tagged ship's hold, a part on a tagged ship (lifted when a human ship is within `range`), or loose. `to`: a contact ship through its page (HandOver, requirement 1102), a place, or the fleet. The step fails when no unit is left in the players' ships or loose in the system (requirement 1101). When the mission leaves the log, the unit goes back (`MissionCargo`).
2616. **Take.** `target`: a tagged ship. Completes when it surrenders to the players or becomes a player ship. Fails when it is gone. A wreck that nobody claims is not a failure.

### Triggers, roles and places

2617. **Steps stay small.** A behavior that only one mission has is a role (2619) or an outcome builder (2611), not a step option. A new step needs two missions that use it, or one mission that the existing steps cannot express. Reason: the 17 classes grew one per mission.
2618. **Triggers.** A step has trigger rows: `OnStart`, `OnArrive`, `AtShare(0..1)` of a route or a clock, `Every(seconds)` while the step runs, `OnEnd`. A row has an optional `Roll.Chance` (with growth by heat or by minutes since the offer), a limit on how often it fires, weighted outcomes for a hit and outcomes for a miss (2611). A roll uses a random stream from the mission ID and the row ID (`OwnRandomStream`, requirement 1897). Examples: the convoy ambush at a share of the route; hold-out waves every N seconds; the shady trap roll at arrival; the stash roll. A step line shows a row's chance with `{<row id>}` (pillar 2211).
2619. **Roles.** A role is a C# behavior for a tagged ship that a step needs: `Escort` (meet, hail, wait for Ready, fly the route, the alone rule, requirements 1850 to 1855 and 1881 to 1883), `Lead` (follow the nearest player ship), `Miner` (mine the field, come back), `Victim` (run to the nearest player ship), `Scout` (follow the players until the scan starts). Content puts a role on a ship spawner: `.Role(Role.Escort)`.
2620. **Places.** A place is a tag (a vanilla `SpawnedObjectSearch`) or a computed point: a share of the gate ring with a sun clearance (requirement 36), the nearest station at least a distance away, or every object with a tag (a multi place, for survey markers). One resolver serves every step, so a route rule changes in one place.
2633. **Ships.** Every ship of a mission spawns from a vanilla `ShipSpawner` that its content builds. A mod design is named like a vanilla ship, by ID or by tag (spec 76, requirements 2600 to 2606), and the load check of requirement 2602 covers these names. A role (2619) goes on that spawner. So no step and no role spawns a ship by itself. The C# spawns that requirement 2603 names as a limit (the Mining Escort miner, the Blind Courier) move to spawners in their migration batch.
2621. **Mission results.** A mission has result rows with the shape of chain result rows (on a result, with flag conditions: outcomes, flags to set and clear, a story line; requirement 166 names the results). A chain stage keeps its own rows; they apply after the mission's rows. So a board mission can set a flag, add heat or record a memory.
2622. **Offers.** Where a mission comes from is content too: a board offer with a chance, a station chain stage (spec 25), a page outcome (`Outcome.Spawn`), or an arrival offer with a chance and a pacer kind (the mayday, requirement 2430). The C# code that writes chances into spawner groups (`MechanicsArea`) goes away.

### Numbers, text and checks

2623. **Numbers.** A number in content is a literal or a tunable read (`t => t.Stash.OfferChance`). The read runs at use time, so a tunables change applies at the next read; `TunableTiming.cs` and `TUNABLES.md` name the timing of each tunable that a mission reads at spawn. Limit: a mod's content cannot add tunables of its own (question Q3).
2624. **Text.** Titles, briefings, step lines and outcome text are inline in the content (C# raw strings). Tokens: the ones that pages have (spec 22), and `{ship}`, `{place}`, `{left}` and the chance of a trigger row for steps. The same terms everywhere (CLAUDE.md, Text).
2625. **Checks.** The compiler checks types and every reference between content. The load check then checks what only the game knows, next to the ship check of requirement 2602: tags that a step names are made by a spawner of the same mission; resources, parts and vanilla tags exist; trigger shares lie in 0 to 1; page graphs end; pay follows 2612. A failure names the mod, the file and the line, shows in the overlay, and turns off the content of that mod. The game test `content-check` loads all content and fails on any error.

### Content from other mods

2634. **Where content comes from.** At game start, Hot Cargo reads every `content/**/*.cs` file of every enabled mod (vanilla `ModInfo.LoadMods`, local and Workshop), in mod list order. Hot Cargo's own content is in `mod/content/` and takes the same path, so the path that other mods use is the path that every test runs. A player writes content as a small Cosmoteer mod: a `mod.rules` header and a `content` folder. No other folder is read. Reason: in co-op every machine needs the same content, and the vanilla mod list already syncs mods with the host (`ModsSyncDialog`).
2635. **Compile and limit.** Hot Cargo compiles the content of each mod into one in-memory assembly with Roslyn (`Microsoft.CodeAnalysis.CSharp`), against `HotCargo.Content` and a short list of system types (numbers, strings, `Math`, collections, ranges). After the compile, a check walks every symbol that the content uses and refuses any other type or member: no file system, network, threads, reflection, clock or `System.Random`. So content cannot break co-op determinism (spec 17, Co-op) and cannot call the game. Limit: this is a determinism rule, not a security sandbox for hostile code. The compiled assembly is cached by a hash of the files, so a start without changes does not compile.
2636. **IDs.** A content ID is `<mod ID>/<id>`; Hot Cargo's own content uses the short `<id>` in its files. Content of a mod can turn off or replace an entry of another mod by its full ID (`set.Replace("yarden_zamir.hot_cargo/rumoured_stash", ...)`). Two mods that replace the same entry are a load error that names both.
2637. **Co-op.** The start hash (requirement 1513) includes a hash of each mod's content files. A client whose content differs gets a start world difference that names the mods, and the game does not start.
2638. **Reload.** In single player, the debug command `content_reload` compiles all content again and applies it to the next offer and the next page. Missions in progress keep the definition that they started with. In co-op, content changes need a game restart.
2639. **Guide.** `docs/content-guide.md` shows how to write a content mod: the folder, a template mission, a page and a chain, how to test it with the generic test commands (2629), and how to publish it. The template is a test: CI compiles it and runs it in the headless sim.

### Co-op, saves, telemetry and tests

2626. **Co-op.** Steps, triggers and roles run in the sim tick. Positions use `DetWorldCenter`. Rolls use the stream of 2618, never `Sim.Rand`. Player orders on a mission (the hold-out orders, requirement 141) go through one MP input that names the mission and the order. A choice that two players share goes through spec 32. Each step and role has one co-op step in a session of `tests/autotest-mp/` before its first migration batch merges.
2627. **Saves and stasis.** A save holds the mission's content ID and its step state, not the definition. A save whose content ID no longer exists drops that mission with a log line. Each step states its stasis rule: `Reach` counts a ship in stasis at its last position; a part check (`needsPart`, an `Item` part source) waits until the ship is live; an `Escort` role in stasis is lost (requirement 1883).
2628. **Telemetry and the run log.** Telemetry adds `mission.step` (mission, step index, step type, why: start, complete, fail) and `mission.trigger` (mission, row, roll, chance, outcome index), next to `mission.offered`, `accepted` and `ended` (spec 36). Each mission event names the content ID and its mod. Trigger outcomes write run log lines like page outcomes (requirement 731).
2629. **Tests from content.** Generic test commands work on any mission: `ms_force <content id>` (offer and accept it here), `ms_step` (finish the active step the way a player would: move the ship, fill the clock, give the item), `ms_when <row>` (fire a trigger row with a fixed roll). Fields: `ms_step`, `ms_result`, `ms_trigger_<row>`. They replace the per-mission commands that a batch migrates. A mission test is a script of these commands; a co-op step uses them with `mp`.
2630. **Same behavior, checked.** Each migration batch records a trace of each migrated mission before and after: the active step, the step state, markers, spawns and pay, every 5 sim seconds, from the same seed and script (`ms_trace on`). The batch PR shows that the traces match, or lists each difference with its reason.
2631. **Migration.** One PR per batch, by area. A batch moves its missions to content, deletes the C# and the rules that they replace, and keeps every game test and co-op step green. No old path stays.
2632. **Inventory.** `tools/missions-inventory.py` derives the lists of this section from the code and the rules. A batch PR quotes its counts before and after.

### Open questions for the user

- **Q1. Proof mission.** Rumoured Stash and the shady trap first: two classes become one `Step.Reach` with a trigger row, and they test rolls, pay and spawns. Or Mayday, the mission made in code?
- **Q2. One file per story.** With C# content, one file per story (its missions, pages, chain and spawns) is the natural shape. OK?
- **Q3. Mod tunables.** Content of another mod reads Hot Cargo's tunables only. Should a mod declare its own numbers, which then show in the settings window under the mod's name?
- **Q4. New building blocks from mods.** A mod composes the existing blocks only (2635). Should advanced mods ship a DLL with new steps, roles or outcome builders later?
- **Q5. Stash weights.** The example turns `Stash.EmptyShare` (a share from 0 to 1) into two weights, `EmptyWeight` and `AmbushWeight`, like event outcome weights. OK?
