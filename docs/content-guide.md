# Writing mission content

Hot Cargo missions are content: C# files that use only the typed building blocks of `HotCargo.Content` (spec 77). The game compiles them at start. This guide shows what is built today. Spec 77 lists what comes later.

## Where content lives

- Hot Cargo's own content: `mod/content/` in this repo.
- Content of another mod: a Cosmoteer mod with a `mod.rules` header and a `content` folder. Hot Cargo reads the `content` folder of every enabled mod (requirement 2652).
- Every content assembly states the API version: `[assembly: HotCargo.Content.ContentApi(1, 0)]`.

## A story

A story is a `sealed class` that derives from `Story`. Its fields are handles: a mission, its spawns, steps and rolls. `Define()` gives each handle its content with `Is(...)`. The ID of a handle is the story and the field name in snake case; `[Id("...")]` pins another one. The compiler checks every reference between handles.

Example: `mod/content/RumouredStash.cs`, the Rumoured Stash (spec 970 to 976).

- `Spawns.Marker(...)` places a marker; `Legacy.Spawn(...)` names a rules spawner that is not content yet.
- `Steps.Reach`, `Steps.Defeat` and `Steps.CollectPay` are the steps. `.Hidden()` steps wait until an outcome starts them.
- A `Roll` has a `Chance` (`Fixed` or `Grows`), weighted `Hit` outcomes and `Miss` outcomes. Each outcome has a text and effects from `Outcomes`.
- Numbers that a designer tunes are tunables selectors: `t => t.Stash.OfferChance`.
- Game data comes from the generated class `Game` (`Game.Doodads.PoiTargetArea`, `Game.Tags.Sun`), so a wrong ID does not compile.
- Text is `$"... {Token.MissionSystem} ..."`: only tokens go into the holes.

## What the checks refuse

- Code outside the content API: no `System.Random`, clock, files, threads, reflection, game types, plain string formatting (requirement 2653).
- A handle with no definition or two, a step that reads a spawn that its mission does not spawn before it, a hidden step that no outcome starts, `Steps.CollectPay` anywhere but last, a chance outside 0 to 1 (requirement 2661).
- Long titles, lines and texts are warnings (requirement 2662).

## Check and test

1. In an editor: copy `content-sdk/` from the installed mod next to your content folder, set `GameBin`, and open `Content.csproj`. You get IntelliSense and compiler errors.
2. In this repo: `scripts/test-content-check.sh` compiles `mod/content` with the game's compiler and runs every check, without the game.
3. In the game: a content error shows in the log and the error overlay with the file and the line, and that mod's content turns off.
4. Game tests drive any mission with the generic commands: `ms_offer <id>`, `ms_accept <id>`, `ms_force <id>`, `ms_step`, `ms_when hit|miss [outcome]`, `ms_age <minutes>`, `tune <Section.Field> <value>`, and the fields `ms_active`, `ms_state`, `ms_step`, `ms_paid`, `ms_spawned`, `ms_chance`. See `tests/autotest/content-stash.txt`.
