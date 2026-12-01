# Plan: content bulk, batches 4b to 11 (spec 77, requirement 2697)

Branch `feat/content-bulk`. One PR. One or more commits per batch. Each commit builds and keeps the game tests of what it touched green.

## Design decisions

- Rich mechanics are typed step blocks in `src/HotCargo/Content/Steps/`. Content configures them with a public record (`Api/Steps.cs`); the runtime is an internal class with a typed saved state (`StepRun`), kept on its track (`ContentSteps.Run`). The old objective logic moves into the step block; the old class goes.
- Each step block declares its test hooks: `ms_step` finishes it, and its measures show as `ms_m_<name>` fields. So tests use generic commands only.
- Board offers get a mission category, a station kind, a faction rule (`Faction.OfferStation`) and a sector gate (spawn flag). Offers keep the tunable chance through `Offers.Board(..., chance: t => ...)`.
- Pay gets `StandardReputation`. Steps get `TimeLimit` (vanilla TimeLimit around the track).
- Spawns get the vanilla fields that the moved missions use (sibling gap, near nebulas, doodad count).
- Shared mechanics become one block when two missions share them (for example `Steps.Stay` for Survey, Hold the Pass and the Sundive dive; one guard rule for every escort role).

## Steps

- [x] 4b Presence: Survey, Find the Lair, Hold the Pass (+ the framework above). Sundive moves with the hand-over block (batch 7).
- [x] 5 Delivery and roles: Convoy Duty, Blind Courier, Salvage Rights (Deliver with Escort, Lead, Towed). The chain escort moves with the chain stages (batch 9); the event tow with batch 8.
- [ ] 6 Holds, waves, orders: Drone Siege, Claim Jumpers, Listening Post, Close the Pass, Mining Escort
- [ ] 7 Items and capture: hand-overs, Prototype Retrieval, Repossession
- [ ] 8 Board and event missions: Joint Strike, Rivals, Siege, Event Bounty, Rescue Tow, Off the Books, Courier Job
- [ ] 9 Chain stage missions, debt collection, the Buyer
- [ ] 10 Beats: Mayday, relic, station attack, Pay It Forward, callbacks
- [ ] 11 Cleanup: Legacy, metatype and sysgen rules, MechanicsArea chances, per-mission commands, missions-inventory
- [ ] PC full suite green; delete PLAN.md
