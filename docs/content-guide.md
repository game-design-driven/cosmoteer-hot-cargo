# Writing mission content

Hot Cargo missions are content: C# files that use only the typed building blocks of `HotCargo.Content` (spec 77). They compile into `HotCargo.dll` with the mod (`dotnet build`), and the game checks them at start. This guide shows what is built today. Spec 77 lists what comes later.

## Where content lives

- Hot Cargo's own content: `mod/content/` in this repo.
- Content of another mod: not a goal now (requirement 2652 of spec 77).

## A story

A story is a `sealed class` that derives from `Story`. Its fields are handles: a mission, its spawns, steps and rolls. `Define()` gives each handle its content with `Is(...)`. The ID of a handle is the story and the field name in snake case; `[Id("...")]` pins another one. The compiler checks every reference between handles.

Examples: `mod/content/RumouredStash.cs`, the Rumoured Stash (spec 970 to 976), `mod/content/DiscreetBounty.cs`, the Discreet Bounty with its trap (spec 38 to 40), and the missions in `mod/content/Missions/`.

- `Spawns.Ships(...)`, `Spawns.Marker(...)` and `Spawns.Group()` place ships, a marker or a group; `Children` place from their parent. A marker has a `MarkerVisibility` (`Shown`, `FogOnly`, `Undiscovered`, `Hidden`, `Unknown`). `Spawns.Existing(tag)` names an object that the world already has (a pass ring, a lair station). `Spawns.Base()`, `Spawns.Doodads(...)`, `Spawns.Wave(...)`, `Spawns.Field(...)` and `Spawns.Miner(...)` place a hostile base, world doodads, a raider wave, an asteroid field and a miner.
- A distance says what it measures, so the system scale (spec 105) applies: `Dist.System(19000)` from the center, `Dist.Gap(4000)` between objects, `Dist.SunGap(6000)` from a sun, a plain number for a hull clearance. `AwayFrom` takes a game tag or another content spawn.
- The steps: `Steps.Reach`, `Steps.Defeat`, `Steps.Stay`, `Steps.Meet`, `Steps.Defend` (keep a ship alive until every attacker is dead), `Steps.Deliver` (a ship with a role), `Steps.Protect`, `Steps.Escape`, `Steps.Bring` (vanilla resource delivery), `Steps.Mine`, `Steps.HandOver` (an item or a ship to a contact, in its comms), `Steps.Take` (capture a ship intact), `Steps.Recover` (an item from a part of a ship), `Steps.Intercept` (stop a convoy at a pass), and `Steps.CollectPay` or `Steps.CollectPayAt(contact)` last. A `Stay` holds a clock for each object of its place; `.Every(seconds, ...)` runs effects at each multiple of that clock (waves). `Steps.All([a], [b, c])` runs branches at the same time. `Outcomes.Then(step)` starts a step after the step whose outcome it is; that step is not in the step list. `.OnEnd(...)` runs effects when a step ends.
- A `Defeat` of a ship spawn of the offer is the vanilla bounty objective: the game writes its line, danger and target area. Give it no `Line`.
- A `Roll` has a `Chance` (`Fixed`, `Grows` with time, `ByHeat`), weighted `Hit` outcomes and `Miss` outcomes. Each outcome has a text and effects from `Outcomes`.
- `Offers.Board(Board.Stations, Station.Trade, chance, sector)` puts the offer on a station's board under a vanilla category; `sector` limits it to sector types with a spawn flag. `Faction = Faction.OfferStation` makes the offering station's owner the client.
- `Offers.FromOutcome(Board.Encounter)` makes a mission that a page outcome starts (`Mission = mission` on the outcome). It goes into the log at once. Its own spawns place from the fleet: `Anchor = Anchor.Fleet`.
- A mission's `Pay` shows on the offer and pays at `Steps.CollectPay`. `Risk` names the roll that the mission list shows as the offer's risk.
- Numbers that a designer tunes are tunables selectors: `t => t.Stash.OfferChance`.
- Game data comes from the factories of the class `Game` (`Game.Doodad("cosmoteer.poi_target_area")`, `Game.Tag("sun")`). The game checks each ID against the rules that it loaded, so a wrong ID is a load error.
- Text is `$"... {Token.MissionSystem} ..."`: only tokens go into the holes.

## What the checks refuse

- Code outside the content API: no `System.Random`, clock, files, threads, reflection, game types, plain string formatting (requirement 2653). `tools/determinism-lint.py` checks part of this.
- A handle with no definition or two, a step that reads a spawn that its mission does not spawn before it, a step in the step list that an outcome also starts, `End(Success)` in a mission with a vanilla defeat, a game ID that is not in the loaded rules, a spawn that the binding refuses, a `Defeat` of a marker, `Steps.CollectPay` anywhere but last, a chance outside 0 to 1 (requirement 2661).
- Long titles, lines and texts are warnings (requirement 2662). A warning fails the game test `content-check` too (requirement 2697 item 11).
- A content mission without its icon, the text sprite `hc_mission_<metatype>` in `mod/ux/actions.rules`, or such a sprite without its mission (spec 805).

## Check and test

1. In an editor: open `src/HotCargo/HotCargo.csproj`. Content is part of the build, so you get IntelliSense and compiler errors.
2. In this repo: the game test `content-check` (`scripts/autotest-sim.sh content-check`) runs every check, the game IDs and the binding in the headless game, and checks the bad stories of `tests/content`.
3. In the game: a content error shows in the log and the error overlay with the file and the line, and that mod's content turns off.
4. The game test `content-smoke` runs every content mission to its end and applies every outcome of every page, from the content that the game loaded (requirement 2665). A mission starts the way a player gets it (a chain stage mission through its chain), and a page opens on the carrier that its trigger gives. New content needs no change to it. A failed step of it names the mission or page. A log line `AUTOTEST CONTENT SMOKE not covered` says what it cannot run and why.
5. `tools/content-coverage.py <logs>` lists the missions, steps, pages and outcomes that no game test reached, from the logs of one suite run (for example `python3 tools/content-coverage.py ../.state/logs/<worktree>/`). It needs the log of `content-smoke` or `content-check`.
6. Game tests drive any mission with the generic commands: `ms_offer <id>`, `ms_accept <id>`, `ms_force <id>`, `ms_step`, `ms_defeat <spawn>`, `ms_collect`, `ms_when hit|miss [outcome]`, `ms_age <minutes>`, `ms_goto`, `ms_spawn_goto <spawn>`, `ms_ship_goto <spawn> [distance]`, `ms_ship_kill`, `ms_drop <field> <n>`, `ms_raiders_kill`, `ms_mark [measure]`, `ms_use <id>`, `ms_always on`, `tune <Section.Field> <value>`, and the fields `ms_active`, `ms_state`, `ms_step`, `ms_paid`, `ms_spawned`, `ms_loaded`, `ms_chance`, `ms_risk`, `ms_focus`, `ms_m_<measure>`, `ms_gain_<measure>`, `ms_offers_<id>`, `ms_active_<id>`, `ms_objects_<tag>`. Spec 77 requirement 2668 lists them all. A test never needs a command for one mission: when no measure gives a value, add one to the step runtime that owns it. See `tests/autotest/content-stash.txt`, `content-shady.txt`, `content-survey.txt` and `content-pass.txt`.
