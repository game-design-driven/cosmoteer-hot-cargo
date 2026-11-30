## 77. Mission content

**Status: spec of record for the content system. The build follows in batches (2697).** Built in batch 1: the layers (2610), the area (2611), stories and handles for missions, steps, spawns and rolls (2612), typed game IDs without sprites and vanilla metatypes (2615), tunables selectors (2616), spawn ownership (2617), text with the tokens `MissionSystem`, `Crates`, `ChanceOf` and `Defeated` (2618), names and descriptions (2619), the mission effects `End`, `Spawn`, `Start`, `Pay`, `Roll` and `Tech` (2623), marker and rules-file spawns (2624), board offers (2626), standard money and fame pay (2627), the steps `Reach`, `Defeat` and `CollectPay` with hidden steps and leave policies (2630, 2632 in part), arrival rolls (2635), loading from mods, the content rules and the tool (2652 to 2654, without the shipped tool), full IDs and the API version (2655, 2656), the content hash (2657), errors (2658, without `content_reload`), the checks that `ContentCheckModel` holds (2660 to 2662 in part, 2666), saves (2672), the event `content.loaded` (2674), and the generic commands of the stash test (2668 in part). The rest is not built yet.

Missions, pages, chains, spawns and run beats are content: C# source files that call only the typed building blocks of `HotCargo.Content`. The game compiles the content of every enabled mod at start, Hot Cargo included. The compiler and the content checks find wrong names, broken graphs and broken rules before a run starts. A new mission that only combines known blocks needs no change to the mod's code.

User decisions, 2026-11-30: content is C# (not rules, YAML or a script language); other mods can add content; "easy to read, write, typesafe, checked, smart … catches real issues before any code is run, and useful for modders". The author decides about vanilla missions (2670).

### Why

`tools/missions-inventory.py` lists what exists, from the code and the rules (run it; do not copy its output into docs). On `main` at `26d8fd81` it found 41 mission blocks in rules, 4 missions made in code, 74 events and pages, 6 chains with 28 stages, 17 C# objective classes, 14 C# outcome effects, and 256 test commands in the mission areas.

- Each new mission behavior is a new C# objective. 16 of the 17 classes repeat 5 patterns: a ship arrives, a human ship stays near a place, a roll when the players arrive, an item moves, a ship is taken.
- One story is spread over up to 5 files in 3 formats. References between them are strings that only a load check finds. Tags are strings that nothing checks. C# areas open 14 pages and spawns by string.
- A mission cannot use page outcomes (heat, flags, memories, a follow-up page). Offer chances and mission numbers are split between rules and C#.
- The objectives disagree on shared rules. A departure from the system fails one mission, ends two without pay and pauses the rest. Escort arrives while alone; Lead does not. Rings leak on abandon, because only `poi_target_area` markers are swept. Two pairs of objectives share an integrity hash (Capture and Close the Pass, HandOver and Hold Out).

### Architecture

2610. **Layers.** Content goes through 4 layers. Each layer has one job:
  1. *Source*: the `content/**/*.cs` files of each enabled mod (2652).
  2. *Compile*: Roslyn compiles the files of each mod into one assembly. Then the content rules check every operation in it (2653).
  3. *Model*: the loader runs the `Define()` method of each story. The result is a content set of plain typed objects (2612). The content checks run on the set (2660 to 2666).
  4. *Binding*: the set becomes the objects that the game and the mod already run: `EventRules` for pages, `ChainRules` for chains, `SimulationGenerator` trees with mission spawners for missions and spawns, and the step objective (2630) for mission steps.
2611. **One area.** The code lives in the area `src/HotCargo/Content/`: the public API (namespace `HotCargo.Content`), the compiler, the model, the checks and the binding. The step runtime is in `Content/Steps/`, the roles in `Content/Roles/`. Other areas give content their mechanics as roles, effects and slots (2613, 2623, 2639), through registries in Core, so the content area depends on no other area (spec 17, Rules).
2612. **Stories and handles.** A content file holds one or more `sealed class X : Story`. A story declares its handles as fields and gives them their content in `Define()`. A handle is a typed object: `Mission`, `Page`, `PageResult`, `Chain`, `Stage`, `Step`, `Spawn`, `Place`, `Flag`, `ChainFlag`, `Item`, `Roll`, `Value<T>`, `Beat`. The handle's ID is the story name and the field name in snake case (`fence_ledger.offer`); an `[Id("...")]` attribute pins another ID. So two pages can name each other (a cycle), and the compiler checks both names. The loader finds every `Story` subclass in full-name order, so the order is the same on every machine.
2613. **Slots.** A C# area that opens content by itself declares a typed slot in Core: `Slots.Scientist.PartnerYield : PageSlot`, `Slots.OffBooks.Meet : MissionSlot`, `Slots.Debt.Collect : MissionSlot`, `Slots.Journey.Buyer : MissionSlot`. Content fills a slot: `Slots.Scientist.PartnerYield.Is(partnerYield)`. A slot that no content fills, or that two mods fill, is a load error. A mod replaces a Hot Cargo slot with `Replace`. So no C# code names content by a string.
2614. **Two styles.** Data-heavy definitions (pages, chains, spawns, places, rolls) use object initializers with `required` members; they read like the rules files of today. Behavior (steps, conditions, triggers, outcomes) uses factory methods and builder calls. Factories live in plural classes (`Spawns.Ships`, `Places.Marker`, `Steps.Reach`, `Outcomes.Pay`), so a factory name never equals a handle type.

Example: the Rumoured Stash (spec 970 to 976) is `mod/content/RumouredStash.cs`. It replaced `Stash/StashObjective.cs`, `Stash/StashArea.cs` and `mod/stash/stash.rules`.

Design sketch, not built yet (batch 3): a chain stage loop, from The Fence's Ledger (spec 25):

```csharp
sealed class FenceLedger : Story
{
    readonly Chain ledger = new();
    readonly Stage courier = new(), standing = new(), closed = new();
    readonly Mission freight = new();
    readonly Page standingPage = new();
    readonly PageResult sold = new(), later = new(), close = new();

    public override void Define()
    {
        Shared.Missions.Escort(freight, lostSeconds: 240);
        standingPage.Is(new()
        {
            Title = "The Fence's Ledger: Mara's Account",
            Text = "Mara's dock master waves you in. \"Your account is open. Usual rates.\"",
            Choices =
            [
                new("Sell one crate.") { Need = new() { Tech = 1 }, Cost = new() { Tech = 1 }, Outcomes = [new() { Text = "Mara counts it twice.", MoneyTech = 1.33f, Heat = -5, Result = sold }] },
                new("Not today.") { Outcomes = [new() { Text = "\"The offer stands.\"", Result = later }] },
                new("Close the account.") { Outcomes = [new() { Text = "Mara shrugs.", Result = close }] },
            ],
        });
        ledger.Is(new()
        {
            Title = "The Fence's Ledger",
            Stations = [Station.Trade],
            Stages =
            [
                courier.Is(new(freight) { Title = "Quiet Freight", Text = "Escort Mara Quell's freighter to the outer jump point.", Rows = [new(Result.Success) { Next = standing }] }),
                // A stage entered again waits for its where again: the page opens after the ships leave and come back (2628).
                standing.Is(new(standingPage) { Rows = [new(sold) { Next = standing }, new(later) { Next = standing }, new(close) { Story = "You closed your account with Mara." }] }),
            ],
        });
    }
}
```

### Authoring

2615. **Game IDs are typed.** Content names game data only through generated constants: `Game.Resources`, `Game.Parts`, `Game.PartKinds`, `Game.Ships` (vanilla built-in ships and the mod designs of spec 76), `Game.Tags`, `Game.Doodads`, `Game.Factions`, `Game.Nebulas`, `Game.Sprites`, `Game.Missions` (vanilla metatypes). The loader generates the source of these constants from the rules that the game loaded (vanilla and every enabled mod) and adds it to every compile. `Game.Tags` also holds the tags that C# code sets, from a tag registry in Core (`hc_escort_ship`, `hc_escort_raider`, `hc_hunter`, `hc_buyer`, and others). So a typo in a resource, part, ship or tag is a compile error, and a removed vanilla ID breaks the build that uses it.
2616. **Tunables are typed reads.** A number in content is a literal or a tunables selector: an expression lambda that reads the live tunables (`t => t.Stash.OfferChance`). The runtime calls the selector when it needs the value, so a change in the settings window applies at the next read. A mission number that a designer tunes is a tunable. A story number (the pay of one page outcome, the heat of one choice) is a literal in the content, as in `events.rules` today. A mod cannot add tunables (question Q2).
2617. **Spawns belong to the mission instance.** A step, condition and place read the ships and objects that this mission instance spawned, by the IDs in its step state (2672). An offer spawn gets the tag `<metatype>_<spawn>`. The step objective searches that tag once, in the spawn batch of its own offer (vanilla search mode `Latest`), and then keeps the object's ID. An outcome spawn keeps the IDs of the ships that it made. So two offers of the same mission, or two missions that use one shared spawn, never pick up each other's ships. Content writes no tag string.
2618. **Text and tokens.** Text is a C# interpolated string with typed tokens, through the `Text` type and its interpolated string handler: `$"... {Token.Crates} ..."`. A `Text` keeps each token as a placeholder and fills it where the text shows (`EventText.Fill`). Tokens: `Crates`, `MemShip`, `MemSystem`, `JoinDeal`, `MissionSystem`, `Faction`, `Ship(spawn)`, `Item(item)`, `Left(spawn)`, `Clock(clock)`, `Hull(spawn)`, `ChanceOf(roll)`, `Value(value)`, and the tokens that areas register in Core (the Off the Books quote and risk, the research offer fields). The check (2661) refuses a token outside its context, for example `MemShip` on a page without `Recalls`. A plain interpolated string, a string concatenation with a number and every `ToString` are refused (2653), so text never follows the culture of one machine.
2619. **Names and descriptions.** Every mission gets its own metatype, which the binding adds to the loaded rules (`MissionMetatypes`): the ID, the category, auto-track and keep-in-log. Its name and description keys are two shared keys (`HotCargoContent/Name` is `{content_name}`, `HotCargoContent/Desc` is `{content_desc}`). The step objective fills these arguments from the inline title and text (`GetStringArgs`), as `ChainStageReward` does for chains today. So the string table never changes at run time. Categories: the vanilla ones and `hc_chains`. The icon is a sprite that the rules of a mod define, named through `Game.Sprites`.
2620. **One file per story.** A story file holds a mission or a chain with its pages, spawns and places. Shared parts (raider groups, the corporate patrol, carriers that several stories use, stage missions that several chains use) live in `mod/content/Shared/`. A shared mission is a static method that configures a handle of the calling story, for example `Shared.Missions.Escort(freight, lostSeconds: 240)`.

### Content kinds

2621. **Pages.** A `Page` has the fields of a page today (spec 22, `EventRules`): trigger (`Arrival`, `Signal`, `Station`, `Wanted`, `Relic`, `Hail` with its line and target, `Callback` with `Recalls` and its chance, or none), carrier (a spawn handle), title, text, weight with its heat and tech terms, per-run limit, category, needs, choices with needs, costs and weighted outcomes, multiselect options, the offer line, hidden effects and the computed offer. Each field keeps its runtime meaning. A follow-up page is a `Page` handle. A chain page result is a `PageResult` handle. A need can ask that a mission is not active (`Need.NotActive(mission)`). Every page has a free choice: a choice with no need, no cost and no need points, so the players always have a way out.
2622. **Gambles.** A choice whose outcomes differ in more than their text is a gamble. Pillar 2206 allows a gamble in a dialog only with the user's yes, so a gamble needs the marker `Gamble = true`. The check lists every marked choice (`tools/content-check --list gambles`). An unmarked choice whose outcomes differ is an error.
2623. **Outcomes.** An outcome (`OutcomeRules` today) holds a text and a list of effects. Page effects: `Money`, `MoneyTech`, `Fame`, `Heat`, `Reputation`, `Tech`, `Crew`, `CrewLeaves`, `Resources`, `HullDamage`, `BuyerPrice`, `ClearWanted`, `SetFlag`, `ClearFlag`, `Spawn`, `Next(page)`, `HandOver(payFactor)`, `ContactTurns`, `Chat`, `Result(pageResult)`, `Remember(kind)` (a memory of the carrier, spec 72), `Effect(effect)`. Mission effects: `Pay`, `ScalePay(factor)`, `End(result, pay)`, `Start(step)`, `Roll(roll)`, `Set(value, …)`, `Boost(trigger, ships, tier)`, `Pin(place, at)`, `Later(seconds, …)` (a delayed outcome: news, and reputation with the client and its enemy, 2677). An `Effect` names a C# effect that an area registers in Core (`Effects.Join`, `Effects.Leave`, `Effects.Apprentice`, and others). Content cannot define an effect (2653).
2624. **Spawns.** A `Spawn` builds a vanilla spawner: `Spawns.Ships` (count, allegiance, ship criteria with a tier and `Game.Tags`, or one design of `Game.Ships`, AI, crew, labels), `Spawns.Marker` (a doodad of `Game.Doodads`), `Spawns.Group` (several spawns placed together). Placement uses the vanilla fields (distance, distance from tags and nebulas, fog) from an explicit anchor: the offering station, a place, the fleet or another spawn. A hostile spawn is scaled by the scaling patch (spec 28). A spawn that a trigger repeats takes scale options: a count from a base and a tier term (`EnemyScale.FightCount`), a live cap (`FightCap`), a tier with base, step and cap, and a side (random, the side of a place, ahead on a route). A spawn can carry roles (2639). A mission's `Spawns` list spawns at the offer; a step's list spawns when the step starts; `Outcomes.Spawn` spawns at once. Hostile ships spawned with an offer stay neutral until the accept (requirement 2300); the binding applies that rule.
2625. **Missions.** A `Mission` has an offer (2626), a title and a briefing, contract terms or none, a faction rule (`Faction.None`, `OwnerOf`, `SystemController`, `Specific`), its spawns, its steps (2630) and result rows (2629). Rewards are pay (2627).
2626. **Offers.** Where a mission comes from:
  - `Offers.Board(list, at, chance)`: the board of a station kind (`Station.Trade`, `Station.Military`), with a chance and optional gates (sector archetype flags, a sector range). Every board offer spawns right after vanilla system generation, inside the own-stream scope of requirement 1897. The scope saves `Sim.Rand`, gives the spawn a stream that the system seed and the mission ID seed, and puts `Sim.Rand` back after. So a new board mission never moves the rest of the world. A place that cannot resolve drops the offer, as vanilla drops a mission with an invalid objective.
  - `Offers.StationVisit(chance)`: once per system, when a human ship first comes near a trade station (the Courier Job).
  - `Offers.FromOutcome`: a page outcome spawns it (`Outcomes.Spawn(mission)`). It goes into the log at once.
  - `Offers.Stage`: a chain stage names it (2628).
  - `Offers.Beat`: a run beat starts it (2650). It goes into the log at once.
  - `Offers.Slot`: a C# area starts it through its slot (2613).
2627. **Pay.** `Pay.StandardMoney(factor)`, `Pay.StandardFame(factor)` and `Pay.StandardReputation(factor)` use the vanilla tier tables with the mod's reward factors (`Journey/RewardScale.cs`). A mission whose last step is `Steps.CollectPay` (vanilla `ReceiveRewards`) pays at a station: the offering station, a named station (`PayAt.NearestFriendlyStation`), a later station of the client's faction (`PayAt.ClientStation`, the late pay of 2677), or any station of the system (requirement 2252). `CollectPay` with no pay completes at once. A mission without `CollectPay` pays at the site when its last step completes, and has no contract bonus (spec 26): a mission whose reward is the find (the Rumoured Stash). The step runtime gives that pay before it ends the mission, because vanilla `Objective.Complete` skips the rewards of an objective whose completion ends its mission. A mission that pays for a found item at a station hands the item over before the pay step (Sundive, Prototype Retrieval, The Black Box). A mission effect gives no money, fame or reputation directly: `Pay` adds to the pay, `ScalePay` scales it, `End(result, pay: false)` drops it. The offer shows its pay, and an outcome that adds pay shows it.
2628. **Chains.** A `Chain` has the fields of a chain today (spec 25): title, weight, sector range, station kinds, and `Stage` handles. A stage names a mission or a page, a where (`Station`, `Return`, `Arrival` after N sectors), its title and briefing (they override the mission's), terms, and result rows. A row has a result (`Result.Success`, `Fail`, `Timeout`, `Lost`, `Abandoned`, `Any`, or a `PageResult`), chain flag conditions, outcomes, reputation with the station's faction, chain flags to set and clear, a story line, and the next stage or the end. A stage that the chain enters again waits for its where again: a page stage at the station opens when a human ship comes into `PageTriggerDistance` after it left. A cycle with no wait is an error. `ChainModel.Validate` runs on the built chain. `Flag` is a run flag; `ChainFlag` is a flag of one chain instance.
2629. **Mission results.** A mission has result rows with the shape of chain rows. A board mission can set a flag, add heat or record a memory when it ends. A chain stage keeps its own rows; they apply after the mission's rows. Only a step with `TimeLimit` gives the result `Timeout`. A row for `Result.Abandoned` says what happens when the players leave the mission behind (2677).

### Steps

2630. **A step.** A mission is a list of `Step` handles. They run in order; a step can hold sub-steps that run in order or in any order (vanilla `Sequential`, `AnyOrder`). Every step is declared before the run starts, so each step has a stable path for saves and orders. A step has:
  - `Until(condition)` and `FailIf(condition)`.
  - `Line(text)`, and `Hidden()`: a hidden step shows no line and no pay, and waits until an outcome starts it (`Start(step)`). A hidden step that no outcome starts is an error.
  - `OnLeave(...)`: what happens while the players are out of the step's system: `Leave.Pause` (default; clocks stop), `Leave.Fail`, `Leave.EndWithoutPay`.
  - `TimeLimit(seconds)` (vanilla `TimeLimit`).
  - trigger rows (2635), orders (2637), and a focus target for the objective line (`MissionFocus`).
  One generic objective class runs every step. It lives in `HotCargo.dll`, has one serial type name and one integrity hash, and hashes its content ID, step path and state in a fixed order (2672).
2631. **Ship states and conditions.** A ship of a spawn has one state: `Live`, `Surrendered`, `Wreck`, `PlayerOwned`, `Taken` (another allegiance took it, requirement 1883), `Gone`. Ships are hull references, so a ship that becomes a wreck or changes owner stays the same target. Conditions are typed values, composed with `All`, `Any` and `Not`, with explicit quantifiers over the ships of a spawn (`Ships(spawn).Any(...)`, `.All(...)`, `.Count(...)`):
  - `Is(state)`: a ship is in that state.
  - `Near(place, radius)`: within `radius` of a place, measured hull to hull (`Measure.Hull`, default) or center to center (`Measure.Center`). The subject is `Fleet.Any` (a human player significant ship), the ships of a spawn, or `Holder(item)`.
  - `Arrived(place)`: the delivery rule of requirement 1877.
  - `Outside(zone)`: out of a place, or out of every heat zone.
  - `Holds(item)` and `ItemGone(item)`: no unit in the fleet, loose, or in junk storage. An item's `Forms` let an opened case count.
  - `Clock(clock) >= seconds`, `Value(value)` compared with a number, and a role's measures (`escort.Lost`, `miner.Mined`, `miner.Done`).
2632. **Shortcut steps.** Each shortcut is a step with a fixed `Until`, `FailIf`, line and leave policy:

| Shortcut | Until | FailIf | Replaces |
|---|---|---|---|
| `Steps.Reach(who, place, radius)` | `Near` | — | Find the Lair, the stash and shady trap arrival |
| `Steps.Stay(who, places, radius, seconds, needs, count, lostSeconds)` | each place held for `seconds`, added up over visits; `needs` is a part kind that must work; `count` places of a multi place | the place stays empty for `lostSeconds` after the first entry | Survey, Hold the Pass, the Hold Out clock, the Sundive dive |
| `Steps.Deliver(spawn, place)` | `Arrived` | the ship is `Taken` or `Gone`, or the destination dies | Escort, Lead, both tows, the miner's return |
| `Steps.Defeat(spawn)` | every ship is `Wreck`, `Taken` or `Gone` | — | Mayday, the shady trap and stash ambush, Close the Pass, `DefeatShips` for content spawns |
| `Steps.Take(spawn)` | `Surrendered` or `PlayerOwned` | `Gone` | Capture, the Prototype surrender |
| `Steps.Recover(item, from)` | `Holds` | `ItemGone` after the source is gone | the hand-over recover form, the Prototype core lift, the Sundive recorder |
| `Steps.HandOver(item, contact, page)` | the page effect `HandOver` | `ItemGone`, or the contact is gone | hand-overs: item, ship delivery, goods |
| `Steps.Escape(item, zone)` | the holder is `Outside` | `ItemGone` | the Sundive escape |
| `Steps.Meet(spawn)` | the shared choice "Ready" | the ship is `Gone` | the escort meeting (requirements 1850 to 1855) |
| `Steps.CollectPay` | the pay is collected | — | vanilla `ReceiveRewards` |

2633. **Places.** A place is a spawn (its first ship or doodad), a multi place (every object of a spawn), the offering station (`Places.OfferStation`), or a computed point: `Places.RouteShare(share, sunClearance)` (a share of the gate ring, requirement 36), `Places.WatchedRoute(...)` (the Blind Courier route scored by encounters, requirement 1890), `Places.NearestStation(minDistance, friendlyOnly, elseFarthest)`, `Places.Field(ore)` (the Mining Escort field, requirement 1860), `Places.PassEntry` and `PassExit`, `Places.Search(place, radius)` (a search circle offset from the real place, Find the Lair). `Pin(place, at)` sets a place at run time (the Listening Post scan spot). One resolver serves every step. Friendly places and spawns stay out of heat zones by default.
2634. **Clocks and values.** A clock counts game seconds: `Clock.Wall` (since the step started), `Clock.SinceOffer`, or `Clock.While(condition)` (only while a condition holds: guarded time, held time). A trigger and a condition name their clock. `Share.Of(clock, total, steps)` is a share of a clock in whole steps (the Hold Out pay on an early leave, requirement 141). A `Value<T>` is a number or text that the mission state keeps (the Off the Books price and risk, requirement 1804; the Mining Escort goal, requirement 1861). Outcomes set it; tokens and conditions read it.
2635. **Triggers.** A step has trigger rows. A row fires `OnStart`, `OnArrive(who, place, radius)`, `AtShare(share, of)` (of a role's route, a clock or a role's measure), `Every(seconds, clock, first)` or `OnEnd`. A row runs a `Roll` (a chance that can grow with heat or with minutes since the offer, weighted hit outcomes, miss outcomes) or plain outcomes, and has a fire limit. A roll draws from a stream that the mission instance ID, the row ID and the row's fire count seed; the step state saves the count. A roll never draws from `Sim.Rand`.
2636. **Order inside one tick.** The step runtime runs in this order in each sim tick: roles, then `Until`, then `FailIf`, then trigger rows in row order, then orders in input order. When `Until` and `FailIf` hold in the same tick, the step completes. So an arrival comes before an ambush in the same tick (requirement 1893).
2637. **Orders.** An order is a clickable objective line with a text, a condition that enables it, a limit, and outcomes. A click sends one MP input (`HotCargoStepOrder`: mission ID, step path, order index, and the step's order count). The sim tick runs it only if the mission and the step are active, the order is enabled, and the count matches. So a late or double click does nothing. Examples: Listening Post "Start the scan here" (`Pin`), "Intensive scan" (`ScalePay`, `Boost`, a limit per wave), "Leave now" (`End` with `ScalePay` of the earned share).
2638. **Hidden pay and reveal.** A hidden step shows no line and no pay until `Start(step)` starts it. Its pay shows when an outcome adds it.
2639. **Roles.** A role is a C# behavior for the ships of a spawn. It returns a typed object with its measures and conditions:
  - `Roles.Escort(guard)`: the move orders on the route, and the guard rule with its alone clock, warning, raid and loss (requirements 1881 to 1885). Measures: `Route` (starts at the meeting spot and can pass the start point, requirement 1855), `Guarded`, `Lost`. The meeting is `Steps.Meet`, not the role.
  - `Roles.Lead(guard)`: follows the nearest player ship, with the same guard rule.
  - `Roles.Miner(guard)`: mines its field with salvage and collect orders and returns (requirements 1860 to 1867). Measures: `Mined`, `Goal`, `Done`.
  - `Roles.Victim`: runs to the nearest player ship.
  - `Roles.Scout`: follows the players until a `Pin`, then holds.
  - `Roles.Runner(path)`: flies through places to an exit (the Close the Pass freighters).
  - `Roles.Guarding(spawn)`: an escort AI whose patrol origin follows another spawn.
  - `Roles.Raider(target)`: hostile AI near the target values it like `EscortRaiderFocus` times its own firepower and may attack it off radar (requirement 1885).
  - `Roles.Towed`: no AI; the ship moves only by tow or push.
  A ring or marker of a role belongs to the mission (2671).

2676. **Run rules that content keeps.** Content pages open only through `EventRunner.Open`, so they keep the page gate of spec 22: a page opens only while the run runs and a human ship with crew is in the system (`Run.PagesAllowed`), and the sim closes a waiting or parked page with no result at the run end and in a tick without crew ([#437](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/437) "fix(events): no page after the run end or without crew; the end screen comes first"). Content pay goes through vanilla rewards and the mod's money paths, so the run end score (`Run.Hooks.SetScore`, `ScoreModel`) counts it with no extra code. A new systematic rule for missions or pages lands in this section, so content cannot bypass it.

2677. **Missions left behind.** Content keeps the settlement rules of [#434](https://github.com/game-design-driven/cosmoteer-hot-cargo/pull/434) "feat(settle): missions left behind end, bring news and late pay; the stash pays at the site". A mission whose systems all lie behind the players (`MissionQuery.Systems`) ends by its `Result.Abandoned` row. Without a row, the kind comes from its steps, not from a list: only `CollectPay` left is unpaid work (late pay); a `Deliver`, a `Stay` or a `Meet` with a victim is a guard job; any other step is a job; a mission without a client faction has no kind. Late pay (`PayAt.ClientStation`) rolls once, at the first later station of the client's faction, a chance and a share from a standing score (reputation and heat), and fixes the money then. News (`Outcomes.Later`) arrives after a delay with reputation changes. The numbers are the tunables of that PR.

### Run beats

2650. **Beats.** A `Beat` is a run level trigger that starts content: a mission into the log, a page, or a spawn. Triggers: `OnArrival(chance, delay)`, `InSector(range)` (once per run, in a sector that the run seeds, the relic), `NearStation(kind, distance)`, `Outclassed(ratio, radius)` (Pay It Forward), `ItemAction(item, action)` (the rescue beacon). A beat that the pacer gates names its pacer kind (`PacedKinds`). Mayday is a beat that starts a mission with `PayAt.NearestFriendlyStation`.
2651. **Mechanics stay in C#.** A beat names the C# parts that it needs as roles, effects and slots: the station attack (raider targeting, the help patch, the rebuild), the scientist (research, defection, the duel), the apprentice and the debtor (hire and follow), thieves and scavengers. Their text, numbers, spawns and pages are content.

### Content from other mods

2652. **Where content comes from.** At game start, after the mod's ship designs (spec 76), Hot Cargo reads every `content/**/*.cs` file of every enabled mod (vanilla `ModInfo.LoadMods`, local and Workshop), in mod list order. Hot Cargo's own content is `mod/content/` and takes the same path, so every test runs the path that other mods use. A player writes content as a small Cosmoteer mod: a `mod.rules` header (it can also add rules, for example sprites) and a `content` folder. No other folder is read. Reason: in co-op every machine needs the same content, and the vanilla mod list syncs mods with the host (`ModsSyncDialog`).
2653. **Compile and content rules.** Hot Cargo compiles each mod's content into one assembly with Roslyn (`Microsoft.CodeAnalysis.CSharp`). It compiles against `HotCargo.dll`, the game assemblies that its API names, the generated game IDs (2615), the content of the mods that this mod depends on (2655), and the system assemblies. Then a check walks every operation of the content (Roslyn `IOperation`) with a default deny:
  - Allowed: the `HotCargo.Content` API, reads of tunables fields, the content's own types, and a list of system types: numbers, `bool`, `string` without formatting, `Math`, `MathF`, ranges, `List`, arrays, `Dictionary`, `Linq`, tuples, delegates, and the exception types.
  - Refused: writes to tunables, `dynamic`, unsafe code, pointers, reflection (`typeof`, `GetType`), `GetHashCode`, `ToString`, `string.Format`, plain string interpolation, string concatenation with a number (2618), the clock, `System.Random`, files, network, threads, tasks, the environment, and every game type.
  - A tunables selector (2616) is an expression lambda. It holds only tunables reads, constants, arithmetic, comparisons, conditionals and `Math` calls. It has no loop and calls no method of the content, so code that runs in the sim tick always ends.
  `Define()` runs once at load, on every machine, with the same code and the same input. Limit: these rules make content deterministic and keep it away from the game. They are not a sandbox. A `Define()` that runs longer than 5 seconds stops the load with an error. A Workshop content mod is code from its author.
2654. **Build tool and SDK.** `tools/content-check` (a .NET console tool) runs the same compile, content rules and content checks (2660 to 2666) on a content folder. It compiles against `HotCargo.dll`, the game assemblies and a saved copy of the game IDs. CI runs it on `mod/content` in the `build` job, so a content error fails a PR before any game test runs. The mod ships `hot_cargo/content-sdk/`: the `HotCargo.dll` reference with its XML docs, `GameIds.g.cs` of the installed game, a template `Content.csproj` and the tool. A modder gets IntelliSense and the same checks before they start the game.
2655. **IDs, dependencies and replacement.** A content ID is `<mod ID>/<id>`; saves and telemetry always store the full ID. A mod that names the content of another mod declares it (`[assembly: ContentDependsOn("yarden_zamir.hot_cargo")]`). The loader compiles mods in dependency order and gives each compile the content assemblies of its dependencies. A missing dependency or a cycle is a load error. A mod can turn off or replace an entry of another mod by its handle (`Replace(HotCargoContent.RumouredStash.Stash, …)`, `Disable(…)`). Two mods that replace the same entry are a load error that names both.
2656. **API version.** `HotCargo.Content` has a version (`ContentApi.Version`, major and minor). A mod states the version that it was written for (`[assembly: ContentApi(1, 0)]`). The loader refuses a mod with another major version, with a message that names both versions. A removal or a rename in the API raises the major version. A member to remove first lives one minor version with `[Obsolete]`.
2657. **Co-op content hash.** The content hash is a hash of each mod's ID and content files, in load order, with the API version. A postfix on the vanilla rules hash (`Rules.RulesHash`) mixes it in. So the vanilla join check refuses a client whose content differs (`DataIncompatible`) before the game starts, and the game list shows the game as incompatible.
2658. **Errors and reload.** A compile error, a refused operation or a content check error names the mod, the file and the line. It shows in the log and the error overlay, and the content of that mod turns off; other mods load. Hot Cargo's own content must load: an error in it stops the mod like a broken rules file. The compile cache keys on the content files, the game IDs, the dependency hashes, the API version and the compiler version, and the checks run again on a cache hit. In single player, the debug command `content_reload` compiles all content again. New offers, pages and beats use the new content, and missions in progress fail with a log line.
2659. **Guide.** `docs/content-guide.md` shows how to write a content mod: the folder, the SDK, a template story with a mission, a page and a chain, the checks, how to test with the generic test commands (2668), and how to publish. CI compiles the template and runs it in the headless sim.

### Checks

2660. **Levels.** The compiler checks types and every reference between handles. The content checks run on the content set without game state. The load checks run in the game on the bound objects: the existing `EventLibrary` and `ChainLibrary` validation, and placement (2664). An error turns off that mod's content (2658). A warning shows in the log and the overlay. An `[Allow(Check.X, "reason")]` attribute on a handle silences one warning for that handle; the reason is required. Until the last migration batch (2697), warnings and the coverage gate (2665) do not fail CI.
2661. **Errors.** A handle that is defined twice or never. A step that names a spawn that its mission does not spawn before the step. A token outside its context (2618). A page outcome that leads nowhere, or a chain page outcome without a result or a next page. A chain that `ChainModel.Validate` refuses, or a chain cycle with no wait (2628). A hidden step that no outcome starts. A trigger share outside 0 to 1, a constant chance outside 0 to 1, a negative weight, all weights 0. A mission effect that gives money, fame or reputation directly (2627). A flag that content reads and no content sets. An unmarked gamble (2622). A slot that no content fills (2613). A page with no free choice (2621). An effect, role or place where its type does not fit.
2662. **Warnings.** A flag that content sets and never reads. A page, spawn or place that nothing uses. A title longer than 40 characters, an objective line longer than 70, a page text longer than 600; a token counts at its longest value. A text that uses a word of the banned list instead of the shared terms (CLAUDE.md, Text). A board mission whose pay at the default tunables lies outside 0.25 to 4 times a standard mission (`BALANCE.md`). A step that needs a hostile spawn live while its anchor lies farther than the stasis range (2,500) from the players.
2663. **Clear deals.** A choice whose cost is not on its button, or whose sure effects cost more than the button says, is an error (pillar 2206). The check reads the cost fields and the sure effects, not the text.
2664. **Placement.** The game test `content-check` resolves every place and board offer on 20 seeds of each sector archetype and of the smallest system. It reports how often each offer drops. An offer that drops on more than half of the seeds of a sector type where it can appear is an error (requirements 105, 175, 229).
2665. **Coverage.** A generated smoke test (`content-smoke`) opens every page, applies every outcome, and runs every mission and beat with `ms_step` to its end. Hand-written tests cover behavior. `tools/content-check --coverage` lists content that no test reaches.
2666. **Pure checks.** The graph and text checks are pure functions in `Content/ContentCheckModel.cs` with unit tests (`tests/TIERS.md`), so they run in the unit test project without the game.

### Tests

2667. **Content check test.** The game test `content-check` loads every enabled content folder in the headless sim, runs the load checks and the placement check (2664), and fails on any error in Hot Cargo content.
2668. **Generic test commands.** These work on any content: `ms_force <id>` (offer and accept a mission here), `ms_step` (finish the active step the way a player would: move the fleet, fill the clock, give the item, kill the spawn), `ms_fail`, `ms_when <row> [hit|miss|outcome n]` (fire a trigger row with a fixed roll), `ms_order <n>`, `ms_leave`, `beat_force <id>`, `page_open <id>`, `content_reload`. Fields: `ms_step`, `ms_state`, `ms_result`, `ms_clock`, `ms_spawned <spawn>`, `ms_markers`, `content_errors`, `content_warnings`. They replace the per-mission commands that a batch migrates. A mission test is a script of these commands; a co-op step uses them with `mp`.
2669. **Same behavior, checked.** Each migration batch records a trace of each migrated mission before and after the move. The trace has the active step, the step state, markers, spawns and pay, every 5 sim seconds, from the same seed and script (`ms_trace on`). The old objectives write the same line format through a temporary shim that the batch deletes. The batch PR shows that the traces match, or lists each difference with its reason.

### Vanilla missions

2670. **Vanilla missions stay vanilla.** Bounty, Fleet Bounty, Pirate Hunt, Faction Hunt, Explore, the asteroid field clears, Station Rescue, Station Contact, the base destructions, Visit System, Ambush and Resource Delivery stay vanilla rules and code with the mod's patches (pay factors, contract terms, scaling, goods delivery). Reason: they work, vanilla maintains them, and a copy adds risk without a new behavior. Content can turn a vanilla mission off (`Vanilla.Disable(Game.Missions.Bounty)` sets its spawner chance to 0) and offer its own version. Revisit when the mod changes how one of them plays.

### Runtime, saves and telemetry

2671. **Markers belong to the mission.** Every marker, ring and point of interest that a step, place or role makes is in the mission's step state. The runtime removes all of them when the mission completes, fails or leaves the log, at once or at the next arrival in that system (requirement 2250). So no ring leaks.
2672. **Saves.** The vanilla mission save holds the step objectives. A step objective saves the full content ID, a hash of the mission's definition, the step path and its state: clocks, roll counts, the hull references of spawned ships, markers, held items, values, pinned places. It never saves the definition. On load the runtime finds the definition by ID. A mission whose ID no longer exists, or whose definition hash differs, loads as failed with a log line. Beta rule: saves of older builds may break (CLAUDE.md, Agents).
2673. **Co-op and stasis.** Steps, triggers, roles and orders run in the sim tick. Positions use `DetWorldCenter`. Rolls use the streams of 2635. Each condition states its stasis rule: `Near`, `Arrived` and `Outside` read a ship in stasis at its stasis position; part conditions (`Stay` with `needs`, an item part) wait until the ship is live; an escort in stasis can be lost but is not raided (requirement 1883).
2674. **Telemetry.** Mission events name the full content ID. New events: `content.loaded` (mods, files, compile milliseconds, cache hit, warnings, errors), `mission.step` (mission, step path, shortcut type, why: start, complete, fail, settle), `mission.trigger` (mission, row, roll, chance, outcome index), `mission.order` (mission, order, player). Trigger and order outcomes write run log lines like page outcomes (requirement 731).
2675. **Queries for other areas.** Code that asks about a mission asks the step runtime, not a class: `MissionQuery.Kind(m)` (the offer list kind: shady, chain, normal), `MissionQuery.TargetLost(m)` (a failed `Deliver`, a `Defeat` victim or a `HandOver`), `MissionQuery.Cargo(m)` (items to take back), `MissionQuery.Escorts(sim)` (ships with an escort role), `MissionQuery.Systems(m)` (the systems that a mission still needs, for the past-sector rule of 2677, with the Core hook `Run.Hooks.SectorOf`). This replaces the type checks in `Ux/MissionSelect.cs`, `Chains/ChainRunner.cs`, `Telemetry/*`, `Contracts/AcceptPatch.cs` and the autotests.

### Migration

2697. **Batches.** One PR per batch, in this order. Each batch moves its content, deletes the C# and rules that it replaces, makes the specs and docs that describe them true, and keeps every game test and co-op step green:
  1. *Vertical slice*: Roslyn in the game process, the compile and the content rules, game IDs, the model, the checks, the binding of a board mission, the step objective with `Reach`, `Defeat` and `CollectPay`, rolls, the content hash in the rules hash, `tools/content-check`, `content.loaded` telemetry, the generic test commands, and the Rumoured Stash end to end with a save and load test and a co-op step.
  2. *Placement*: the placement check (2664). A board mission gets its own stream (2626) in the batch that moves it to content. Reason: the content stream is seeded by the mission ID, so an earlier switch of the rules groups would not make the traces of 2669 match; a trace compares offers that `ms_offer` places at the same spot.
  3. *Pages, chains and spawns*: the slot registry (2613), `content_reload` (2658), and the shipped SDK tool (2654). A converter writes the content of `events.rules`, `pages.rules`, `chains.rules`, `spawns.rules`, `hulks.rules` and `sysgen_events.rules` as story files; the batch deletes the converter. Missions that are still rules are named through `Legacy.Mission("...")` until their batch. Every event and chain test stays green without changes.
  4. *Shady trap and presence*: the shady trap, Survey, Find the Lair, Hold the Pass, Sundive.
  5. *Delivery and roles*: Convoy Duty, the chain escort, the Blind Courier, both tows, Salvage Rights.
  6. *Holds, waves and orders*: Drone Siege, Claim Jumpers, Listening Post, Close the Pass, Mining Escort.
  7. *Items and capture*: the hand-overs (courier, contacts, goods, ship delivery), Prototype Retrieval, Repossession.
  8. *Board and event missions*: Joint Strike, Discreet Bounty, Rivals, Siege, Event Bounty, Rescue Tow, Off the Books, Courier Job.
  9. *Chain stages and slot missions*: the chain stage missions, the debt collection job, the Buyer.
  10. *Beats*: Mayday, the relic, the station attack, Pay It Forward, the callbacks.
  11. *Cleanup*: `Legacy`, the metatype and sysgen rules, the `MechanicsArea` chances, the per-mission test commands, `tools/missions-inventory.py` (replaced by `tools/content-check --list`). From this batch on, warnings and the coverage gate fail CI.
2698. **Behavior changes.** The migration keeps behavior, except for these fixes. Each batch PR names the fixes that it makes:
  - Every escort role completes and draws its ambush only while guarded. This is Lead's rule today; Escort today arrives and draws the ambush alone.
  - Rings never leak (2671), and every step has one integrity hash (2630).
  - A route of length 0 does not divide by zero.
  - Board offers draw from their own stream (2626), so systems generate differently from today.
  - Sundive gets its contract terms when its category allows them, or its terms go away.
2699. **Done.** The migration is done when these hold: no `HotCargo*` objective class except the step objective exists; no mission rules file exists; no per-mission test command exists; and every mission, page, chain and beat is content.

### Open questions for the user

- **Q1. Gambles.** About 19 page choices today have weighted outcomes that differ (2622). Do they stay as marked gambles, or does each become a clear deal?
- **Q2. Mod tunables.** A mod reads only Hot Cargo's tunables (2616). Should a mod declare its own numbers, which then show in the settings window under the mod's name?
- **Q3. New building blocks from mods.** A mod composes the existing blocks only (2653). Should advanced mods ship a DLL with new steps, roles or effects later?
