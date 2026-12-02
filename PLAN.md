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
- [x] Review of 4b and 5 (parent, before batch 6), one commit each where possible:
  - [x] C1 arrival only while guarded (Escort, Lead); C7 LimitToBatch on vanilla defeats; C8 Stay waves at the current point
  - [x] C3 Hold the Pass: the vanilla defeat area is the resolved pass place; test it
  - [x] C2 an expired rule on step definitions before a run exists (dead courier, hulk, station removes the offer)
  - [x] C6 failed spawns: report and continue, count only this call's ships; a step that reads an empty spawn fails loudly
  - [x] C4 StepRun.End(why) from every end path; StepRun.Markers in IMissionMarkers; the alone ring never leaks
  - [x] D2 RoleRun with its own state; virtuals replace the step-kind switches; no MeetRun look-ahead
  - [x] D1 trigger layer (OnStart, Every, AtShare) in RunTrack after Tick; escort ambush and courier raid are content
  - [x] D3 helpers that content uses move to Content/Escorts (namespace HotCargo.Content.Escorts; `Roles` is the factory class); EscapeRun counts items through FleetHold
  - [x] D5 token subject check; no silent token fallbacks; one place for token keys
  - [x] D4 spec 77 2630 to 2632 and 2639 rewritten in place (step kinds with typed options); status line
  - [x] Simplicity (with D1, D2): Route.From on the base; typed route danger; one tunables read in DeliverRun; StayRun.Fired goes to the trigger layer
  - [x] Simplicity: one pattern for state lines (the track hashes its rendered lines; no Shown counters)
  - [x] C5 the waiting changes are in the PR body (Waiting for the user)
  - [x] D6 Sundive API used or deleted in batch 7: used (Stay.Gives, Escape, HandOver)
  - [x] D7 not cheap: a stage names only a LegacyMission; the chain escort is the first item of batch 9
- [x] 6 Holds, waves, orders (WIP parked: scratch patch and git stash "batch 6 wip"): Drone Siege, Claim Jumpers, Listening Post, Close the Pass, Mining Escort
  - [x] Drone Siege: Stay with ToHull, LeaveEarly, Every with a first time, Spawns.Wave with the hold-out formula and Wants (wave focus); a lost ship place fails a Stay
  - [x] Close the Pass: Reach with Measure and Deadline, Steps.Intercept (convoy run with the schedule pace, guards, exit ring), wave NearTier and WaveAi.Runner; WaveSpawns in its own file
  - [x] Claim Jumpers and Mining Escort: one Steps.Mine (MineGuard.Near, MineGuard.Escort, Clear, LeaveEarly) instead of a Miner role, Spawns.Field, Spawns.Miner, EscortRole.Collects, tokens Ore, Mined, Goal; the hc_guard_* commands work through the content track
  - [x] Listening Post (orders, 2637), then delete HoldOutObjective: Spawns.Base, SameFaction, Wave From, Steps orders (Confirm, Boost) through HotCargoStepOrder, Deliver Within, Stay Holds, Roles.Follow
- [ ] 7 Items and capture: hand-overs, Prototype Retrieval, Repossession
  - [x] Sundive: Steps.HandOver runs the hand-over runtime as a step tree node (one runtime for content and rules missions until batch 9)
  - [x] Repossession: Steps.Take, Steps.HandOverShip
  - [x] Prototype Retrieval
  - [ ] The other hand-overs (courier, contacts, goods) move with their missions (batches 8, 9); then HandOverObjective becomes a step runtime (2699)
- [x] 8 Board and event missions: Joint Strike, Rivals, Siege, Event Bounty, Rescue Tow, Off the Books, Courier Job
  - [x] Joint Strike: ShipAi.Origin; the sysgen and the hc_generate commands are gone
  - [x] Offers.FromOutcome (page effect Mission), ShipPick.FleetTier, Defeat sumValue; Rival Crew (two missions), Bounty Hunters, Freighter Under Fire
  - [x] Tow Job (Roles.DeadDrive, Existing with AwayFrom); outcome missions spawn through SpawnOffer
  - [x] Off the Books (Steps.HandOver(contact, page))
  - [x] Rescue Tow: mission slots (Core/Slots.cs, Offers.Slot); TowObjective is gone
  - [x] Courier Job (Offers.StationVisit, Core.ContentOffers, a hand-over Area)
- [x] 9 Chain stage missions, debt collection, the Buyer
  - [x] The 10 chain stage missions are content (Offers.Stage, mod/content/Chains/StageMissions.cs); EscortObjective, AmbushFile and chains/missions.rules are gone
  - [x] Debt collection (Slots.Debt.Collect, Offers.BoardSlot, Defeat Surrender)
  - [x] The Buyer (Slots.Journey.Buyer: the log mission is content; the station stays in journey/buyer.rules)
- [x] World shift tests. Removing the Sunside Ore rules group (709f2296) changed the draws of system generation; board offers add ships. Fixed: ai-flee, shipai-basic, worlds-current, content-stash, content-shady, content-pass, events-callbacks (and the bunks bug), events-goods, mechanics-listening-follow, missions-lead, ai-counterkite, tunablesmenu-live, worlds-fit, coop-core, coop-economy. Set aside: breach-hulk (the breach editor reports no door access at the new hulk; a breach area bug). ai-flee-station fails on the PC only (#336 history)
- [ ] 10 Beats: Mayday, relic, station attack, Pay It Forward, callbacks
  - [x] Sunside Ore is content (Spawns.Doodads, Offers.Board notIn); sysgen_mechanics.rules, the MechanicsArea chance patch and the TestWorld group patch are gone
  - [x] Page and spawn slots (PageSlot, SpawnSlot) for the string links from C# to content; events/spawns.rules is content (EventSpawns), Legacy is gone
  - Set aside: Mayday (needs a pay station and faction that C# picks, and a victim of that faction); the Beat trigger API (2650) is not built
- [x] 11 Cleanup
  - [x] Legacy, metatype and sysgen rules (left: HotCargoMayday with Mayday, HotCargoChain as the stage category), MechanicsArea chances
  - [x] content_list replaces missions-inventory; tools/balance/missions.py reads it; the balance model counts hc_c_* offers
  - [x] content warnings fail content-check (seven long lines fixed); unused mission commands gone
  - Set aside: the hand-over step runtime (2699), the coverage gate (2665), the Mayday commands (with Mayday)
- [ ] PC full suite green; delete PLAN.md
