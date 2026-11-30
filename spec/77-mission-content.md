## 77. Mission content

**Status: spec of record for the content system. The build follows in batches (2697).**

Missions, pages, chains, spawns and run beats are content: C# source files that call only the typed building blocks of `HotCargo.Content`. The game compiles the content of every enabled mod at start, Hot Cargo included. The compiler and the content checks find wrong names, broken graphs and broken rules before a run starts. A new mission that only combines known blocks needs no change to the mod's code.

User decisions, 2026-11-30: content is C# (not rules, YAML or a script language); other mods can add content; "easy to read, write, typesafe, checked, smart … catches real issues before any code is run, and useful for modders".

### Why

`tools/missions-inventory.py` lists what exists, from the code and the rules (run it; do not copy its output into docs). On `main` at `26d8fd81` it found 41 mission blocks in rules, 4 missions made in code, 74 events and pages, 6 chains with 28 stages, 17 C# objective classes, 14 C# outcome effects, and 256 test commands in the mission areas.

- Each new mission behavior is a new C# objective. 16 of the 17 classes repeat 5 patterns: a ship arrives, a human ship stays near a place, a roll when the players arrive, an item moves, a ship is taken.
- One story is spread over up to 5 files in 3 formats. References between them are strings that only a load check finds, and tags are strings that nothing checks.
- A mission cannot use page outcomes (heat, flags, memories, a follow-up page). Offer chances and mission numbers are split between rules and C#.
- The objectives disagree on shared rules. Leaving the system fails one mission, ends two without pay and pauses the rest. Escort arrives while alone; Lead does not. Rings leak on abandon (only `poi_target_area` markers are swept). Two pairs of objectives share an integrity hash (Capture and ClosePass, HandOver and HoldOut).

### Architecture

2610. **Layers.** Content goes through 4 layers, each with one job:
  1. *Source*: `content/**/*.cs` files of each enabled mod (2652).
  2. *Compile*: Roslyn compiles each mod's files into one in-memory assembly, then a symbol check limits what the code may use (2653).
  3. *Model*: running the content's `Define` methods builds a content set: plain typed objects (2612). The content checks run on the set (2660 to 2666).
  4. *Binding*: the set becomes the runtime objects that the game and the mod already run: `EventRules` for pages, `ChainRules` for chains, `SimulationGenerator` trees with mission spawners for missions and spawns, and the generic step objectives (2630) for mission steps.
2611. **One area.** The code lives in the area `src/HotCargo/Content/`: the public API (`HotCargo.Content` namespace), the compiler, the model, the checks and the binding. The step runtime is in `Content/Steps/`, the roles in `Content/Roles/`. An area that owns a mechanic (Escort guard, item actions, the duel of the scientist) exposes it to content as a role or an effect through `Run.Hooks` or a Core registry, so the content area depends on no other area (spec 17, Rules).
2612. **Definitions.** A content file holds one or more `sealed class X : Story`. A `Story` declares its handles as fields and fills them in `Define()`. A handle is a typed object with a stable ID: `Mission`, `Page`, `Chain`, `Spawn`, `Place`, `Flag`, `Item`, `Beat`. A field initializer only names a handle (`readonly Page offer = new("fence_offer");`); `Define()` gives its content. So two pages can name each other (a cycle) and the compiler still checks both names. The loader finds every `Story` subclass of a compiled assembly in full-name order, so the order is the same on every machine.

Example, the Rumoured Stash (spec 970 to 976). It replaces `Stash/StashObjective.cs`, most of `Stash/StashArea.cs` and `mod/stash/stash.rules`:

```csharp
sealed class RumouredStash : Story
{
    readonly Mission stash = new("rumoured_stash");
    readonly Place site = new("site");
    readonly Spawn ambush = Spawns.ShadyAmbush;

    public override void Define()
    {
        stash.Board(Board.Bounty, at: Station.Trade, chance: t => t.Stash.OfferChance)
            .Title("Rumoured Stash")
            .Text($"A drunk at the bar sells you coordinates in the {Token.MissionSystem} system: a smuggler's stash, credits and maybe tech. Others heard the rumour too. Go now, or the corporation gets there first.")
            .Terms(fee: 0.2f, flatHeat: 2, informant: 0)
            .Place(site, Place.Marker(3000..12000, hidden: true).AwayFrom(Game.Tags.Sun, 6000).AwayFrom(Game.Tags.Station, 4000))
            .Step(Step.Reach(Fleet.Any, site, radius: 1200)
                .Line($"Find the stash. Found first: {Token.Chance("found")}. Tech: {Token.Chance("tech")}.")
                .OnLeave(Leave.EndWithoutPay)
                .OnArrive(Roll.Chance("found", Chance.Grows(t => t.Stash.FoundFirstBase, t => t.Stash.FoundFirstPerMinute, t => t.Stash.FoundFirstMax))
                    .Hit(Outcome.Weight(t => t.Stash.EmptyWeight).Say("Empty. Someone got here first.").End(Result.Success, pay: false),
                         Outcome.Weight(t => t.Stash.AmbushWeight).Say("The corporation got here first. It's a trap!")
                             .Spawn(ambush).Then(Step.Defeat(ambush).Line("Survive the ambush")).NoPay())
                    .Miss(Outcome.Say("The stash is still here.")
                        .Pay(Pay.StandardMoney(t => t.Stash.LootMoneyFactor), Pay.StandardFame(2))
                        .Then(Roll.Chance("tech", t => t.Stash.LootTechChance).Hit(Outcome.Tech(t => t.Stash.LootTechUnits))))))
            .Step(Step.CollectPay);
    }
}
```

### Authoring

2613. **Game IDs are typed.** Content names game data only through generated constants: `Game.Resources`, `Game.Parts`, `Game.Ships` (vanilla built-in ships and the mod designs of spec 76), `Game.Tags` (ship and object tags), `Game.Doodads`, `Game.Factions`, `Game.Nebulas`. The compiler adds a generated source file with these constants to every compile, made from the rules that the game loaded (vanilla and every enabled mod). So a typo in a resource, part, ship or tag is a compile error, and a removed vanilla ID breaks the build that uses it. `Game.Tags` holds the tags that the loaded rules use; content never writes a tag string (2615).
2614. **Tunables are typed reads.** A number in content is a literal or a read of the live tunables (`t => t.Stash.OfferChance`). The read runs at use time, so a change in the settings window applies at the next read. A mission number that a designer tunes is a tunable; a story number (the pay of one page outcome, the heat of one choice) is a literal in the content, as in `events.rules` today. `TunableTiming.cs` and `TUNABLES.md` name the timing of each tunable that content reads at spawn.
2615. **No tag strings.** A spawn handle is its own tag. The binding gives each spawn a unique tag (`hc_c_<story>_<spawn>`), and every step, condition and place that names the handle searches that tag. So a step cannot name a ship that its mission never spawns, and two missions cannot pick up each other's ships.
2616. **Text and tokens.** Text is a C# interpolated string with typed tokens: `$"... {Token.Crates} ..."`. A `Text` value keeps the tokens as placeholders and fills them where the text shows (`EventText.Fill`). Tokens: `Crates`, `MemShip`, `MemSystem`, `JoinDeal`, `MissionSystem`, `Faction`, `Ship(spawn)`, `Item(item)`, `Left` (count left), `Clock`, `Hull(spawn)`, `Chance(row)`, `Count(spawn)`, and the providers that areas add (the Off the Books quote and risk, the research offer fields). The check (2661) refuses a token outside its context: `MemShip` on a page without `Recalls`, `Chance(row)` without that row in the step.
2617. **Names and descriptions.** A mission's title and briefing are inline text. The binding registers its metatype (name key, description key, category, icon sprite `hc_mission_<id>`) in the loaded rules and its strings in the string table, as spec 76 does for ship designs. So no `actions.rules` metatype block and no strings section exists for a mission. Vanilla categories and the category `hc_chains` stay.
2618. **One file per story.** A story file holds a mission or chain with its pages, spawns and places. Shared spawns (raider groups, the corporate patrol, carriers that several stories use) live in `mod/content/Shared/`. The build tool (2654) refuses a Hot Cargo content file with two unrelated stories.

### Content kinds

2619. **Pages.** A `Page` has the fields of a page today (spec 22, `EventRules`): trigger (`Arrival`, `Signal`, `Station`, `Wanted`, `Relic`, `Hail` with its line and target, `Callback` with `Recalls` and its chance, or none), carrier (a spawn handle), title, text, weight and its heat and tech terms, per-run limit, category, needs, choices with needs, costs and weighted outcomes, multiselect options, the offer line, hidden effects and the computed offer. Each field keeps its runtime meaning. A follow-up page is a `Page` handle, not an ID string.
2620. **Outcomes.** `Outcome` is the one effect type (`OutcomeRules` today). Builders: `Say`, `Money`, `MoneyTech`, `Fame`, `Heat`, `Reputation`, `Tech`, `Crew`, `CrewLeaves`, `Resources`, `HullDamage`, `BuyerPrice`, `ClearWanted`, `SetFlag`, `ClearFlag`, `Spawn`, `Next(page)`, `HandOver`, `ContactTurns`, `Chat`, `Result(name)` (a chain page result), `Remember(kind)` (record a memory of the carrier, spec 72), `Effect(effect)`, and for missions `Pay`, `NoPay`, `End`, `Then(step)`, `Settle(share)`, `PayFactor(add)`, `Boost(row, ships, tier)`, `Pin(place, at)`. An effect is a typed value that a C# area registers (`Effects.Join`, `Effects.Leave`, `Effects.Apprentice`, `Effects.Debtor`, `Effects.HalveHeat`, …); content cannot define a new effect (2653).
2621. **Spawns.** A `Spawn` builds a vanilla spawner directly: `Spawn.Ships` (count, distance, allegiance, ship criteria with tier and `Game.Tags`, or one design from `Game.Ships`, AI, crew, labels), `Spawn.Marker` (a doodad from `Game.Doodads`, hidden or shown), `Spawn.Group` (several spawns placed together, with the vanilla placement fields: distance, distance from tags and nebulas, fog). A hostile spawn is scaled by the scaling patch like any rules spawner (spec 28). `Spawn.Wave` is a spawn that a trigger repeats: count from a base and a tier term through `EnemyScale.FightCount`, a live cap through `FightCap`, a tier with base, step and cap, ship tags, a side (random, a place's side, ahead on a route) and a distance. A spawn can carry a role (2639).
2622. **Missions.** A `Mission` has an offer (2623), a title and briefing, contract terms or none, a faction rule, places, steps (2630) and result rows (2629). Rewards are pay (2627).
2623. **Offers.** Where a mission comes from:
  - `Board(list, at, chance)`: the board of a station kind (`Station.Trade`, `Station.Military`), with a chance and optional gates (sector archetype flags, sector range). All board offers spawn right after vanilla system generation, from a random stream seeded by the system seed and the mission ID, never from `Sim.Rand` (the stash pattern, spec 970 and requirement 1897). So a new board mission never moves the rest of the world.
  - `StationVisit(chance)`: once per system, when a human ship first comes near a trade station (the Courier Job).
  - `FromOutcome`: a page outcome spawns it (`Outcome.Spawn(mission)`); it goes into the log at once.
  - `ChainStage`: a chain stage names it (2628).
  - `Beat`: a run beat starts it (2650); it goes into the log at once.
  - `Manual`: a C# area starts it by its handle (the debt collection job, the Buyer).
2624. **Pay at a station.** A mission that pays ends with `Step.CollectPay` (vanilla `ReceiveRewards`). The pay waits at the offering station, at a named station (`PayAt.NearestFriendlyStation` for a beat), or at any station of the system (requirement 2252). Missions whose only reward is contract terms (Off the Books, the Buyer sale) have no pay step.
2625. **Terms.** `Terms(...)` gives the contract terms of an offer (spec 26). A mission that goes into the log at once has zero terms. Limit kept from today: missions in the category `exploration` get no terms.
2626. **Faction.** `Faction.None`, `Faction.OwnerOf(place or spawn)`, `Faction.SystemController`, `Faction.Specific(Game.Factions.X)`. A mission without a faction gives no reputation.
2627. **Pay.** `Pay.StandardMoney(factor)`, `Pay.StandardFame(factor)`, `Pay.StandardReputation(factor)` use the vanilla tier tables with the reward factors of the mod (`Journey/RewardScale.cs`). Pay given on the offer shows in the offer; pay that an outcome adds (`Outcome.Pay`) shows when it is added. A step can hide the pay of its mission until a trigger fires (the shady trap).
2628. **Chains.** A `Chain` has the fields of a chain today (spec 25): title, weight, sector range, station kinds, stages. A stage names a mission or a page handle, a where (`Station`, `Return`, `Arrival` after N sectors), terms, and result rows. A result row has a result (`Result.Success`, `Fail`, `Timeout`, `Lost`, `Abandoned`, `Any`, or a page result), chain flag conditions, outcomes, reputation with the station's faction, chain flags to set and clear, a story line, and the next stage handle or the end. The chain graph check (`ChainModel.Validate`) runs on the built chain.
2629. **Mission results.** A mission has result rows with the shape of chain rows. A board mission can set a flag, add heat or record a memory when it ends. A chain stage keeps its own rows; they apply after the mission's rows.

### Steps

2630. **A step.** A mission is a list of steps that run in order; a step can hold sub-steps that run in order or in any order (vanilla `Sequential`, `AnyOrder`). A step has:
  - `Until(condition)`: it completes when the condition holds. `FailIf(condition)`: it fails when that holds.
  - `Line(text)`: the objective line; `Hidden()`: no line and no pay shown until an outcome reveals the step.
  - `OnLeave(...)`: what happens while the players are out of the step's system: `Leave.Pause` (default; clocks stop), `Leave.Fail`, `Leave.EndWithoutPay`.
  - `TimeLimit(seconds)` (vanilla `TimeLimit`).
  - trigger rows (2635) and orders (2637).
  - a focus target for the objective line (`MissionFocus`).
  The generic step objective runs all of this. It is one `Objective` class with one integrity hash that hashes the content ID, the step path and the state (2671).
2631. **Conditions.** A condition is a typed value, composed with `All`, `Any` and `Not`:
  - `Near(who, place, radius)`: a ship of `who` within `radius` of the place, measured hull to hull or center to center (`Measure.Hull` default, `Measure.Center`). `who` is `Fleet.Any` (a human player significant ship), a spawn, or `Holder(item)`.
  - `Stay(who, place, radius, seconds, needs)`: like `Near`, held for `seconds` that add up over visits; `needs` is a part kind that must work (`Game.Parts` kind, for example a working sensor). On a multi place, each place counts its own time, and `count` places must finish.
  - `Arrived(spawn, place)`: the delivery rule of requirement 1877.
  - `Outside(who, zone)`: out of a place or out of every heat zone.
  - `Dead(spawn)`: every ship of the spawn is junk, gone or out of the fight (a ship that changes allegiance counts as gone).
  - `Gone(spawn)`: no ship of the spawn exists. `Wrecked(spawn)`, `PlayerOwned(spawn)`, `Surrendered(spawn)`.
  - `Holds(Fleet.Any, item)`, `ItemGone(item)`: no unit in the fleet, loose, or in junk storage; `ItemForms` lets an opened case count.
  - `PartGone(item part)`.
  - `Clock(clock) >= seconds`, `Count(spawn) <= n`.
  Ships are hull references: a target that becomes a wreck or changes owner stays the same target (`HullRef` semantics), so `Wrecked` and `PlayerOwned` read it.
2632. **Shortcut steps.** Each shortcut is a step with a fixed `Until`, `FailIf`, line and leave policy, written in content terms:

| Shortcut | Until | FailIf | Replaces |
|---|---|---|---|
| `Step.Reach(who, place, radius)` | `Near` | — | FindLair, the Stash and shady trap arrival |
| `Step.Stay(who, place, …)` | `Stay` | `LostSeconds` empty after the first entry (optional) | Survey, HoldPass, the HoldOut clock, the Sundive dive |
| `Step.Deliver(spawn, place)` | `Arrived` | `Gone(spawn)`, the destination dies (optional) | Escort, Lead, Tow, SalvageTow, the miner's return |
| `Step.Defeat(spawn)` | `Dead` | — | Mayday, the ambush of the shady trap and the stash, ClosePass, vanilla `DefeatShips` for content spawns |
| `Step.Take(spawn)` | `Surrendered` or `PlayerOwned` | `Gone` | Capture, the Prototype surrender |
| `Step.Recover(item, from)` | `Holds` | `ItemGone` after the source is gone | the HandOver recover form, the Prototype core lift, the Sundive recorder |
| `Step.HandOver(item, contact, page)` | the page outcome `HandOver` | `ItemGone`, the contact is gone | HandOver (item, ship delivery, goods) |
| `Step.Escape(Holder(item), Zone.HeatZones)` | `Outside` | `ItemGone` | the Sundive escape |
| `Step.Meet(spawn)` | the shared choice "Ready" | `Gone(spawn)` | the escort meeting (requirements 1850 to 1855) |
| `Step.CollectPay` | the pay is collected | — | vanilla `ReceiveRewards` |

2633. **Places.** A place is a spawn handle (its first ship or doodad), a multi place (every object of a spawn), or a computed point: `Place.RouteShare(share, sunClearance)` (a share of the gate ring, requirement 36), `Place.WatchedRoute(...)` (the Blind Courier route scored by encounters, requirement 1890), `Place.NearestStation(minDistance, friendlyOnly, elseFarthest)`, `Place.Field(ore)` (the Mining Escort field pick, requirement 1860), `Place.PassEntry` and `PassExit`, `Place.Search(place, radius)` (a search circle offset from the real place, Find the Lair). `Pin(place, at)` sets a place at run time (the Listening Post scan spot). One resolver serves every step. A place that cannot resolve drops the offer, as vanilla drops a mission whose objective is invalid.
2634. **Clocks.** A clock counts game seconds: `Clock.Wall` (since the step started), `Clock.SinceOffer`, or `Clock.While(condition)` (only while a condition holds: guarded time, held time). A trigger and a condition name their clock, so "every N seconds" always says of which time.
2635. **Triggers.** A step has trigger rows. A row fires `At`: `OnStart`, `OnArrive(who, place, radius)`, `AtShare(share, of)` (of a route, a clock or a goal), `Every(seconds, clock, first)`, `OnEnd`. A row has an optional roll (`Roll.Chance`, with growth by heat or by minutes since the offer), a fire limit, weighted hit outcomes and miss outcomes. A roll draws from a stream seeded by the mission ID and the row ID (`FastRand`), never from `Sim.Rand`. Examples: the convoy ambush at a share of the route; hold-out waves every N guarded seconds; the shady trap roll at arrival; the stash roll; the mining waves at shares of the ore goal.
2636. **Hidden rewards and reveal.** A step marked `Hidden()` shows nothing until one of its outcomes reveals it (`Outcome.Reveal`, implied by `Then` and `Spawn`). Its pay shows only when added.
2637. **Orders.** An order is a clickable objective line with a text, a condition that enables it, and outcomes. A click sends one MP input (`HotCargoStepOrder`: mission ID, step path, order index) that runs the outcomes in the sim tick. Examples: Listening Post "Start the scan here" (`Pin`), "Intensive scan" (`PayFactor`, `Boost`), and "Leave now" (`Settle` with the earned share).
2638. **Settle.** `Settle(share)` ends the step as complete and scales the mission's pay by the share. `PayFactor(add)` scales it for a later settle or completion. The order line shows the pay that it gives.
2639. **Roles.** A role is a C# behavior for the ships of a spawn:
  - `Role.Escort(guard)`: the meeting, the move orders on the route, the guard rule with its alone clock, warning, raid and loss (requirements 1881 to 1885), the raider focus (`ConvoyTargetPatch`).
  - `Role.Lead(guard)`: follows the nearest player ship, with the same guard rule.
  - `Role.Miner(guard, goal)`: mines its field with salvage and collect orders and returns (requirements 1860 to 1867).
  - `Role.Victim`: runs to the nearest player ship.
  - `Role.Scout`: follows the players until a `Pin`, then holds.
  - `Role.Runner(path)`: flies through places to an exit (the Close the Pass freighters).
  - `Role.Guarding(spawn)`: an escort AI whose patrol origin follows another spawn.
  - `Role.Towed`: no AI; moves only by tow or push.
  - `Role.Focus(factor)`: hostile AI near the ship values it like `factor` times its firepower.
  The guard ring of a role belongs to the mission (2671).

### Run beats

2650. **Beats.** A `Beat` is a run level trigger that starts content: a mission into the log, a page, or a spawn. Triggers: `OnArrival(chance, delay)`, `InSector(range)` once per run in a seeded sector (the relic), `NearStation(kind, distance)`, `Outclassed(ratio, radius)` (Pay It Forward), `ItemAction(item, action)` (the rescue beacon). A beat asks the pacer with its kind (`PacedKinds`) when it has one. Mayday is a beat that starts a mission with `PayAt.NearestFriendlyStation`.
2651. **Mechanics stay in C#.** A beat names the C# parts that it needs as roles and effects: the station attack (raider targeting, the help patch, the rebuild), the scientist (research, defection, the duel), the apprentice and the debtor (hire and follow), thieves and scavengers. Their text, numbers, spawns and pages are content.

### Content from other mods

2652. **Where content comes from.** At game start, Hot Cargo reads every `content/**/*.cs` file of every enabled mod (vanilla `ModInfo.LoadMods`, local and Workshop), in mod list order. Hot Cargo's own content is `mod/content/` and takes the same path, so every test runs the path that other mods use. A player writes content as a small Cosmoteer mod: a `mod.rules` header and a `content` folder. No other folder is read. Reason: in co-op every machine needs the same content, and the vanilla mod list syncs mods with the host (`ModsSyncDialog`).
2653. **Compile and limit.** Hot Cargo compiles each mod's content into one in-memory assembly with Roslyn (`Microsoft.CodeAnalysis.CSharp`), against `HotCargo.dll`, the generated game IDs (2613) and the system types. A symbol check then walks every symbol that the content uses. It allows the `HotCargo.Content` namespace, the read-only fields of the tunables sections, and a list of system types: numbers, `string`, `Math`, `MathF`, ranges, `List`, arrays, `Dictionary`, `string` formatting and interpolation. It refuses every other type and member: no file system, network, threads, tasks, reflection, clock, `System.Random`, `GetHashCode`, unsafe code, and no game types. So content cannot break co-op determinism (spec 17, Co-op) and cannot call the game. Limit: this is a determinism rule, not a security sandbox for hostile code. The compiled assembly is cached by a hash of the mod's files and the Hot Cargo version, so a start without changes does not compile.
2654. **Build tool and SDK.** `tools/content-check` (a .NET console tool) runs the same compile, symbol check and content checks (2660 to 2665) on a content folder without the game, against `HotCargo.dll` and a saved copy of the game IDs. CI runs it on `mod/content` in the `build` job, so a content error fails a PR before any game test runs. The mod ships `hot_cargo/content-sdk/`: `HotCargo.dll` reference, its XML docs, `GameIds.g.cs`, a template `Content.csproj` and the tool. A modder gets IntelliSense and the same checks before they start the game.
2655. **IDs and replacement.** A content ID is `<mod ID>/<id>`; Hot Cargo's own content writes the short `<id>`. A mod can turn off or replace an entry of another mod by its handle or its full ID (`Replace(HotCargo.Missions.RumouredStash, …)`, `Disable(…)`). Two mods that replace the same entry are a load error that names both.
2656. **Errors.** A compile error, a refused symbol or a content check error names the mod, the file and the line. It shows in the log and the error overlay, and the content of that mod turns off; other mods load. Hot Cargo's own content must load: an error in it stops the mod like a broken rules file.
2657. **Co-op.** The start hash (requirement 1513) includes a hash of each mod's content files. A client whose content differs gets a start world difference that names the mods, and the game does not start.
2658. **Reload.** In single player, the debug command `content_reload` compiles all content again. New offers, pages and beats use the new content; missions in progress keep their definition (2672). In co-op, content changes need a game restart.
2659. **Guide.** `docs/content-guide.md` shows how to write a content mod: the folder, the SDK, a template story with a mission, a page and a chain, the checks, how to test with the generic test commands (2668), and how to publish. CI compiles the template and runs it in the headless sim.

### Checks

2660. **Three levels.** The compiler checks types and every reference between handles. The content checks run on the content set before the first run, without game state. The load checks run in the game on the bound objects (resources, parts and tags that only the loaded rules know, and the existing `EventLibrary` and `ChainLibrary` validation). An error stops that mod's content (2656). A warning shows in the log and the overlay; CI fails Hot Cargo's own content on any warning (2654).
2661. **Errors.** A handle defined twice or never defined. A step that names a spawn or place of another mission. A token outside its context (2616). A page graph with an outcome that leads nowhere, or a chain page outcome without a result or a next page. A chain that `ChainModel.Validate` refuses. A trigger share outside 0 to 1, a constant chance outside 0 to 1, a negative weight, all weights 0. A mission result or trigger outcome that gives money, fame or reputation directly (2627). A mission with pay and no `Step.CollectPay`. A flag that content reads and no content sets. An effect, role or place used where its type does not fit (for example `HandOver` on a page that is no contact page).
2662. **Warnings.** A flag that content sets and never reads. A page, spawn or place that nothing uses. A step whose hostile spawn has no leave policy other than the default. A title longer than 40 characters, an objective line longer than 70, a page text longer than 600. A text that uses a word of the banned list instead of the shared terms (CLAUDE.md, Text: tech, vault, heat, Buyer, contract, hunters). A board mission whose pay at the default tunables lies outside 0.25 to 4 times a standard mission (the balance range of `BALANCE.md`).
2663. **Clear deals.** A choice whose cost is not on its button, or whose outcomes all cost more than the button says, is an error (pillar 2206). The check reads the cost fields and the sure effects, not the text.
2664. **Co-op rules.** A step order, a meeting choice and every page choice go through an MP input or a shared choice by construction; content has no other way to change the sim. The check refuses a role or effect that its area marks as single player only.
2665. **Coverage.** Each mission, page and beat must appear in at least one game test or co-op step through the generic test commands (2668). `tools/content-check --coverage` lists the content that no test names; CI fails Hot Cargo content without coverage.
2666. **Pure checks.** The graph and text checks are pure functions in `Content/ContentCheckModel.cs` with unit tests (`tests/TIERS.md`), so they run in the unit test project without the game.

### Runtime, saves and telemetry

2671. **Markers belong to the mission.** Every marker, ring and point of interest that a step, place or role makes is listed in the mission's step state. The runtime removes all of them when the mission completes, fails or leaves the log, now or at the next arrival in that system (requirement 2250). So no ring leaks.
2672. **Saves.** The vanilla mission save holds the generic step objectives. A step objective saves the content ID, the step path and its state (clocks, rolls, spawned ships, markers, held items, the pinned places), never the definition. On load the runtime finds the definition by ID. A save that names content that no longer exists loads with that mission failed and a log line. Beta rule: saves of older builds may break (CLAUDE.md, Agents).
2673. **Co-op and stasis.** Steps, triggers, roles and orders run in the sim tick. Positions use `DetWorldCenter`. Rolls use the streams of 2635. Each condition states its stasis rule: `Near`, `Arrived` and `Outside` read a ship in stasis at its stasis position; part conditions (`Stay` with `needs`, an item part) wait until the ship is live; an escort role in stasis can be lost but is not raided (requirement 1883).
2674. **Telemetry.** Mission events name the content ID and its mod. New events: `content.loaded` (mods, files, compile milliseconds, cache hit, warnings, errors), `mission.step` (mission, step path, shortcut type, why: start, complete, fail, reveal, settle), `mission.trigger` (mission, row, roll, chance, outcome index), `mission.order` (mission, order, player). Trigger and order outcomes write run log lines like page outcomes (requirement 731).
2675. **Interfaces that other areas read.** Code that asks about a mission asks the step runtime, not a class: `MissionQuery.Kind(m)` (the offer list kind: shady, chain, normal), `MissionQuery.TargetLost(m)` (a failed `Deliver`, `Defeat` victim or `HandOver`), `MissionQuery.Cargo(m)` (items to take back), `MissionQuery.Escorts(sim)` (ships with an escort role). This replaces the type checks in `Ux/MissionSelect.cs`, `Chains/ChainRunner.cs`, `Telemetry/*`, `Contracts/AcceptPatch.cs` and the autotests.

### Tests

2667. **Content check test.** The game test `content-check` loads every enabled content folder in the headless sim, runs the load checks and fails on any error or warning in Hot Cargo content.
2668. **Generic test commands.** These work on any content: `ms_force <id>` (offer and accept a mission here), `ms_step` (finish the active step the way a player would: move the fleet, fill the clock, give the item, kill the spawn), `ms_fail`, `ms_when <row> [hit|miss|outcome n]` (fire a trigger row with a fixed roll), `ms_order <n>`, `ms_leave`, `beat_force <id>`, `page_open <id>`. Fields: `ms_step`, `ms_state`, `ms_result`, `ms_clock`, `ms_spawned <spawn>`, `ms_markers`. They replace the per-mission commands that a batch migrates. A mission test is a script of these commands; a co-op step uses them with `mp`.
2669. **Same behavior, checked.** Each migration batch records a trace of each migrated mission before and after: the active step, the step state, markers, spawns and pay, every 5 sim seconds, from the same seed and script (`ms_trace on`; the old objectives write the same line format through a temporary shim that the batch deletes). The batch PR shows that the traces match, or lists each difference with its reason.

### Vanilla missions

2670. **Vanilla missions stay vanilla.** Bounty, Fleet Bounty, Pirate Hunt, Faction Hunt, Explore, the asteroid field clears, Station Rescue, Station Contact, the base destructions, Visit System, Ambush and Resource Delivery stay vanilla rules and code with the mod's patches (pay factors, contract terms, scaling, goods delivery). Reason: they work, vanilla maintains them, and a copy adds risk without a new behavior. Content can turn a vanilla mission off (`Vanilla.Disable(Game.Missions.Bounty)` sets its spawner chance to 0) and offer its own version. The inventory lists the vanilla missions. Revisit when the mod changes how one of them plays.

### Migration

2697. **Batches.** One PR per batch, in this order. Each batch moves its content, deletes the C# and rules that it replaces, updates the specs and docs that describe them, and keeps every game test and co-op step green:
  1. *Runtime*: the compiler, symbol check, game IDs, model, checks, binding skeleton, `tools/content-check`, the SDK folder, `content-check` test, `content.loaded` telemetry, the generic test command frame. No content moves.
  2. *Pages, chains and spawns*: a converter writes the content of `events.rules`, `pages.rules`, `chains.rules`, `spawns.rules`, `hulks.rules` and `sysgen_events.rules` as story files; the converter is deleted after the batch. `EventLibrary` and `ChainLibrary` read the bound content. Every event and chain test stays green without changes.
  3. *Steps and the proof*: the step runtime, conditions, clocks, triggers and places; Rumoured Stash and the shady trap (deletes `StashObjective`, `ShadyTrapObjective`, `AmbushFile`).
  4. *Presence*: Survey, Find the Lair, Hold the Pass, Sundive.
  5. *Delivery and roles*: Convoy Duty, the chain escort, the Blind Courier, both tows, Salvage Rights (deletes `EscortObjective`, `LeadObjective`, both `TowObjective`s, `EscortMeeting`).
  6. *Holds, waves and orders*: Drone Siege, Claim Jumpers, Listening Post, Close the Pass, Mining Escort.
  7. *Items and capture*: the hand-overs (courier, contacts, goods, ship delivery), Prototype Retrieval, Repossession.
  8. *The rest of the missions*: Joint Strike, Discreet Bounty, the event missions (Rivals, Siege, Event Bounty, Rescue Tow, Off the Books, Courier Job), the chain stage missions, the debt collection job, the Buyer, Mayday.
  9. *Beats*: Mayday's trigger, the relic, the station attack, Pay It Forward, the callbacks.
  10. *Cleanup*: the metatype and sysgen rules, `MechanicsArea` chances, the per-mission test commands, `tools/missions-inventory.py` (replaced by `tools/content-check --list`); CONTRIBUTING.md, the skills, `MISSIONS.md`, `EVENTS.md`, `CHAINS.md`, `WORLDS.md`.
2698. **Behavior changes.** The migration keeps behavior, except these fixes, each named in its batch PR: every escort role completes and draws its ambush only while guarded (Lead's rule today; Escort today arrives and draws the ambush alone); rings never leak (2671); every step has one integrity hash (2630); a route of length 0 does not divide by zero; board offers draw from their own stream (2623), so systems generate differently from today; Sundive pays its contract terms when its category allows them, or its terms go away.
2699. **Done.** The migration is done when the inventory lists no `HotCargo*` objective class except the generic step objective, no mission rules file, and no per-mission test command, and every mission, page, chain and beat is content.
