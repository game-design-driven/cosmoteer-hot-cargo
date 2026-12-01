# Tunables in a running game

The settings menu (Esc, "Hot Cargo settings", spec requirements 500 to 506, `spec/29-settings-menu.md`), a change of `tunables.rules` and `scripts/tune.sh` (spec 850 to 854, skill `hot-cargo-tune`) change any tunable while a run is active. This file says when each change takes effect. The in-game tags come from `src/HotCargo/TunablesMenu/TunableTiming.cs`. Keep the two in step.

Every change replaces the tunables of the run at once (single player) or at the same sim tick on every machine (multiplayer, host only: the host's window, the host's file or `tune.sh` on the host's PC). "Applies" says when the game reads the new value.

| Applies | Meaning |
|---|---|
| Now | Within a second. The code reads the value at each use. |
| Next time it shows | The next time the thing opens or shows. One that is open keeps the old value. |
| Next spawned ships | Ships that spawn after the change. Ships in space keep their values. |
| Next mission offers | Offers and contract terms made after the change. An offer keeps its terms, so the price that the offer showed is the price that the players pay. |
| Next new system | The next system that the players enter for the first time. Rolls for systems already visited stay. |
| New runs only | Read once at the start of a run. |

Fields not listed in the "Not now" column apply Now.

| Section | Not now | Notes |
|---|---|---|
| Heat | (none) | The `HeatBuy*` values (spec 2230) apply to the next paid heat cut and the next choice text. `HeatCarryOverFraction` is read at each switch without a jump. `Stages`: new thresholds re-baseline the started stages (spec 503). A stage below the current heat spawns nothing; a stage above it waits for heat. |
| Tech | `StartingTechUnits`, `StartingResearch`: new runs only | The tech value fields apply to the next price query. An open event page keeps the tech value of its opening. |
| Journey | `RunSectorCount`, `FinalSectorTier`: new runs only | They make the run map (spec 2550 to 2552), which is made once per run; in co-op the galaxy uses the defaults (spec 2414). `RewardScale` applies to payouts at once, but contract fees keep the scale of their offer. |
| Hunters | `Stages` (all fields), `SpawnDistanceMin`, `SpawnDistanceMax`, `WaveArcDegrees`, `ShipFactions`, `ShipTags`, `ShipNamePrefix`, `MaxLiveHunters`, `MinFuel`, `RouteTierFloor`: next spawned ships | The waiting groups of a stage that started take the new count and tier at once and keep their arrival times (spec 854). `StrikeWaveIntervalSeconds` and `VaultTargetFactor` apply now. |
| Missions | `ShadyOfferChance`: next new system. `ShadyRewardFactor`, `ShadyTrapSurvivalReward`, `EscortHeatChange`, `EscortRouteShare`: next mission offers | The rewards and the route are part of the offer. The trap chances roll on arrival, so they apply now, also to accepted offers. The convoy ambush tunables, the escort meeting tunables (`EscortMeetGap`, `EscortCommsMargin`, `EscortMeetRange`, `EscortHailGap`, `EscortRehailSeconds`, `EscortMarkerRadius`) and the escort guard tunables (`EscortGuardRadius`, `EscortPaceGap`, `EscortRaid*`, `EscortLostSeconds`, `EscortLostWarnSeconds`) apply now. An escort's own `LostSeconds` in its rules applies to the next offers. The Blind Courier's `LeadFollow*` and `LeadAmbush*` apply now, `LeadEncounter*`, `LeadDestinationClear` and `LeadNebulaGridStep` to the next offers; `LeadSpawnDistanceMin`/`Max` apply to the next offers. |
| Mechanics | `<Mission>Chance`: next new system. `Siege`/`Scan`/`ClaimJumpers` ship counts, tiers and tags, `IntensiveExtraShips`, `IntensiveExtraTier`: next spawned ships | The chances go into the spawner rules before a system generates. Mission clocks, radii, `Siege`/`Scan`/`ClaimJumpers` `TargetFocus`, `ClaimJumpers` `WaveShares`, `ScanRange`, `DeliveryRadius` and `SurveyScanSeconds` apply now, also to missions in progress. `MiningEscort`: `SpawnDistanceMin`/`Max`, `FieldRadius` (the ore pick) and `HostileRadius` apply to the next offers, `OreGoal` to miners that are not live yet, the rest now. `ClaimJumpers`: `EdgeGap` applies to the next offers, `SpawnDistanceMin`/`Max` to the next wave, `OreGoal` to barges that are not live yet. Known limit: a mission HUD line can show an old range until its own counter changes. |
| Tactics | (none) | Every AI check reads the values. A deadline that a ship set (fall back, call and regroup cooldowns, assist time) keeps its length. A running call keeps its length: `CallSeconds`, `CallInterceptSeconds` and `CallInterceptParts` apply at the next call start (spec 1300). A fall back picks its repair plan at its start: `FallBackResupplyEnabled`, `FallBackCrewFraction` and `FallBackPoolRange` apply at the next fall back start (spec 1305). Personalities, trait weights, `PersonalitiesOff` and the `Profile` score ends apply at the next AI check (spec 361-363); a ship measures its build again within `ProfileRefreshSeconds`. The weak-side numbers (`VulnerableParts`, `WeakSideCover`, `ArmorCoverWeight`, `WeaponSideWeight`) apply at that measure (spec 1030-1031); `WeakSideEnabled` applies now. A kite answer keeps its kind until it ends; the counter kiting numbers apply at the next AI check (spec 1900-1906). `ReportJumps` applies at the next system entry; the other learning numbers at the next AI check (spec 1920-1926). |
| Events | `ArrivalDelaySeconds`: next new system. `RelicEnabled`, `RelicMinSector`: new runs only. `PauseOnEvent`, `CallbackJoin*`: next time it shows (a waiting callback page keeps its join price) | `MoneyScale` applies at once, also to an open event page. The chances are read at the roll: the arrival roll comes `ArrivalDelaySeconds` after the entry, the station and courier rolls at the first station that the fleet comes near in a system visit. A system that rolled keeps its result. |
| Contracts | `FeeChance`, `FeeMin`, `FeeMax`, `PaidBonusFactor`, `MoneyRoundTo`, `RivalPairChance`, `InformantShare`, `InformantChanceMin`, `InformantChanceMax`, `InformantDelayMin`, `InformantDelayMax`, `ExcludedCategories`, `Metatypes`: next mission offers | The terms of an offer are saved within a second of its first scan (spec 100). Fixed in this change: `RivalsEnabled` off now also stops the rival groups that offers got before the switch. The trail, `InformantHeat` and `InformantShips` apply now. |
| Chains | `StationChance`, `MaxNewChainsPerSystem`, `LaterDelaySeconds`: next new system. `StoryLines`: next time it shows | `Enabled` and `PageTriggerDistance` apply now. |
| SharedChoice | (none) | `VoteTimeoutSeconds` applies to open votes at once: the timeout counts from the first vote. |
| Worlds | `PassWaveDistance`, `ClosePassRunSeconds`, `ClosePassRunFactorPerHullTier`: next spawned ships (the next convoy). `ArrivalLine`, `ArrivalLineDelaySeconds`: next new system. `SystemTypeWeights`: new runs only (in co-op the galaxy uses the defaults) | Before a run is active (the first system of a new career), sim code uses the defaults (spec 227). `CurrentSideShare` (0.25, at once): the share of the current's push and flow speed that goes across the flow toward the nearer side of the band, so drifting ships and items leave it; above 0.4, drift from the band center leaves at the side, below it at the far end; 0 turns it off. The band size is a rules value (`mod/worlds/sysgen_worlds.rules`, new systems). |
| Factions | (none) | The jump heat cuts are read at each jump. The roles, zone factors (`WatchHeatFactor` included), fence premium, price factors and refusal values apply at once, also to offers that exist (their money reward is computed when it shows and when it pays) and to an open comms window. |
| Debris | (none) | Every value applies at the next check. A piece keeps its age, so a shorter `DecaySeconds` can burn up old pieces at once. |
| Relays | `ChancePerSystem`, `MinSector`, `ClosedWeight`, `FeeWeight`, `PiratesWeight`: next new system (the neighbours roll on each arrival) | A mark keeps its kind. `ClosedSeconds`, the toll and the bribe values apply now, also to an open comms page. |
| Debt | `InterestSeconds`, `CollectorSeconds`: after the next interest step or collector (tagged "next use"; the next time is saved). `CollectorDistance`, `CollectorWaitSeconds`: next collector (next spawned ships) | `LoanStationChance` (the roll of a station is fixed, the chance is not), `LoanUnits` (next loan), `InterestRate`, the ratios, `PayStepShare`, `ReturnSeconds` and `ScoreDebtFactor` apply now. `MissionPayoffChance`, `RefinanceStationChance`, `RefinanceRateFactor` (next refinance) and `RefinanceReputationLoss` apply now. `CollectEnabled`: the next system without a job. `CollectRewardFactor`: next job offer. `HelpShips`, `HelpDistance`: next helpers (next spawned ships). `HelpChance`: systems that did not roll yet. The other help values apply now, also to helpers that wait for an answer. `OverdraftHailSeconds`: the next overdraft debt (its hail time is saved). `DebtHeatFactor` applies now. `OverdraftLimitTier1` applies now: to the next overdraft, the next build purchase and a hail that is due. |
| Stash | `OfferChance`: next new system | The found-first values, `EmptyWeight`, `AmbushWeight` and the tech loot apply now, also to accepted stashes. |
| Settle | `NewsDelaySeconds`: the next missions left behind | The reputation values, the late pay chance and share, the range and the rounding apply now, also to records that wait. |
| Ux | `RunIntro`: new runs only. `StageAlertSeconds`, `CommsStayOnMap`, `MissionSelect`, `PauseOnComms`, `PauseOnCommsMultiplayer`: next time it shows | All other switches apply on the next frame. `HudRefreshSeconds` applies at the next HUD refresh. `CommsMaxScreenShare` applies when an open comms window grows next; it never shrinks an open window. Known limit: in an open event window, the dialogue key numbers keep their state until the page changes. |
| Diplomacy | (none) | Chances and prices apply to the next choice and the open dialogue, the pay-off chances and `PayChanceCap` too. `BluffShare` and the pay-off slider ranges apply to the open dialogue (a draft value outside the new range snaps into it). `HandOverHeatDrop` applies to the next wave that leaves. `HunterSurrenderMoneyShare` applies to the next surrender. Hail and mercenary rolls happen once per ship, so a ship that rolled keeps its result; ships that did not roll yet use the new value. A running hire keeps its end time. The risk values (`Risk*`, spec 1520 to 1529) apply at the next AI check, hail or choice. |
| Onboarding | (none) | `VanillaTutorialDelaySeconds` counts run time, so a loaded run that is older than the delay does not hold vanilla tutorials. |
| RunModes | `Combat`, `Economy`, `Crew` rows: `HunterShips`, `HunterTiers`: next spawned ships. `ContractFees`: next mission offers | `HeatRate`, `TechValue` and `StrikeMusic` apply now. A change of the vanilla difficulty level in the game settings follows the same timing (spec 680). |
| Storyteller | Every stage response, Strike interval and other hostile spawn (`AllFightsEnabled`, spec 1732) reads the pressure from the saved adapt minutes. `AdaptPerMinute`, `AdaptLossShip` and `AdaptLossCrew` apply at the next update (each game second); a curve or impact change applies at the next read. |
| Pursuit | `OutageMinSector`, `OutageChance`, `OutageDelayMin`, `OutageDelayMax`, `HackerMinSector`, `HackerChance`, `HackerDelayMin`, `HackerDelayMax`: next new system. `EarlyShipFactor`, `LateShipFactor`, `FleetReferenceShare`, `FleetFactorPerDoubling`, `FleetFactorMax`: next spawned ships | A rolled outage or hacker keeps its time. `OutageSeconds`, `HackerOutageSeconds`: next outage (tagged "next use"). The pacer limits and gaps, the scout and blockade values and the interval factors apply now. |
| Balance | `FuelStackSize`, `BuildStackSize`, `BuildStackResources`: next new or loaded game. `StationFuelTypedMin`/`Max`, `StationFuelUntypedMin`/`Max`: next new system | A higher fuel floor tops up the live stations at once (spec 852). A lower floor takes no fuel away. Trade ships use the new floor at once. `FuelPrice` and the jump fuel costs apply to the next trade and the next jump (spec 2411). |
| Debug | (none) | |

## Why some values stay delayed

A value stays delayed only when an earlier change would be wrong or would break co-op. The live pass for spec 850 to 854 kept these:

- Next spawned ships: ships in space keep their build, tier and fuel. Changing a live ship mid-fight would be a new spawn, not a tuning change.
- `Events.ArrivalDelaySeconds`: the arrival roll time is set at the system entry. In the run's first system it is set at the run start, from the later of `ArrivalDelaySeconds` and `CooldownSeconds`.
- Next mission offers: an offer keeps its terms, so the price that the offer showed is the price that the players pay.
- Next new system: the roll for a system happened (missions, events, chains, the arrival line). Rolling again would change a system that the players already see.
- New runs only: the value sets up the run start (starting tech, starting research, relic sector) or the galaxy, which is made once per run (`RunSectorCount`, `FinalSectorTier`, `SystemTypeWeights`).
- Next new or loaded game: `Balance.FuelStackSize`, `Balance.BuildStackSize` and `Balance.BuildStackResources`. Storage tiles that hold more than a smaller stack would break, so a stack changes only when a game starts or loads (spec 2412, 2410).
- Next time it shows: an open window or alert keeps its layout until it closes.
- `Diplomacy.PunishSeconds`: a waiting punishment keeps the end time that all players saw.

## Values that a change cannot reach

- Rules content (parts, missions, sector type tier limits, the other galaxy rules): needs a game restart (spec 54).
- The galaxy of a co-op run: each machine makes it itself before the host's file arrives, so `RunSectorCount`, `FinalSectorTier` and `SystemTypeWeights` keep their defaults in co-op (spec 2414).
- A new co-op run starts with the defaults. The host's file arrives as an input on the first frame, so the starting vault and the first system's offers use the defaults (spec 60). Later changes of the host's file reach every machine (spec 850). A client's file has no effect.
- Test commands that change a tunable in place (`ev_set`, `sc_set`, `ux`, `onboarding`, `contract_set`, `mech_set`, `aiset`, `buyer sectors`, `maxhunters`, `tacticlog`): a later menu change or file reload replaces the tunables and drops those edits. Tests that mix the two set every value through the menu.

## A slow co-op client

Co-op runs in lockstep: every machine runs every sim tick, so the game runs at the speed of the slowest machine (spec 42). The host's tunables apply on every machine. When one player's game stutters, the host changes these values in the settings menu, from the top down. Numbers: test `telemetry-stress` (about 230 ships), Hot Cargo time on one machine.

| Setting | Effect | Cost it saves |
|---|---|---|
| Enemy ships per extra player (new career screen) | Lower: fewer hostile ships with 3 or more players (spec 330). | Ship count drives most of the vanilla sim and draw time. The largest saving. |
| `Hunters.MaxLiveHunters` | Lower: fewer hunters at once (scaled with the player count, spec 334). | Fewer ships, as above. |
| `Ux.HudRefreshSeconds` | Raise from 0.25 to 0.5 or 1: HUD texts and the event window refresh less often (spec 872). | Small; the HUD costs well under 0.1 ms per frame at 0.25. |
| `Tech.TechMarkers`, `Ux.EdgeLabels`, `Ux.StationBadges`, `Ux.DamagePings` | Off: no tech tag on blips, no edge label alignment, no comms badges, no hit pings. | Each runs in every frame, for every ship blip or own ship: about 0.1 to 0.2 µs each. |
| `Worlds.CurrentArrows` | Off: no flow arrows over a current. | Under 1 µs per frame. |
| `Invariants.Enabled` | Off: no rule checks (spec 1000). | About 6 µs per sim tick. Keep it on: playtests need its ERROR lines. |
| `Invariants.SimPhase` | Off: no check that only sim ticks and inputs change the game state (spec 1009). | About 3 µs at each phase start and end, under 1 % of a sim tick. Keep it on. |

The slow player also lowers the vanilla graphics settings on their own machine (resolution, effects, frame limit). These are not tunables and change only that machine.

## Screenshots

`tests/screens/tunables-menu.txt` takes these (a windowed test slot, see UX.md "Screenshots"):

| Image | Shows |
|---|---|
| `docs/screenshots/menu-escape.jpg` | The escape menu with the "Hot Cargo settings" button under Settings |
| `docs/screenshots/menu-window.jpg` | The window with all sections closed |
| `docs/screenshots/menu-search-stage.jpg` | A search: the heat stage table with its Add, Reset list and Remove buttons |
| `docs/screenshots/menu-heat-error.jpg` | A changed value (highlighted name), a rejected value with its message, and a "next new system" tag |
| `docs/screenshots/menu-hunters-list.jpg` | The hunter stage responses with their "next spawned ships" tags |
