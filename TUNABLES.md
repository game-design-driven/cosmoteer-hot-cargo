# Tunables in a running game

The settings menu (Esc, "Hot Cargo settings", spec requirements 500 to 506, `spec/29-settings-menu.md`), a change of `tunables.rules` and `scripts/tune.sh` (spec 850 to 854, skill `hot-cargo-tune`) change any tunable while a run is active. The timing table and full defaults reference below are generated from `src/HotCargo/TunablesMenu/TunableTiming.cs` and `src/HotCargo/**/*Tunables.cs` (`python3 tools/gen-catalog-docs.py`).

Every change replaces the tunables of the run at once (single player) or at the same sim tick on every machine (multiplayer, host only: the host's window, the host's file or `tune.sh` on the host's PC). "Applies" says when the game reads the new value.

| Applies | Meaning |
|---|---|
| Now | Within a second. The code reads the value at each use. |
| Next time it shows | The next time the thing opens or shows. One that is open keeps the old value. |
| Next spawned ships | Ships that spawn after the change. Ships in space keep their values. |
| Next mission offers | Offers and contract terms made after the change. An offer keeps its terms, so the price that the offer showed is the price that the players pay. |
| Next new system | The next system that the players enter for the first time. Rolls for systems already visited stay. |
| New runs only | Read once at the start of a run. |
| Next new or loaded game | Applied on the next new or loaded game (spec 2412). |

Fields not listed below apply Now.

<!-- BEGIN GENERATED: tunables-timing — tools/gen-catalog-docs.py (do not edit by hand) -->
| Section | Delayed fields (all others apply Now) |
|---|---|
| Autonomy | (all apply now) |
| Balance | **Next new or loaded game:** `FuelStackSize`, `BuildStackSize`, `BuildStackResources`; **Next new system:** `StationFuelTypedMin`, `StationFuelTypedMax`, `StationFuelUntypedMin`, `StationFuelUntypedMax` |
| Breach | (all apply now) |
| Chains | **Next new system:** `StationChance`, `MaxNewChainsPerSystem`, `LaterDelaySeconds`; **Next time it shows:** `StoryLines` |
| Contracts | **Next mission offers:** `FeeChance`, `FeeMin`, `FeeMax`, `PaidBonusFactor`, `MoneyRoundTo`, `RivalPairChance`, `InformantShare`, `InformantChanceMin`, `InformantChanceMax`, `InformantDelayMin`, `InformantDelayMax`, `ExcludedCategories`, `Metatypes` |
| Cut | (all apply now) |
| Debris | (all apply now) |
| Debt | **Next mission offers:** `CollectRewardFactor`; **Next spawned ships:** `CollectorDistance`, `CollectorWaitSeconds`, `HelpShips`, `HelpDistance`; **Next time it shows:** `InterestSeconds`, `CollectorSeconds`, `OverdraftHailSeconds` |
| Debug | (all apply now) |
| Diplomacy | (all apply now) |
| Events | **New runs only:** `RelicEnabled`, `RelicMinSector`; **Next new system:** `ArrivalDelaySeconds`; **Next time it shows:** `CallbackJoinFreeBase`, `CallbackJoinFreePerReputation`, `CallbackJoinPriceShare`, `PauseOnEvent` |
| Factions | (all apply now) |
| Friendly | (all apply now) |
| Heat | (all apply now) |
| Hunters | **Next spawned ships:** `Stages`, `SpawnDistanceMin`, `SpawnDistanceMax`, `WaveArcDegrees`, `ShipFactions`, `ShipTags`, `ShipNamePrefix`, `MaxLiveHunters`, `MinFuel`, `RouteTierFloor` |
| Invariants | (all apply now) |
| Journey | **New runs only:** `RunSectorCount`, `FinalSectorTier` |
| Mechanics | **Next new system:** `DroneSiegeChance`, `PrototypeChance`, `SunMiningChance`, `TowChance`, `CaptureChance`, `SurveyChance`, `MiningGuardChance`, `ListeningPostChance`; **Next mission offers:** `ClaimJumpers.OreGoal`, `ClaimJumpers.EdgeGap`; **Next spawned ships:** `Siege.ShipsBase`, `Siege.ShipsPerTier`, `Siege.MaxLiveShips`, `Siege.ShipTierBase`, `Siege.ShipTierPerTier`, `Siege.ShipTierMax`, `Siege.ShipTags`, `ClaimJumpers.ShipsBase`, `ClaimJumpers.ShipsPerTier`, `ClaimJumpers.MaxLiveShips`, `ClaimJumpers.ShipTierBase`, `ClaimJumpers.ShipTierPerTier`, `ClaimJumpers.ShipTierMax`, `ClaimJumpers.ShipTags`, `ClaimJumpers.SpawnDistanceMin`, `ClaimJumpers.SpawnDistanceMax`, `Scan.ShipsBase`, `Scan.ShipsPerTier`, `Scan.MaxLiveShips`, `Scan.ShipTierBase`, `Scan.ShipTierPerTier`, `Scan.ShipTierMax`, `Scan.ShipTags`, `IntensiveExtraShips`, `IntensiveExtraTier` |
| Missions | **Next new system:** `ShadyOfferChance`; **Next mission offers:** `ShadyRewardFactor`, `ShadyTrapSurvivalReward`, `EscortHeatChange`, `EscortRouteShare` |
| Onboarding | (all apply now) |
| Pursuit | **Next new system:** `OutageMinSector`, `OutageChance`, `OutageDelayMin`, `OutageDelayMax`, `HackerMinSector`, `HackerChance`, `HackerDelayMin`, `HackerDelayMax`; **Next spawned ships:** `EarlyShipFactor`, `LateShipFactor`, `FleetReferenceShare`, `FleetFactorPerDoubling`, `FleetFactorMax`; **Next time it shows:** `OutageSeconds`, `HackerOutageSeconds` |
| Relays | **Next new system:** `ChancePerSystem`, `MinSector`, `ClosedWeight`, `FeeWeight`, `PiratesWeight` |
| RunModes | **Next mission offers:** `Combat` (`ContractFees`), `Economy` (`ContractFees`), `Crew` (`ContractFees`); **Next spawned ships:** `Combat` (`HunterShips`, `HunterTiers`), `Economy` (`HunterShips`, `HunterTiers`), `Crew` (`HunterShips`, `HunterTiers`) |
| Scavenge | (all apply now) |
| Settle | **Next time it shows:** `NewsDelaySeconds` |
| SharedChoice | (all apply now) |
| ShipAi | (all apply now) |
| Stash | **Next new system:** `OfferChance` |
| Storyteller | (all apply now) |
| Tactics | **Next time it shows:** `FallBackResupplyEnabled`, `FallBackCrewFraction`, `FallBackPoolRange`, `CallSeconds`, `CallInterceptSeconds`, `CallInterceptParts` |
| Tech | **New runs only:** `StartingTechUnits`, `StartingResearch` |
| Telemetry | (all apply now) |
| Thieves | (all apply now) |
| Ux | **New runs only:** `RunIntro`; **Next time it shows:** `StageAlertSeconds`, `MissionSelect`, `CommsStayOnMap`, `PauseOnComms`, `PauseOnCommsMultiplayer` |
| Weld | (all apply now) |
| Worlds | **New runs only:** `SystemTypeWeights`; **Next new system:** `ArrivalLine`, `ArrivalLineDelaySeconds`; **Next spawned ships:** `PassWaveDistance`, `ClosePassRunSeconds`, `ClosePassRunFactorPerHullTier` |
<!-- END GENERATED: tunables-timing -->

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

## All tunables (defaults)

Every tunable section, default value, timing, and description from `src/HotCargo/**/*Tunables.cs` and `src/HotCargo/TunablesMenu/TunableTiming.cs`. Run `python3 tools/gen-catalog-docs.py` after changing any tunable.

<!-- BEGIN GENERATED: tunables-defaults — tools/gen-catalog-docs.py (do not edit by hand) -->
### Autonomy

Autonomous ships (spec 1050 to 1099): Funnels, mining and trade of ships that run on their AI rows.

| Field | Default | Applies | Description |
|---|---|---|---|
| `TickSeconds` | `0.25` | Now | Game seconds between two Funnel pickups and two checks of the Computer-manned parts. |
| `FunnelReach` | `1` | Now | A Funnel takes in loot up to this many tiles outside its own tiles. |
| `MineDistance` | `80` | Now | Mine and salvage: the gap that the mining laser (or, without one, the hull) keeps outside the target's bounding circle, beside the target part. |
| `MineReach` | `0.8` | Now | Mine and salvage: the laser stands at most this share of its range from the target part. |
| `SalvageJobs` | `4` | Now | Mine and salvage: at most this many open salvage orders on the target at a time. |
| `BuyReserve` | `5000` | Now | Buy never spends the owner's money below this amount. |
| `DockDistance` | `150` | Now | Go to station: the ship stops this far from the station hull, inside the vanilla trade distance (400). |
| `BuildGap` | `100` | Now | Spec 1083: a player ship collects no loot and goes to no station when the loot, the station or the straight path there comes this close to the hull of an enemy on radar, edge to edge. 0 turns it off. |
| `EnemyClearance` | `EnemyClearanceDefault` | Now |  |

### Balance

Balance numbers that no other area owns (BALANCE.md, spec 300 to 304).

| Field | Default | Applies | Description |
|---|---|---|---|
| `StationFuelPerMillion` | `100` | Now | Spec 304: every station keeps this much fuel per million credits of the next tier's ship value for sale, at least StationFuelMinimum. The default is one 10 LY relay jump for a fleet of the next tier, so a run never gets stuck on fuel. |
| `StationFuelMinimum` | `10` | Now | Spec 304: the smallest fuel floor of a station, for the first tiers. |
| `FuelPrice` | `150` | Now | Spec 300: the price of one hyperium at a station. Stations pay half of it for fuel that players sell. Vanilla: 50. |
| `FuelStackSize` | `10` | Next new or loaded game | Spec 300: hyperium in one storage tile or one crew trip. Applies at the next new or loaded game. Vanilla: 20. |
| `BuildStackSize` | `80` | Next new or loaded game | Spec 2410: units of steel and coil (BuildStackResources) in one storage tile or factory buffer tile. Applies at the next new or loaded game. Vanilla: 40. |
| `BuildStackResources` | `["steel", "coil"]` | Next new or loaded game | Spec 2410: the resources whose stack is BuildStackSize: the build materials that fights drop the most. |
| `MapJumpFuelCostPerMassDistance` | `0.002` | Now | Spec 300: hyperium of a jump between systems, per ship mass and light year, at 100 % drive efficiency. Vanilla: 0.001. |
| `LocalJumpFuelCostPerMassDistance` | `0.0000008` | Now | Spec 300: hyperium of a jump inside a system, per ship mass and distance. Vanilla: 0.0000004. |
| `StationFuelTypedMin` | `0.25` | Next new system | Spec 300: share of a station's hyperium tiles that hold fuel for sale, at least and at most. Vanilla: 0.8 to 0.9. |
| `StationFuelTypedMax` | `0.4` | Next new system | Spec 300: share of a station's hyperium tiles that hold fuel for sale, at least and at most. Vanilla: 0.8 to 0.9. |
| `StationFuelUntypedMin` | `0` | Next new system | Spec 300: share of a station's other storage tiles that hold fuel for sale, at least and at most. Vanilla: 0 to 0.1. |
| `StationFuelUntypedMax` | `0.02` | Next new system | Spec 300: share of a station's other storage tiles that hold fuel for sale, at least and at most. Vanilla: 0 to 0.1. |

### Breach

Crew breach (spec 1610 to 1617). Live reload.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Off: crew with no way into their ship float outside, as in vanilla. |
| `WaitSeconds` | `10` | Now | Spec 1610: game seconds that a crew member waits outside its home ship with no working airlock before it starts to cut. |
| `CutSeconds` | `5` | Now | Spec 1611: game seconds that the cut takes. |
| `Range` | `100` | Now | Spec 1610: a crew member counts as waiting only within this distance of its home ship's hull. |
| `MaxSites` | `12` | Now | Spec 1612: on a ship where no site allows a door, the breach sites nearest to the crew member that may get a forced door. |

### Chains

Chain timing and frequency (live reload). Chain content is in mod/chains (restart).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now |  |
| `StationChance` | `0.6` | Next new system | Chance that a trade or military station gets a chain when the players first enter its system. |
| `MaxNewChainsPerSystem` | `2` | Next new system | Spec 160: at most this many stations of one system start a chain, so story offers do not crowd the mission boards. |
| `PageTriggerDistance` | `1500` | Now | A page stage at a station opens when a player ship comes this close to the station. |
| `LaterDelaySeconds` | `8` | Next new system | Game seconds after a system switch before a Return or Arrival stage starts, so the players see the system first. |
| `StoryLines` | `2` | Next time it shows | How many story entries the "story so far" line shows. |

### Contracts

Contract economy numbers (spec 100 to 108).

| Field | Default | Applies | Description |
|---|---|---|---|
| `TrailFreeContracts` | `3` | Now | Spec 101: open contracts up to this weight leave no trail. |
| `TrailHeatPerContractMinute` | `1` | Now | Spec 101: heat per game minute for each open contract above TrailFreeContracts. Not scaled by the tech multiplier. |
| `FeeChance` | `0.5` | Next mission offers | Spec 102: chance that an offer without rules terms has an accept fee. |
| `FeeMin` | `0.15` | Next mission offers | Spec 102: fee range in standard mission pay at the mission tier (after difficulty and RewardScale). |
| `FeeMax` | `0.4` | Next mission offers | Spec 102: fee range in standard mission pay at the mission tier (after difficulty and RewardScale). |
| `PaidBonusFactor` | `2` | Next mission offers | Spec 102: a paid contract pays fee × this on completion, on top of its normal rewards. |
| `MoneyRoundTo` | `500` | Next mission offers |  |
| `RivalPairChance` | `0.2` | Next mission offers | Spec 103: chance that a new offer pairs with an earlier offer of another client (faction or station) as rivals. Offers that target each other's faction always pair. |
| `RivalsEnabled` | `true` | Now | Spec 103: off = no rivals at all, neither paired offers nor the rival groups of rules terms. |
| `InformantShare` | `0.75` | Next mission offers | Spec 104: share of offers without rules terms that carry an informant risk. |
| `InformantChanceMin` | `0.05` | Next mission offers |  |
| `InformantChanceMax` | `0.15` | Next mission offers |  |
| `InformantDelayMin` | `45` | Next mission offers | Spec 104: game seconds after the accept until the client sells the players out. |
| `InformantDelayMax` | `150` | Next mission offers | Spec 104: game seconds after the accept until the client sells the players out. |
| `InformantHeat` | `15` | Now |  |
| `InformantShips` | `2` | Now | Spec 104: hunter ships of the sector tier in the sell-out wave. 0 = heat only. |
| `ExcludedCategories` | `["exploration"]` | Next mission offers | Spec 100: mission categories that are not contracts. Exploration surveys have no client to pay or to sell you out. |
| `Metatypes` | `Metatype=PirateBaseDestruction, FlatHeat=5; Metatype=FactionBaseDestruction, FlatHeat=5` | Next mission offers | Spec 100: terms for vanilla mission types, by metatype ID. Rules terms on a mission win over these. |

### Cut

Cut ships apart (spec 2460 to 2472). Live reload.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 2471: off hides the Cut button and stops the work on cut orders. |
| `EdgeSeconds` | `3` | Now | Spec 2464: seconds of crew work that one edge of a cut line takes. |
| `SeparationSpeed` | `2` | Now | Spec 2465: speed at which the two pieces drift apart at the separation. 0: they keep the speed of the old ship. |

### Debris

Debris decay (spec 1240 to 1246): old loose junk glows, then burns up. Salvage and ore drops (spec 1247 to 1249).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 1240: old loose junk glows and then burns up. Off: junk stays, as in vanilla. |
| `DecaySeconds` | `240` | Now | Spec 1242: game seconds from the time a junk piece can decay until it burns up. |
| `GlowSeconds` | `60` | Now | Spec 1243: the last game seconds before the burn-up, in which the piece glows. |
| `MaxParts` | `20` | Now | Spec 1241: a junk piece with more parts than this is a wreck worth salvage, and it stays. |
| `CheckSeconds` | `2` | Now | Spec 1244: game seconds between two checks of the junk in the system. |
| `TractorMargin` | `100` | Now | Spec 1241: junk this far beyond the reach of a player's tractor beam also stays, so a pull that starts never loses its target. |
| `SalvageDropFactor` | `0.6` | Now | Spec 1247: the loose-resource drop chance of a part that breaks on a ship that the players did not build × this. Cheap resources only (spec 1832). |
| `SalvageComponentDropFactor` | `0.85` | Now | Spec 1832: the same for expensive components (processor, diamond, enriched uranium): a mild cut, so they drop only a bit less. |
| `SalvageComponentPrice` | `1000` | Now | Spec 1832: a resource whose base price (BuyPrice in its rules) is at least this is an expensive component. Vanilla: gold 500, enriched uranium 2,000. |
| `LaserDropShare` | `0.9` | Now | Spec 1834: a part that a salvage or mining laser breaks drops this share of its resources for sure (no roll), on ships that the players did not build. Not for the resources in LaserBaseResources. |
| `LaserBaseResources` | `["steel", "coil"]` | Now | Spec 1834: resources that keep the chance roll on a laser break, with LaserBaseDropFactor in place of SalvageDropFactor. |
| `LaserBaseDropFactor` | `0.75` | Now | Spec 1834: the drop chance of LaserBaseResources on a laser break × this (a weapon break: × SalvageDropFactor). |
| `LaserBayAmmoShare` | `0` | Now | Spec 1835: the share of the ammo in a storage bay that drops when a salvage beam cuts the bay (vanilla: all). Weapons drop none. |
| `MiningYieldFactor` | `1.2` | Now | Spec 1248: the ore that an asteroid part drops when it breaks × this, for a break by any weapon or a collision. |
| `LaserMiningYieldFactor` | `1.3` | Now | Spec 1248: the same for a break by salvage damage (a mining laser). Parts hit by both get a mix by the salvage share. |

### Debt

Debt (spec 1400 to 1439).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 1402: off turns loan offers off. Debts that exist keep their interest and collectors. |
| `LoanStationChance` | `0.5` | Now | Spec 1402: chance that a faction trade station offers a loan. The roll holds for the station for the run. |
| `LoanUnits` | `5` | Now | Spec 1402: the loan, in event money units (1 = one standard mission's pay at the sector tier). |
| `InterestRate` | `0.05` | Now | Spec 1404: interest per step: 0.05 = the balance grows by 5 % each step. |
| `InterestSeconds` | `600` | Next time it shows | Spec 1404: game seconds between interest steps. |
| `PayStepShare` | `0.1` | Now | Spec 1405: one step of the pay slider, as a share of the balance. |
| `FirmRatio` | `2` | Now | Spec 1406: from this balance ÷ principal, collectors talk in a firm tone. |
| `HostileRatio` | `3` | Now | Spec 1409: from this balance ÷ principal, the lender wants the players and its police come. |
| `CollectorSeconds` | `2400` | Next time it shows | Spec 1407: game seconds between collectors. |
| `CollectorDistance` | `700` | Next spawned ships | Spec 1407: a collector jumps in this far from the fleet center, inside comms range like an event carrier (600 to 900). |
| `CollectorWaitSeconds` | `150` | Next spawned ships | Spec 1407: game seconds that a collector waits for an answer after it arrives. |
| `ReturnSeconds` | `180` | Now | Spec 1410: after the lender stops wanting the players, the next collector comes within this many game seconds. |
| `ScoreDebtFactor` | `2` | Now | Spec 1411: the score loses this many times the sum of the balances. |
| `MissionPayoffChance` | `0.35` | Now | Spec 1420: chance that a mission of a lender's faction pays the debt instead of money. The roll holds for the mission. |
| `RefinanceStationChance` | `0.3` | Now | Spec 1421: chance that a trade station offers to buy a debt. The roll holds for the station for the run. |
| `RefinanceRateFactor` | `0.6` | Now | Spec 1421: a refinanced debt grows at InterestRate × this. |
| `RefinanceReputationLoss` | `200` | Now | Spec 1421: the old lender loses this much reputation when another faction buys the debt. |
| `CollectEnabled` | `true` | Now | Spec 1422: off turns the Collect a Debt offers off. |
| `CollectRewardFactor` | `1.5` | Next mission offers | Spec 1422: the collect job pays this many standard missions' money (always off the debt). |
| `HelpEnabled` | `true` | Now | Spec 1430: off turns paid help off. |
| `HelpChance` | `0.3` | Now | Spec 1430: chance that the system's faction sends help, rolled once in each system at the first fight. |
| `HelpMinEnemies` | `2` | Now | Spec 1430: a fight is at least this many enemy ships near a human ship. |
| `HelpFightRadius` | `3000` | Now | Spec 1430 and 1433: "near a human ship" for the fight check. |
| `HelpMinReputation` | `0` | Now | Spec 1430: the faction helps only with at least this reputation. |
| `HelpShips` | `2` | Next spawned ships | Spec 1431: ships that come to help. |
| `HelpDistance` | `1200` | Next spawned ships | Spec 1431: the helpers jump in this far from the fleet center. |
| `HelpCalmSeconds` | `20` | Now | Spec 1433: game seconds with no enemy near before the fight counts as over. |
| `HelpMinShare` | `0.1` | Now | Spec 1433: below this damage share the helpers ask nothing and leave. |
| `HelpPricePerShare` | `4` | Now | Spec 1434: the price is the share × this many event money units. |
| `ClaimMaxShare` | `0.25` | Now | Spec 1435: "we didn't ask for help" works below this damage share. |
| `ClaimReputationLoss` | `150` | Now | Spec 1435: reputation that a failed "we didn't ask" costs. |
| `HelpWaitSeconds` | `120` | Now | Spec 1436: game seconds that the helper waits for an answer; then the price goes on the tab. |
| `OverdraftHailSeconds` | `60` | Next time it shows | Spec 1418: game seconds after an overdraft opens a debt until its lender gets in touch. |
| `OverdraftLimitTier1` | `20_000` | Now | Spec 1417: the credit limit of an overdraft in tier 1, in credits. Other tiers scale it by the vanilla standard mission pay of the tier ÷ that of tier 1. The lender gets in touch when an overdraft debt reaches the limit (spec 1418). |
| `DebtHeatFactor` | `1.1` | Now | Spec 1425: time heat × this while anyone in the crew owes money. One factor for the crew, however many debts. |

### Debug

Debug keys and test logs.

| Field | Default | Applies | Description |
|---|---|---|---|
| `DebugKeys` | `false` | Now | Single player only. F9 / Shift+F9 add or remove 10 heat, F10 starts the next stage, F11 / Shift+F11 add or remove 1 tech. With debug keys on, the heat panel also shows the heat value, the multiplier and the tunables hash. |
| `TacticsLog` | `false` | Now | Writes each hunter tactic decision to hot_cargo_log.txt. For tests and tuning. |
| `FailedStepRestSeconds` | `60` | Now | After an error inside a game rule, that rule pauses for this many game seconds, then tries again. This stops a broken rule from running half-way many times a second. 0: no pause. |

### Diplomacy

Hails and deals: hunter demands, surrenders, friendly ships that hold tech or fight for pay, mercenaries (spec 560 to 589).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Turns every Hot Cargo hail option and hunter demand off. Vanilla comms stay. |
| `AreaRadius` | `3000` | Now | Radius around the hailed ship that counts as its area: ships inside it count for strength and numbers. |
| `ReputationScale` | `2500` | Now | Reputation that counts as full trust (+1) or full hate (-1) in every chance. The vanilla "trusted" title starts at 2500. |
| `CheckSeconds` | `1` | Now | Game seconds between the sim checks for hails, mercenaries and held tech. |
| `DemandHailChance` | `0.8` | Now | Chance that a hunter that first comes into comms range hails the players to demand the tech. One open demand at a time. |
| `DemandHailGapSeconds` | `60` | Now | Game seconds after a hunter demand hail before another hunter can hail. |
| `HunterLeaveSeconds` | `8` | Now | Game seconds after the hunters accept a pay-off or a bluff, or a hunter surrenders, before they jump out of the system. |
| `HandOverHeatDrop` | `40` | Now | Heat lost when the hunters leave after a pay-off or a bluff: they believe the tech is gone. |
| `PayTechChance` | `0.9` | Now | Pay-off chance part of the tech row when it offers the whole stock. Scales with the share of the stock offered. |
| `PayMoneyMaxUnits` | `2` | Now | Most money on the pay-off money slider, in event money units (a standard mission's pay). |
| `PayMoneyChance` | `0.6` | Now | Pay-off chance part of the money row at the full slider. Linear from 0. |
| `PayCrewMax` | `6` | Now | Most crew that the players can send to cryo jail in a pay-off. |
| `PayCrewChancePer` | `0.08` | Now | Pay-off chance part for each crew member sent to cryo jail. |
| `PayChanceCap` | `0.95` | Now | The pay-off chance never goes above this. |
| `PayMaxOtherHunters` | `6` | Now | Other hunters near the hailed one make a pay-off harder: the offer counts × (1 − others ÷ (this + 1)), and nothing with more others than this. Scales with co-op enemy scaling. |
| `BluffShare` | `0.25` | Now | Share of the vault tech that a bluff hands over (at least 1 unit, never all). |
| `BluffChanceBase` | `0.6` | Now | Base chance that a bluff works ("That's all we have"). |
| `BluffPerShare` | `0.2` | Now | Bluff chance added when the bluff hands over all units. Scales with the share handed over (BluffShare). |
| `BluffVisiblePenalty` | `1.2` | Now | Bluff chance lost when the largest pile left is as big as the whole stock. Scales with that pile's share. Spread the tech to bluff. |
| `BluffCaughtHeat` | `10` | Now | Heat added when the hunters see through a bluff. They keep the units and fight. |
| `PileDistance` | `5` | Now | Tech vaults closer than this (world units, part center to part center) count as one pile. |
| `SurrenderChanceBase` | `0.1` | Now | Base chance that an enemy accepts the players' demand to surrender. |
| `SurrenderPerLeverage` | `0.35` | Now | Surrender chance per point of leverage (-1 to +1). |
| `SurrenderPerDamage` | `0.6` | Now | Surrender chance per lost health share of the enemy ship (0 to 1). |
| `SurrenderPerFame` | `0.15` | Now | Surrender chance at the top fame title. Scales with the title. |
| `SurrenderPerReputation` | `0.1` | Now | Surrender chance per point of reputation with the enemy's faction (-1 to +1). |
| `SurrenderPerAlly` | `0.1` | Now | Surrender chance lost for each ally of the enemy in the area. |
| `SurrenderWantedPenalty` | `0.3` | Now | Surrender chance lost when the enemy's faction wants the players. |
| `HunterSurrenderPerHeat` | `0.3` | Now | Hunters only: surrender chance lost at heat 100. Scales with heat. |
| `SurrenderPayoutScale` | `1` | Now | Surrender payout times the vanilla payout (ship value × the AI's AISurrenderPayoutMultiple). |
| `SurrenderPayoutPerLeverage` | `0.5` | Now | Extra payout share per point of positive leverage. A stronger fleet gets more. |
| `HunterSurrenderMoneyShare` | `1` | Now | Share of the payout that a surrendering corporate hunter pays, on top of all its fuel and the chance at cargo. 1: the usual payout. |
| `ExtraLootChance` | `0.5` | Now | Chance that a surrendering ship also gives one other resource that it carries (only what fits). |
| `ExtraLootShare` | `0.5` | Now | Share of that other resource that the ship gives. |
| `HunterYieldHealth` | `0.35` | Now | A hunter below this health may hail to offer its surrender. |
| `HunterYieldChance` | `0.4` | Now | Chance, rolled once per hunter when it drops below HunterYieldHealth, that it offers its surrender. |
| `SurrenderMinFightSeconds` | `45` | Now | Spec 2220: an AI ship offers its surrender only after this many game seconds in the fight with the players, or after it lost SurrenderMinDamage. |
| `SurrenderMinDamage` | `0.3` | Now | Spec 2220: an AI ship offers its surrender only after it lost this share of its health (0 to 1), or after SurrenderMinFightSeconds in the fight. |
| `OfferChanceBase` | `0.5` | Now | Base chance that an enemy accepts the players' surrender. |
| `OfferPerLeverage` | `0.3` | Now | Chance added per point of the enemy's leverage (they are stronger). |
| `OfferPerReputation` | `0.2` | Now | Chance per point of reputation with the enemy's faction. |
| `OfferWantedPenalty` | `0.2` | Now | Chance lost when the enemy's faction wants the players. |
| `OfferPriceUnits` | `1` | Now | Price of the players' surrender in event money units (a standard mission's pay at the sector tier). |
| `OfferWantedPriceFactor` | `1.5` | Now | Price factor when the enemy's faction wants the players. |
| `HoldChanceBase` | `0.7` | Now | Base chance that a friendly ship agrees to hold tech. |
| `HoldPerReputation` | `0.3` | Now | Hold chance per point of reputation with the ship's faction. |
| `HoldPerHeat` | `0.5` | Now | Hold chance lost at heat 100. Scales with heat. |
| `HoldHuntersPenalty` | `0.3` | Now | Hold chance lost while any hunter is in the system. |
| `HoldPerUnit` | `0.03` | Now | Hold chance lost per unit asked. |
| `HoldHunterRadius` | `4000` | Now | No ship holds tech while a hunter is this close to it. |
| `FeeChanceBase` | `0.3` | Now | Base chance that the ship asks for a fee first. |
| `FeePerHeat` | `0.4` | Now | Fee chance added at heat 100. |
| `FeePerReputation` | `-0.2` | Now | Fee chance per point of reputation (good reputation lowers it). |
| `FeePerUnit` | `0.1` | Now | Fee per unit held, times the tech value. |
| `BetrayChanceBase` | `0.1` | Now | Base chance that the ship keeps the tech when the players ask for it back. Rolled at the hand-over, judged at the return. |
| `BetrayPerHeat` | `0.3` | Now | Betrayal chance added at heat 100 at the time of the return. |
| `BetrayPerHunter` | `0.1` | Now | Betrayal chance added per hunter in the system at the time of the return. |
| `BetrayPerReputation` | `-0.15` | Now | Betrayal chance per point of reputation (good reputation lowers it). |
| `BetrayFeePaid` | `-0.05` | Now | Betrayal chance change when the players paid a fee. |
| `HireSureUnits` | `0.8` | Now | Spec 579: the sure hire price, in event money units: the most that the offer slider goes to. Before trust, heat and reputation, it always works. |
| `HireMinShare` | `0.6` | Now | Spec 579: the lowest offer, as a share of the sure price. Its chance is this share before trust, heat and reputation. |
| `HirePerReputation` | `0.3` | Now | Spec 579: hire chance factor per point of reputation with the ship's faction (-1 to 1): 1 + this × reputation. |
| `HirePerHeat` | `0.4` | Now | Spec 579: share of the hire chance lost at heat 100: the factor is 1 − this × heat ÷ 100. |
| `HireUseFalloff` | `0.15` | Now | Spec 2224: trust falloff per paid hire this run (help and new mercenary contracts). Trust = 1 ÷ (1 + hires × this). |
| `HireLossFalloff` | `0.5` | Now | Spec 2224: trust falloff per whole ship of health that hired ships lost this run. Trust × 1 ÷ (1 + ships × this). |
| `HireHalfLifeMinutes` | `20` | Now | Spec 2225: the paid hires, the ships lost and the clean returns halve every this many game minutes. 0 keeps them for the run. |
| `HireCleanDiscount` | `0.05` | Now | Spec 2226: hire and mercenary prices fall by this share for each paid hire that came back unhurt. |
| `HireMaxDiscount` | `0.2` | Now | Spec 2226: the most that clean returns take off hire and mercenary prices (0 to 0.2, user rule: at most 20 %). |
| `HireSeconds` | `300` | Now | Seconds that a hired ship helps: about one mission. |
| `HiredFleeHealth` | `0.5` | Now | A hired ship below this health stops helping and runs. |
| `HelpRadius` | `2500` | Now | A hired ship attacks enemies of the players within this distance of its employer's nearest ship. |
| `FollowDistance` | `700` | Now | A hired ship with no target stays within this distance of its employer's nearest ship. |
| `HiredFleeDistance` | `2000` | Now | A fleeing hired ship runs until the nearest enemy is this far away, then goes back to its own business. |
| `MercChance` | `0.25` | Now | Chance that an armed friendly ship near a station is a mercenary. Rolled once per ship. |
| `MercStationRadius` | `3000` | Now | A ship counts as near a station within this distance. |
| `MercHailChance` | `0.5` | Now | Chance, rolled once per mercenary, that it hails the players to offer its services when they come into comms range. |
| `MercPriceShare` | `0.7` | Now | Mercenary price per minute as a share of the hire rate (HireSureUnits for HireSeconds), before trust. Below 1: mercenaries sell their time cheaper. |
| `MercMaxMinutes` | `10` | Now | Most minutes that the slider offers for a mercenary contract. |
| `MercFleeHealth` | `0.25` | Now | A mercenary below this health stops helping and runs. Lower than HiredFleeHealth: they are braver. |
| `RiskEnabled` | `true` | Now | The risk model decides when enemies demand, flee and surrender. Off: vanilla decides demands and surrenders, flee rolls FleeChance. |
| `RiskJoinRadius` | `2000` | Now | Allies of the same team within this distance of a ship can join its fight soon and count on its side. |
| `RiskCrewWeight` | `0.5` | Now | How much an empty crew weakens a ship: strength × (1 − this × the empty share of its crew places). |
| `RiskRangeWeight` | `0.5` | Now | How much outranging the enemy counts: (own range ÷ enemy range) ^ this, clamped to 0.5..2. |
| `RiskBravery` | `(7 items)` | Now | Bravery of each personality group (faction ID, pirates, hunters), 0 to 1. 0.5 judges the odds as they are. |
| `RiskBraveryDefault` | `0.5` | Now | Bravery of a group without a RiskBravery entry. |
| `RiskBraverySpread` | `0.25` | Now | Each ship's bravery is its group's ± up to this, from a hash of its ID. |
| `RiskDemandAt` | `2` | Now | A ship demands the players' surrender when its confidence (odds × (0.5 + bravery)) is at least this. |
| `RiskFleeAt` | `0.6` | Now | A ship flees (instead of the FleeChance roll) when its confidence is at most this. |
| `RiskSurrenderAt` | `0.3` | Now | A ship offers its surrender when its confidence is at most this (corporate hunters flee instead). |

### Events

Event frequency, cooldowns and global scales (live reload). Event content is mission content in mod/content (restart).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Events that open by themselves (Start, Arrival, Station, Signal, Wanted). Off: none of them opens. |
| `FirstSystemChanceFactor` | `1.5` | Now | The run's first system (spec 69): the Arrival and Station chances × this, at most 1, so system 1 very likely has an event. Its Arrival roll comes when the start cooldown ends. 1: like every other system. |
| `ArrivalEventChance` | `0.6` | Now | Chance that the first arrival in a system opens an Arrival event. |
| `ArrivalDelaySeconds` | `6` | Next new system | Game seconds after arrival before the Arrival event opens, so the players see the system first. |
| `StationEventChance` | `0.5` | Now | Chance, once per system visit, that the first trade station a player ship comes near opens a Station event. |
| `StationTriggerDistance` | `1500` | Now |  |
| `CourierChance` | `0.5` | Now | Chance, once per system for the run, that the first trade station a player ship comes near offers a Courier Job. |
| `TracerHeatPerMinute` | `3` | Now | Heat that each Tracer Beacon in a player ship adds once a minute (spec 1116). |
| `SignalTriggerDistance` | `900` | Now |  |
| `CooldownSeconds` | `120` | Now | Arrival and Station events wait this many game seconds after the last triggered event. A new run starts it. Signal events ignore it but start it. |
| `MaxEventsPerSystem` | `2` | Now | Arrival and Station events in one system, all visits together. Signal events do not count, because the player chose to go there. |
| `WantedWarningMinStage` | `1` | Now | The wanted-and-hunted warning shows when the players are wanted and heat reached this stage (1 = the first stage). |
| `WantedEventChance` | `0.7` | Now | Chance that the wanted-and-hunted warning also brings a Wanted event (a way to clear wanted). |
| `ResearchRate` | `1.5` | Now | Research trade: one tech unit buys up to this many times its tech value in research. |
| `ResearchMinRate` | `1.2` | Now | Research trade: the research must be worth at least this many times the tech value of the units. Above 1, so it beats buying. |
| `ResearchMaxUnits` | `2` | Now | Research trade: the most tech units one offer asks for. |
| `ResearchMaxTechs` | `3` | Now | Research offers: the most techs in one offer. |
| `ResearchSalePremium` | `1.3` | Now | Research sale: the buyer pays this many times the research cost of the techs. |
| `ResearchSaleCap` | `1.5` | Now | Research sale: the highest price, in event money units (standard mission pay at the tier). |
| `ResearchWeightScale` | `1` | Now | Multiplies the trigger weight of research events: 0 turns them off, 2 doubles them. |
| `HulkLootChance` | `0.6` | Now | Chance that a vanilla abandoned ship holds Hot Cargo loot (spec 1124). Else it keeps its vanilla cargo and gives no message. |
| `AbandonedTriggerDistance` | `800` | Now | Distance at which a hulk with loot shows its message (once per hulk). |
| `ListenSeconds` | `8` | Now | Patrol listen (spec 1122): game seconds that a sensor array listens to a faction ship. |
| `ListenRange` | `1500` | Now | Patrol listen: the most hull-to-hull distance between the listening ship and the faction ship. |
| `ListenChanceAtNoHeat` | `1` | Now | Patrol listen: success chance at heat 0. The chance falls in a line to ListenChanceAtMaxHeat at heat 100. |
| `ListenChanceAtMaxHeat` | `0.6` | Now | Patrol listen: success chance at heat 100. |
| `ListenSuccessHeat` | `-4` | Now | Patrol listen: heat change on a success (they give away the patrol routes). |
| `ListenFailHeat` | `5` | Now | Patrol listen: heat change on a failure (they log your question). |
| `ListenCombatRadius` | `800` | Now | Patrol listen: weapons fire within this distance of the listening ship breaks the listen. |
| `ListenCombatSeconds` | `5` | Now | Patrol listen: a shot counts as combat for this many game seconds. |
| `HulkBlastRadius` | `300` | Now | A hulk whose tanks blow (spec 1126) damages player ships within this hull-to-hull distance. |
| `HunterRecorderHeatCut` | `25` | Now | Hunter Recorder (spec 2355): the heat that "Read the search pattern" cuts, times HeatScale. |
| `RescueBeaconPrice` | `0.3` | Now | Rescue Beacon (spec 2351): its price in a station's trade window, in event money units (before the station's heat markup). |
| `RescueFee` | `0.4` | Now | Rescue Beacon (spec 2351): the tug's fee in event money units (standard mission pay at the tier). Too little money: it takes what there is. |
| `RescueHeat` | `10` | Now | Rescue Beacon: heat that the broadcast adds. |
| `RescueTowLength` | `150` | Now | Rescue Beacon: hull-to-hull length of the tow line between the tug and the towed ship. |
| `RescueTowPull` | `1` | Now | Rescue Beacon: how hard the tow line pulls the towed ship back to its length, per game second. |
| `RescueSunMargin` | `300` | Now | Rescue Beacon: the tug keeps this far outside the heat zone of a star on its way to the station. |
| `RescueTugLeaveSeconds` | `20` | Now | Rescue Beacon: game seconds that the tug flies off before it leaves the sim. |
| `StationAttackChance` | `0.2` | Now | Station attack (spec 90): chance on the first visit of a system, from this sector on, while the Pursuit pacer allows one. |
| `StationAttackMinSector` | `2` | Now |  |
| `StationAttackDelaySeconds` | `40` | Now | Station attack: the roll waits this many game seconds after the arrival, so it does not land on top of the Arrival event. |
| `StationAttackTriggerDistance` | `1500` | Now | Station attack: then it runs once, when a player ship's hull first comes within this distance of a trade station's hull. |
| `StationAttackGunsDown` | `0.9` | Now | Station attack: the share of the weapon parts of the station and its defense platforms that the raiders' first strike destroys, so the players' help matters. |
| `StationAttackInTheWayRange` | `150` | Now | Station attack (spec 93): a player ship within this hull-to-hull distance of a raider is in its way. |
| `StationAttackFallHealth` | `0.8` | Now | Station attack (spec 94): the raiders win when the station's health falls below this fraction. |
| `StationAttackMaxSeconds` | `240` | Now | Station attack: game seconds after which the raiders give up and leave (the station holds). |
| `StationAttackReward` | `1` | Now | Station attack: the pay for help in event money units, and the reputation with the station's faction in reputation units. |
| `StationAttackReputation` | `1` | Now |  |
| `StationRebuildRadius` | `1000` | Now | Station rebuild (spec 96): the station pulls in debris within this distance of its hull. |
| `StationRebuildPullSpeed` | `40` | Now | Station rebuild: the speed of the debris piece that the station pulls in. |
| `StationRebuildReach` | `20` | Now | Station rebuild: the station takes in parts of a piece within this hull-to-hull distance. |
| `StationRebuildStepSeconds` | `1` | Now | Station rebuild: game seconds between two steps; each step takes in StationRebuildPartsPerStep debris parts. |
| `StationRebuildPartsPerStep` | `3` | Now |  |
| `StationRebuildPerDebrisPart` | `2` | Now | Station rebuild: destroyed station parts that one debris part rebuilds. |
| `StationRebuildWaitSeconds` | `60` | Now | Station rebuild (spec 97): with no debris in reach for this many game seconds, the station rebuilds from its own stock. |
| `OffBooksPriceBase` | `0.85` | Now | Off the Books (spec 1802): the price of a crate as a share of the tech value, before the situation. |
| `OffBooksPricePerHeat` | `-0.15` | Now | Off the Books: the price share per 100 heat (buyers fear hot cargo). |
| `OffBooksPricePerHunter` | `-0.05` | Now | Off the Books: the price share per hunter in the system. |
| `OffBooksPricePerReputation` | `0.1` | Now | Off the Books: the price share per reputation (−1 to 1) with the station's faction. |
| `OffBooksPriceMin` | `0.5` | Now |  |
| `OffBooksPriceMax` | `0.95` | Now |  |
| `OffBooksRiskBase` | `0.04` | Now | Off the Books (spec 1803): the informant chance per crate at heat 0 and neutral standing. |
| `OffBooksRiskPerHeat` | `0.1` | Now | Off the Books: the informant chance per crate per 100 heat. |
| `OffBooksRiskPerReputation` | `0.04` | Now | Off the Books: the informant chance per crate falls this much per reputation (−1 to 1) with the station's faction. |
| `OffBooksRiskPerCorporate` | `0.15` | Now | Off the Books (spec 1805): the sting chance per corporate ship (a hunter or a military ship of the corporation's ally) near the meet. |
| `OffBooksCorporateRadius` | `3000` | Now | Off the Books: corporate ships within this distance of the fence's hull count. |
| `OffBooksRiskCap` | `0.9` | Now |  |
| `OffBooksHeatPerCrate` | `-10` | Now | Off the Books (spec 1806): heat change per crate on a clean sale. |
| `OffBooksStingHeat` | `15` | Now | Off the Books (spec 1807): heat change of a sting (instead of the cut). |
| `OffBooksMeetSeconds` | `300` | Now | Off the Books (spec 1804): game seconds that the fence waits at the meet. |
| `RelicEnabled` | `true` | New runs only | One relic ship per run holds 1 tech unit. Off: new runs get none. |
| `RelicMinSector` | `2` | New runs only | The relic ship appears in a random sector from this one up to the sector before the Buyer. |
| `RelicMessageDistance` | `2000` | Now | Distance at which the vault senses the relic ship and the special message shows. Below the relic spawn distance (5000 x SystemScale, the content spawn EventSpawns.Relic), so the message never shows at the spawn. |
| `RelicBoardDistance` | `900` | Now | Distance at which the relic event opens. |
| `CallbackMinSectors` | `1` | Now | Spec 2503: a memory comes back at least this many sectors after the act. 1: the next sector at the earliest. |
| `CallbackJoinFreeBase` | `0.5` | Next time it shows | Spec 2506: the chance that a spared crew joins for free at neutral standing with its faction. |
| `CallbackJoinFreePerReputation` | `0.4` | Next time it shows | Spec 2506: the free-join chance changes this much per unit of standing (−1 to 1) with the crew's faction. |
| `CallbackJoinPriceShare` | `0.5` | Next time it shows | Spec 2506: a join that is not free costs this share (above 0, below 1) of the Join Request price. |
| `MaxUnavoidablePerRun` | `1` | Now | Events of the Unavoidable category (every choice costs something) per run. |
| `MoneyScale` | `1` | Now | Global scales on event outcomes, on top of the per-event amounts. |
| `FameScale` | `1` | Now |  |
| `HeatScale` | `1` | Now |  |
| `MoneyRoundTo` | `100` | Now | Event money amounts round to this many credits. |
| `PauseOnEvent` | `true` | Next time it shows | Single player: an event dialog pauses the game until the players choose. |

### Factions

Faction roles, hot zones, relay jumps, station prices by heat and map markers (spec 640 to 662).

| Field | Default | Applies | Description |
|---|---|---|---|
| `AllyFaction` | `""` | Now | Spec 640: the faction ID of the corporation's ally (monolith, cabal, imperium, fringe, io). Empty picks one from the galaxy seed. |
| `RivalFaction` | `""` | Now | Spec 640: the faction ID of the corporation's rival. Empty picks one from the galaxy seed. Must differ from the ally. |
| `AllyHeatFactor` | `1.2` | Now | Spec 641: time heat in a system that the corporate ally controls (a hot zone). |
| `AllyMoneyFactor` | `1.2` | Now | Spec 642: mission money of offers that a hot zone gives. |
| `AllyNotorietyFactor` | `1.5` | Now | Spec 642: notoriety gains in a hot zone. Notoriety raises the tech value (spec 19), so the tech gains value faster there. |
| `ShelterReputation` | `500` | Now | Spec 643: reputation with the controlling faction from which it shelters the players (vanilla Friend is 500). |
| `ShelterHeatFactor` | `0.6` | Now | Spec 643: time heat in a system whose controlling faction shelters the players. |
| `RivalFencePremium` | `1.5` | Now | Spec 644: stations of the rival faction pay this times the tech value (fences). Buy-back there costs the same factor more. |
| `RelayWatchedHeatCut` | `0.75` | Now | Spec 650: share of the heat that a relay jump removes when hunters are near that relay at the jump start (0 to 1). |
| `RelayClearHeatCut` | `0.85` | Now | Spec 650: share of the heat that a relay jump removes when no hunter is near that relay at the jump start (0 to 1). |
| `RelayWatchRadius` | `3500` | Now | Spec 650: a hunter within this distance of the relay at the jump start makes the relay watched. |
| `MarkupStartHeat` | `75` | Now | Spec 655: heat from which station goods and services cost more. |
| `MarkupMaxFactor` | `2` | Now | Spec 655: price factor at heat 100. It rises in a straight line from MarkupStartHeat. |
| `PriceHeatStep` | `5` | Now | Spec 655, 656: prices use heat in whole steps of this size, so a trade in flight sees one price. |
| `CrewPriceAtMaxHeat` | `2` | Now | Spec 656: crew hire price factor at heat 100. It rises in a straight line from heat 0. |
| `RefuseHeat` | `90` | Now | Spec 657: heat from which stations can refuse to talk. |
| `RefuseChance` | `0.5` | Now | Spec 657: chance that a station refuses, rolled once for each station and sector. |
| `WatchHeatFactor` | `1.1` | Now | Spec 664: time heat in a system under corporate watch (a neighbor of a system where the Strike stage started). |
| `MapMarkers` | `true` | Now | Spec 660: the galaxy map marks the targets of events and contracts. |

### Friendly

Friendly encounter numbers (spec 1360 and later). Event text, costs and weights are mission content in mod/content (spec 77).

| Field | Default | Applies | Description |
|---|---|---|---|
| `LeaveDelaySeconds` | `5` | Now | Game seconds between a deal and the jump-out of a ship that leaves after it (effect leave, spec 1364). |
| `RiddleHeatKeep` | `0.5` | Now | Riddle ship (spec 1366): heat keeps this share after a right answer. |
| `DebtorMinutes` | `30` | Now | Debtor (spec 1367): game minutes that it follows the players before it pays back the debt. |
| `PayForwardChance` | `0.15` | Now | Pay it forward (spec 1370): chance per qualifying fight (the first time the players are clearly outclassed in a system) that the Wayfarers come. They come at most once per run. |
| `PayForwardOutclassRatio` | `2` | Now | Pay it forward: "clearly outclassed" means enemy strength near the players is at least this many times the players' strength. |
| `PayForwardFightSeconds` | `5` | Now | Pay it forward: an actual fight means a player ship fired, or a near enemy fired and the players lost health, within this many game seconds. Outclassed without a fight (enemies near, nobody shooting) does not roll. |
| `PayForwardRadius` | `3000` | Now | Pay it forward: enemies within this distance of a player ship count for the strength check. |
| `PayForwardCheckSeconds` | `2` | Now | Pay it forward: game seconds between checks. |
| `PayForwardQuietSeconds` | `10` | Now | Pay it forward: game seconds with no enemy near the players before the Wayfarers hail and repair. |
| `PayForwardLeaveSeconds` | `60` | Now | Pay it forward: game seconds after the hail before the Wayfarers leave without an answer. |
| `PayForwardFightMinutes` | `10` | Now | Pay it forward: the longest the Wayfarers fight for the players, in game minutes (their hire time). |
| `ApprenticeMinutes` | `6` | Now | Apprentice (spec 1362): game minutes that it follows the players before it decides. |
| `ApprenticeJoinFights` | `3` | Now | Apprentice: enemy ships that must die near it while it follows, so it joins the fleet. Fewer: it thanks the players and leaves. |
| `ApprenticeWatchRadius` | `2500` | Now | Apprentice: an enemy ship that dies within this distance of the apprentice counts as a fight that it saw. |
| `TroublemakerPay` | `0.25` | Now | Troublemaker (spec 481): the pay for taking them aboard, in event money units (a quarter of a standard mission's pay). |
| `TroublemakerThiefChance` | `0.3` | Now | Troublemaker (spec 482): chance that they are a thief. |
| `TroublemakerTheftFactor` | `2` | Now | Troublemaker (spec 483): a thief steals this many times the pay. |
| `TroublemakerStationDistance` | `300` | Now | Troublemaker (spec 483): a station visit is their ship within this distance of a trade station's hull. |
| `ScientistMinutes` | `10` | Now | Scientist (spec 488): game minutes after joining until the research roll. |
| `ScientistResearchChance` | `0.75` | Now | Scientist (spec 488): chance of a research; else they defect (spec 489). |
| `ScientistCheapestTechs` | `5` | Now | Scientist (spec 488): the research picks at random from this many cheapest techs that the players can research. |
| `ScientistDefectRange` | `500` | Now | Scientist (spec 489): a defector leaves for an AI ship within this distance of their ship's hull. |
| `ScientistStealProcessors` | `5` | Now | Scientist (spec 489): the most processors that a defector takes. |
| `PartnerMinutes` | `10` | Now | Partner (spec 491): game minutes after the scientist's death until the partner comes. |
| `PartnerYieldHealth` | `0.35` | Now | Partner (spec 494): the partner yields below this health. |
| `PartnerInterferenceRange` | `400` | Now | Partner (spec 493): another player ship or ally that fires within this distance of the partner's hull breaks the duel. |
| `PartnerResearchChance` | `0.8` | Now | Partner (spec 496): research chance of the partner who joins (nothing happens on a failed roll). |
| `PartnerRevengeMinutes` | `15` | Now | Partner (spec 495): game minutes after the duel breaks or is declined until the revenge fleet comes. |

### Heat

How fast heat rises, the tech multiplier, the carry-over on a jump and the stage thresholds.

| Field | Default | Applies | Description |
|---|---|---|---|
| `HeatPerGameMinute` | `1.14` | Now | Spec 24: heat per game minute at multiplier 1. About a quarter of a sector's heat comes from time (BALANCE.md). |
| `HeatPerStandardMission` | `1.425` | Now | Spec 25: heat per standard mission fame unit at multiplier 1. A typical mission pays about 3.4 units (kill fame plus reward fame), so it adds about 5.8 heat, and about six missions with the time and contract heat fill a sector. |
| `HeatMultiplierByUnits` | `[0.25, 0.4, 0.52, 0.64, …] (9 items)` | Now | Heat multiplier for each fleet tech count, from 0 units up. A count above the table uses the last entry. |
| `HeatCarryOverFraction` | `0.25` | Now | Share of the heat that stays after a switch to a system where own ships wait, without a jump (0 to 1). Jumps use the Factions heat cuts. |
| `Stages` | `Name=Warning, Heat=40; Name=Hunt, Heat=75; Name=Strike, Heat=100` | Now | Heat stages, ordered by Heat. Hunters.Stages has the response for each stage, matched by Name. The last stage repeats its waves. Warning is above the highest heat that a jump carries in (25), so its scouts always come after arrival. Hunt starts with the station markup (Factions.MarkupStartHeat). |
| `HeatBuyFalloff` | `0.5` | Now | Spec 2230: each recent paid heat cut makes the next one weaker: trust = 1 / (1 + recent buys × this). 0.5: the 2nd cut gives 67 %, the 3rd 50 %, the 4th 40 %. |
| `HeatBuyHalfLifeMinutes` | `20` | Now | Spec 2230: game minutes in which the count of recent paid heat cuts halves (word of the buys fades). |
| `HeatBuyFullHeat` | `60` | Now | Spec 2230: a paid heat cut works fully at this heat or more, and less below it (heat ÷ this): a cold trail needs no cleaning. |
| `HeatBuyCloseBelow` | `0.25` | Now | Spec 2230: paid heat cuts close below this factor (trust × heat share): nobody sells a clean trail to a captain who bought too many. |

### Hunters

| Field | Default | Applies | Description |
|---|---|---|---|
| `Stages` | `Name=Warning, ShipCount=2, TierOffset=0, EarlyScale=0.5; Name=Hunt, ShipCount=3, TierOffset=1; Name=Strike, ShipCount=3, TierOffset=2, EarlyScale=0.67, EarlyTierReduction=1, Waves=3, WaveGapSeconds=45; … (3 entries)` | Next spawned ships | Response for each heat stage, matched to Heat.Stages by Name. The alert text is the string HotCargoUx/Stage{Name}. |
| `StrikeWaveIntervalSeconds` | `180` | Now | While heat stays at 100, the last stage sends a new wave this often (seconds). |
| `SpawnDistanceMin` | `2000` | Next spawned ships |  |
| `SpawnDistanceMax` | `3000` | Next spawned ships |  |
| `WaveArcDegrees` | `40` | Next spawned ships | All ships of one wave arrive from one direction, spread over this arc. |
| `ShipFactions` | `[]` | Next spawned ships | Faction IDs of the built-in ship pool for hunters. Empty means all factions. |
| `ShipTags` | `["combat"]` | Next spawned ships | Built-in ship tags for hunters. A ship needs at least one of them. |
| `ShipNamePrefix` | `"Corporate"` | Next spawned ships | Shown before the ship name, so players can tell hunters from other ships. |
| `MaxLiveHunters` | `12` | Next spawned ships | A wave spawns only enough ships to reach this many live hunters in the system. Keeps repeat strike waves from piling up without end. |
| `VaultTargetFactor` | `3` | Now | Spec 34: a player ship with a Tech Vault part counts this many times more as a target. |
| `MinFuel` | `60` | Next spawned ships | Spec 192: every hunter carries at least this much FTL fuel (hyperium). It drops or can be salvaged when the hunter dies. |
| `RouteTierFloor` | `true` | Next spawned ships | Spec 305: stage responses and strike waves are never below the main route tier of the sector index (start tier + 2 per sector, up to the final sector tier), so a low side system late in the run does not make the hunters weak. Off: the system tier only. |

### Invariants

Spec 990 to 1009: rules that must always hold. A broken rule writes one ERROR line to the log. It never changes the game.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Checks the rules that must always hold and writes an ERROR line to the log when one breaks. It only reads the game. |
| `CheckSeconds` | `1` | Now | Game seconds between two checks of the rules that read the whole system. |
| `SimPhase` | `true` | Now | Checks that only sim ticks and player inputs change the game state, never screen code. A break would desync co-op. |

### Journey

| Field | Default | Applies | Description |
|---|---|---|---|
| `RunSectorCount` | `6` | New runs only | Spec 2550: steps from the start to the Buyer's system, both counted. It sets the size of the run map, its width, its tier ramp and the speed of the lockdown line. New runs only (the galaxy is made once per run); in co-op the galaxy uses the default. |
| `RewardScale` | `1` | Now | Spec 4: mission money and fame × this, on top of the economy difficulty (Fast pays 2× money and 1.5× fame). 1 = vanilla rates. On Fast, six missions a sector pay about twice what a fleet of even power needs to keep up, and about three times with MissionMoneyScale (BALANCE.md, findings 1 and 11). |
| `MissionMoneyScale` | `1.5` | Now | Spec 4: mission money (not fame) × this, on top of RewardScale. It makes up for the salvage cut (spec 1247): missions pay more, so moving on beats salvaging (BALANCE.md, finding 11). Fees, event money and tech prices do not change. |
| `BuyerPriceFactor` | `4` | Now | Spec 7: the Buyer pays tech value × this, and the score values unsold units the same way. |
| `TechCostScale` | `2.5` | Now | Spec 301: blueprint prices × this, so that unlocks stay a choice in a short run. The faction reputation factor applies too. |
| `FinalSectorTier` | `12` | New runs only | Spec 2552: the low tier of the Buyer's system. The tier rises in even steps from 1 at the start. New runs only (the galaxy is made once per run); in co-op the galaxy uses the default. |
| `LineEnabled` | `true` | Now | Spec 2557: the corporate lockdown line on the run map. Off: no system closes. |
| `LineFirstWarningSeconds` | `300` | Now | Spec 2561: game seconds before a choice closes (at the current heat rate) when the first warning comes. |
| `LineLastWarningSeconds` | `60` | Now | Spec 2561: game seconds before a choice closes when the last warning comes. A heat jump over the closing heat gives this warning then, and the choice closes this many seconds later. |
| `ClosedWaveStage` | `"Hunt"` | Now | Spec 2560: the heat stage response (Hunters.Stages) that waits in a closed system when the players jump there. |
| `ClosedWaveDelaySeconds` | `6` | Now | Spec 2560: game seconds after the arrival in a closed system before its hunters attack. |

### Mechanics

Numbers of the mechanics missions (spec 130 to 139). Rules values (part health, asteroid counts, rewards) are in mod/missions/mechanics.

| Field | Default | Applies | Description |
|---|---|---|---|
| `DroneSiegeChance` | `0.5` | Next new system | Spec 131: chance that a system offers each mission. MechanicsArea applies them to the spawner groups before a system generates. |
| `PrototypeChance` | `0.5` | Next new system |  |
| `SunMiningChance` | `0.5` | Next new system |  |
| `TowChance` | `0.5` | Next new system |  |
| `CaptureChance` | `0.5` | Next new system |  |
| `SurveyChance` | `0.5` | Next new system |  |
| `MiningGuardChance` | `0.5` | Next new system |  |
| `ListeningPostChance` | `0.5` | Next new system |  |
| `MiningEscortChance` | `0.5` | Now | Spec 1867: chance that a system offers a Mining Escort. |
| `MiningEscort.SpawnDistanceMin` | `500` | Now | The miner waits this far from the station center, in a random direction. |
| `MiningEscort.SpawnDistanceMax` | `800` | Now | The miner waits this far from the station center, in a random direction. |
| `MiningEscort.OreGoal` | `35` | Now | The most ore the miner must bring back. A smaller hold sets a smaller goal. About 70 s of hyperium mining without help (spec 1870). |
| `MiningEscort.CollectRadius` | `1500` | Now | The miner orders loose ore of its type within this distance of its hull to be collected, also ore that players drop. |
| `MiningEscort.StepSeconds` | `0.5` | Now | Game seconds between two work steps of the miner (move order, salvage and collect orders). |
| `MiningEscort.WaveShares` | `[0.25, 0.65]` | Now | Shares of the goal at which a wave comes, one wave each. |
| `MiningEscort.ShipsBase` | `1` | Now | Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below. |
| `MiningEscort.ShipsPerTier` | `0.15` | Now |  |
| `MiningEscort.MaxLiveShips` | `5` | Now |  |
| `MiningEscort.ShipTierBase` | `-1` | Now | Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax. |
| `MiningEscort.ShipTierPerTier` | `1` | Now |  |
| `MiningEscort.ShipTierMax` | `99` | Now |  |
| `MiningEscort.ShipTags` | `["combat"]` | Now | Built-in ship tags of the wave pool. |
| `Siege.Seconds` | `300` | Now | Guarded seconds needed to complete the mission. |
| `Siege.GuardRadius` | `1500` | Now | Distance from the target within which a human ship keeps the clock running. |
| `Siege.WaveSeconds` | `35` | Now | Guarded seconds between waves. |
| `Siege.FirstWaveSeconds` | `8` | Now | Guarded seconds before the first wave. |
| `Siege.ShipsBase` | `2` | Next spawned ships | Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below. |
| `Siege.ShipsPerTier` | `0.25` | Next spawned ships |  |
| `Siege.MaxLiveShips` | `10` | Next spawned ships |  |
| `Siege.ShipTierBase` | `1` | Next spawned ships | Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax. |
| `Siege.ShipTierPerTier` | `0.2` | Next spawned ships |  |
| `Siege.ShipTierMax` | `3` | Next spawned ships |  |
| `Siege.ShipTags` | `["combat"]` | Next spawned ships | Built-in ship tags of the wave pool. |
| `Siege.TargetFocus` | `0` | Now | Wave ships value the target like a ship with this many times their own firepower, the convoy raider rule (spec 36, Missions.EscortRaiderFocus). So they go for the target, not for the guards. 0: vanilla targeting. |
| `ClaimJumpers.GuardRadius` | `1500` | Now | The barge works only while a ship of the players is within this distance of its hull. |
| `ClaimJumpers.OreGoal` | `60` | Next mission offers | The most ore that the barge must mine. A smaller hold sets a smaller goal (two bays: 80 hyperium or 40 iron). 60 hyperium is about 2 min of mining, 40 iron about 30 s (spec 1870 rates). |
| `ClaimJumpers.WaveShares` | `[0.05, 0.4, 0.75]` | Now | Shares of the ore goal at which a raider wave comes, one wave each. 0 sends a wave as soon as the barge starts. |
| `ClaimJumpers.EdgeGap` | `300` | Next mission offers | The barge waits this far outside the edge of its field until a ship of the players comes. |
| `ClaimJumpers.CollectRadius` | `1500` | Now | The barge collects loose ore of its type within this distance of its hull, also ore that players drop. |
| `ClaimJumpers.StepSeconds` | `0.5` | Now | Game seconds between two work steps of the barge (move, salvage and collect orders). |
| `ClaimJumpers.ShipsBase` | `1` | Next spawned ships | Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below. |
| `ClaimJumpers.ShipsPerTier` | `0.15` | Next spawned ships |  |
| `ClaimJumpers.MaxLiveShips` | `5` | Next spawned ships |  |
| `ClaimJumpers.ShipTierBase` | `-1` | Next spawned ships | Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax. |
| `ClaimJumpers.ShipTierPerTier` | `1` | Next spawned ships |  |
| `ClaimJumpers.ShipTierMax` | `99` | Next spawned ships |  |
| `ClaimJumpers.ShipTags` | `["combat"]` | Next spawned ships | Built-in ship tags of the wave pool. |
| `ClaimJumpers.SpawnDistanceMin` | `1200` | Next spawned ships | Wave ships jump in this far from the barge, inside the radar of a small raider (about 1,800), so the barge is the first ship that they see. Farther out a raider locked on to any other ship in its radar first and kept it (PC runs, 2026-12-01). |
| `ClaimJumpers.SpawnDistanceMax` | `1600` | Next spawned ships | Wave ships jump in this far from the barge, inside the radar of a small raider (about 1,800), so the barge is the first ship that they see. Farther out a raider locked on to any other ship in its radar first and kept it (PC runs, 2026-12-01). |
| `ClaimJumpers.TargetFocus` | `20` | Now | Wave ships value the barge like a ship with this many times their own firepower, the convoy raider rule (spec 36). So they go for the barge, not for the guards. 0: vanilla targeting. |
| `Scan.Seconds` | `180` | Now | Guarded seconds needed to complete the mission. |
| `Scan.GuardRadius` | `1500` | Now | Distance from the target within which a human ship keeps the clock running. |
| `Scan.WaveSeconds` | `45` | Now | Guarded seconds between waves. |
| `Scan.FirstWaveSeconds` | `5` | Now | Guarded seconds before the first wave. |
| `Scan.ShipsBase` | `1` | Next spawned ships | Ships per wave = ShipsBase + ShipsPerTier × mission tier, rounded, capped so that live wave ships stay at MaxLiveShips or below. |
| `Scan.ShipsPerTier` | `0.15` | Next spawned ships |  |
| `Scan.MaxLiveShips` | `6` | Next spawned ships |  |
| `Scan.ShipTierBase` | `-1` | Next spawned ships | Tier of each wave ship = ShipTierBase + ShipTierPerTier × mission tier, rounded, in 1..ShipTierMax. |
| `Scan.ShipTierPerTier` | `1` | Next spawned ships |  |
| `Scan.ShipTierMax` | `99` | Next spawned ships |  |
| `Scan.ShipTags` | `["combat"]` | Next spawned ships | Built-in ship tags of the wave pool. |
| `Scan.TargetFocus` | `0` | Now | Wave ships value the target like a ship with this many times their own firepower, the convoy raider rule (spec 36, Missions.EscortRaiderFocus). So they go for the target, not for the guards. 0: vanilla targeting. |
| `ScanRange` | `3500` | Now | Spec 140: the scan can start within this distance of the hostile base. |
| `IntensivePayBonus` | `0.25` | Now | Spec 140: each intensive scan adds this to the money factor, and the next wave gets extra ships and tiers. |
| `IntensiveExtraShips` | `1` | Next spawned ships |  |
| `IntensiveExtraTier` | `1` | Next spawned ships |  |
| `MaxIntensivePerWave` | `2` | Now |  |
| `DeliveryRadius` | `800` | Now | Spec 1877: a delivered ship (a tow, a repossessed freighter, an escort, the miner) arrives when its hull is this close to the target hull. |
| `SurveyScanSeconds` | `15` | Now | Spec 136: seconds that a ship with a working sensor must stay at each storm marker. |

### Missions

| Field | Default | Applies | Description |
|---|---|---|---|
| `ShadyOfferChance` | `0.5` | Next new system | Spec 38: the chance that a new system has a Discreet Bounty (BALANCE.md, finding 10: 50%, at most every other system). |
| `ShadyRewardFactor` | `2` | Next mission offers |  |
| `ShadyTrapChanceBase` | `0.2` | Now |  |
| `ShadyTrapChancePerHeat` | `0.006` | Now |  |
| `ShadyTrapSurvivalReward` | `0.5` | Next mission offers |  |
| `EscortHeatChange` | `-8` | Next mission offers | Spec 36: heat change when a Convoy Duty completes. Negative: a registered convoy hides the players' trail. |
| `EscortRouteShare` | `0.65` | Next mission offers | Spec 36: Convoy Duty route length, as a share of the distance from the system center to the nearest jump gate. 0.65 gives about 9,000 in a Hot Cargo system. The route stays inside the gate ring, so a long value can drop offers. |
| `EscortAmbushAt` | `0.3` | Now | Spec 36: share of the route that the freighter covers before the raiders ambush it. |
| `EscortAmbushLead` | `1500` | Now | Spec 36, 1889: distance ahead of the freighter, on its route, where the raiders appear. 1,500 so that every raider spawns live: the game's live range (2,500 from a player ship) minus the ambush spread (500, the convoy raiders' DistanceMax), EscortGuardRadius (400) and two hull radii (up to 50 each at tier 12). Raiders that spawn farther away spawn frozen (stasis) and never shoot. |
| `EscortRaiderFocus` | `20` | Now | Spec 36: how much convoy raiders want the freighter. They value it like a ship with this many times their own firepower. Vanilla AI ignores unarmed civilian ships, so without this they fight only the escort. Vanilla Normal AI weighs distance with exponent 1.5 and keeps its target until another scores 6 times higher, so the freighter needs a large value to win over a nearer player ship. |
| `EscortMeetGap` | `300` | Now | Spec 1851: after the accept, the escort stops this far from the hull of the nearest player ship and waits. |
| `EscortCommsMargin` | `50` | Now | Spec 1851: the escort stops at least this far inside the comms circle of the player ship, so the player can call it. |
| `EscortMeetRange` | `3000` | Now | Spec 1851: the waiting escort goes at most this far from where it started. Past it, the players come to the escort. |
| `EscortHailGap` | `800` | Now | Spec 1852: the waiting escort hails when a player ship's hull is this close to its hull. |
| `EscortRehailSeconds` | `60` | Now | Spec 1853: seconds between two hails of a waiting escort while a player ship stays close. |
| `EscortMarkerRadius` | `600` | Now | Spec 1854: radius of the map ring that marks a waiting escort. |
| `EscortGuardRadius` | `400` | Now | Spec 1881, 1888: an escort under way stops and waits alone when no player ship's hull is this close to its hull. 400 is the sight radius of the vanilla small control room: an escort out of the players' sight is out of their protection. Keep it above EscortPaceGap by more than an escort's braking distance (about 100 at speed 80), so the escort does not toggle. |
| `EscortPaceGap` | `260` | Now | Spec 1887, 1888: an escort under way keeps at most this far ahead of the nearest player ship (hull to hull) along its route, so it flies at that ship's speed. A waiting escort goes on only when a player ship's hull is this close. 260 is the median range of the direct-fire weapons of vanilla combat ships of tiers 1 to 6 (lasers 260, cannons 190): the guard's guns reach the escort. |
| `EscortRaidSeconds` | `60` | Now | Spec 1882: game seconds that an escort under way waits alone before raiders find it. |
| `EscortLostSeconds` | `240` | Now | Spec 1883, 1886: game seconds alone after which raiders take an escort. An escort's rules can set their own (the spawner's LostSeconds) to fit the trip. |
| `EscortLostWarnSeconds` | `60` | Now | Spec 1886: the second banner and chat line come this many seconds before raiders take a lone escort. |
| `EscortRaidShips` | `2` | Now | Spec 1882: ships of one raid (scaled for co-op). Live raiders of the same escort count against EscortRaidMaxLive. |
| `EscortRaidMaxLive` | `4` | Now |  |
| `EscortRaidTierOffset` | `-1` | Now | Spec 1882: raid ships have the escort mission's tier plus this, at least 1. |
| `EscortRaidShipTags` | `["combat"]` | Now | Spec 1882: built-in ship tags of the raid pool. |
| `EscortRaidDistanceMin` | `900` | Now | Spec 1882: raid ships jump in this far from the escort's center. Close, so they share its live area. |
| `EscortRaidDistanceMax` | `1300` | Now | Spec 1882: raid ships jump in this far from the escort's center. Close, so they share its live area. |
| `MaydayChance` | `0.35` | Now | Spec 2430: the chance that a mayday is due in a system on arrival, and its delay after the arrival. |
| `MaydayDelaySeconds` | `45` | Now |  |
| `MaydayDistanceMin` | `2000` | Now | Spec 2431: the fight spawns this far from the nearest player ship, so it is live and in sight. |
| `MaydayDistanceMax` | `2400` | Now | Spec 2431: the fight spawns this far from the nearest player ship, so it is live and in sight. |
| `MaydayRaiders` | `2` | Now | Spec 2431: attackers (scaled for co-op), their tier offset to the sector tier, and the ship tags of victim and attackers. |
| `MaydayRaiderTierOffset` | `-1` | Now |  |
| `MaydayVictimTags` | `["trade"]` | Now |  |
| `MaydayRaiderTags` | `["combat"]` | Now |  |
| `MaydayRaiderDistanceMin` | `600` | Now | Spec 2431: the attackers jump in this far from the victim. |
| `MaydayRaiderDistanceMax` | `900` | Now | Spec 2431: the attackers jump in this far from the victim. |
| `MaydayMoneyFactor` | `2` | Now | Spec 2432: the pay, as multiples of the standard money and fame of the tier. |
| `MaydayFameFactor` | `2` | Now |  |
| `LeadSpawnDistanceMin` | `500` | Now | Spec 1891: the Blind Courier waits this far from the station center, in a random direction. |
| `LeadSpawnDistanceMax` | `800` | Now | Spec 1891: the Blind Courier waits this far from the station center, in a random direction. |
| `LeadFollowGap` | `200` | Now | Spec 1892: the courier follows this far behind the hull of the nearest player ship. LeadFollowGap + LeadFollowSlack stays within EscortPaceGap, so the courier starts to follow before it would wait alone (spec 1888). |
| `LeadFollowSlack` | `50` | Now | Spec 1892: the courier's move order follows a moving player ship only past this distance, so it does not re-plan every tick. |
| `LeadAmbushAt` | `0.5` | Now | Spec 1893: the share of the route at which the one ambush comes. |
| `LeadEncounterRange` | `2000` | Now | Spec 1890: encounters within this distance of the straight route count for the jump point pick and the hint. |
| `LeadDestinationClear` | `2000` | Now | Spec 1890: a jump point with a hostile ship this close does not fit. |
| `LeadEncounterShipWeight` | `1` | Now | Spec 1890: weights of a hostile ship, a hostile station, and a nebula cell of LeadNebulaGridStep near the route. |
| `LeadEncounterStationWeight` | `3` | Now |  |
| `LeadEncounterNebulaWeight` | `0.25` | Now |  |
| `LeadNebulaGridStep` | `1000` | Now | Spec 1890: nebulae count on a grid with this step. |
| `LeadAmbushDistanceMin` | `1300` | Now | Spec 1893: ambush ships jump in this far ahead of the courier, toward the jump point. |
| `LeadAmbushDistanceMax` | `1700` | Now | Spec 1893: ambush ships jump in this far ahead of the courier, toward the jump point. |

### Onboarding

How to Play pages and the order of Hot Cargo and vanilla tutorials (spec 720 to 734).

| Field | Default | Applies | Description |
|---|---|---|---|
| `VanillaTutorialDelaySeconds` | `300` | Now | Vanilla tutorials do not show in the first seconds of a run, so the Hot Cargo pages come first. They also wait while a Hot Cargo page is new. 0: they wait only for new Hot Cargo pages. |

### Pursuit

The Pursuit (spec 900 to 949): the director that paces hunter waves and big events.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `!Core.TestHarness.Active` | Now | Off: no ramp, no fleet factor, no scout reports, blockades, outages or hacker. Other areas may still ask the pacer. The default is off in autotest games (spec 943), so each parse of a tunables file (new run, file change, settings request, co-op host values) keeps it off unless the file sets it. A test turns it on with pu_set Enabled true. |
| `EarlyShipFactor` | `0.75` | Next spawned ships | Spec 901: hunter ships of every stage response × this in sector 1. It rises in a straight line to LateShipFactor in the last sector. |
| `LateShipFactor` | `1` | Next spawned ships | Spec 901: hunter ships × this in the last sector of the run (the Buyer). |
| `EarlyIntervalFactor` | `1.5` | Now | Spec 901: the repeat Strike wave interval × this in sector 1, falling in a straight line to LateIntervalFactor in the last sector. |
| `LateIntervalFactor` | `1` | Now | Spec 901: the repeat Strike wave interval × this in the last sector. |
| `FleetReferenceShare` | `1` | Next spawned ships | Spec 902: fleet value per player that counts as even, as a share of the vanilla ship value maximum of the hunter tier. |
| `FleetFactorPerDoubling` | `0.15` | Next spawned ships | Spec 902: hunter ships change by this share for each doubling (or halving) of the fleet value against the reference. |
| `FleetFactorMax` | `0.15` | Next spawned ships | Spec 902: the fleet factor stays within 1 ± this. |
| `MinEventGapSeconds` | `300` | Now | Spec 905: game seconds between the starts of any two big events. |
| `Events` | `Kind=PacedKinds.Blockade, MaxPerRun=2, MinGapSeconds=1200; Kind=PacedKinds.Outage, MaxPerRun=2, MinGapSeconds=1200; Kind=PacedKinds.Hacker, MaxPerRun=1, MinGapSeconds=0; … (8 entries)` | Now | Spec 905: the big event kinds, each with a run limit and a gap. A kind that is not in this list is an error. |
| `ScoutStage` | `"Warning"` | Now | Spec 910: the heat stage whose first ship can be a reporting scout. |
| `ScoutChance` | `0.5` | Now | Spec 910: chance that the first ship of the scout stage flies to report instead of hunting. |
| `ScoutRelayRadius` | `400` | Now | Spec 912: the scout reports when it is this close to its relay (center to center). |
| `ScoutReportHeat` | `15` | Now | Spec 912: heat that an escaped scout report adds. |
| `BlockadeStages` | `["Hunt", "Strike"]` | Now | Spec 915: heat stages whose hunters can park at a relay instead of hunting. |
| `BlockadeChance` | `0.5` | Now | Spec 915: chance of a blockade when such a stage starts and the pacer allows it. |
| `BlockadeParkRadius` | `600` | Now | Spec 916: blockade ships park within this distance of the relay. |
| `BlockadeAggroRange` | `2200` | Now | Spec 917: a blockade ship chases when a human ship comes this close (edge to edge), or when it takes damage. |
| `OutageMinSector` | `2` | Next new system | Spec 920: first sector that rolls a natural outage. |
| `OutageChance` | `0.5` | Next new system | Spec 920: chance of a natural outage in each new system from OutageMinSector to the sector before the last one. |
| `OutageDelayMin` | `90` | Next new system | Spec 920: a natural outage starts this many game seconds after arrival, at the earliest. |
| `OutageDelayMax` | `480` | Next new system | Spec 920: a natural outage starts this many game seconds after arrival, at the latest. |
| `OutageSeconds` | `120` | Next time it shows | Spec 921: game seconds of a natural outage. |
| `HackerMinSector` | `2` | Next new system | Spec 930: first sector where the hacker can come. |
| `HackerChance` | `0.25` | Next new system | Spec 930: chance that the hacker comes in a new system (the pacer limits it too). |
| `HackerDelayMin` | `60` | Next new system | Spec 930: the hacker comes this many game seconds after arrival, at the earliest. |
| `HackerDelayMax` | `300` | Next new system | Spec 930: the hacker comes this many game seconds after arrival, at the latest. |
| `HackerStaySeconds` | `180` | Now | Spec 932: the hacker leaves this many game seconds after his hail (or after his arrival, if he cannot hail). |
| `HackerOutageSeconds` | `240` | Next time it shows | Spec 931: the outage that the hacker sells, in game seconds. |
| `HackerPriceShare` | `0.5` | Now | Spec 931: the hacker price as a share of the vanilla ship value maximum of the hunter tier. |
| `HackerPriceRoundTo` | `1000` | Now | Spec 931: the hacker price is rounded to this many credits. |

### Relays

Relay lockdowns (spec 950 to 969).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 950: relay lockdowns can happen. |
| `ChancePerSystem` | `0.15` | Next new system | Spec 951: chance that a system next to the players' system gets a lockdown, rolled once for each system. |
| `MinSector` | `2` | Next new system | Spec 951: the first sector index that can hold a lockdown. |
| `ClosedWeight` | `1` | Next new system | Spec 952: weight of a closed relay in the kind roll. |
| `FeeWeight` | `1` | Next new system | Spec 952: weight of a relay fee in the kind roll. |
| `PiratesWeight` | `1` | Next new system | Spec 952: weight of a pirate guard in the kind roll. |
| `ClosedSeconds` | `420` | Now | Spec 955: game seconds after arrival at which a closed relay opens again. 0 keeps it closed for the visit. |
| `FeeUnits` | `0.6` | Now | Spec 956: the relay fee, in event money units (one unit is about one standard mission's pay). |
| `FeePerHeat` | `0.006` | Now | Spec 956: the fee grows by this many money units for each heat point. The corporation asks the faction to squeeze you. |
| `BribeUnits` | `1.2` | Now | Spec 958: the pirates' price, in event money units. |
| `BribeMinShare` | `0.5` | Now | Spec 958: an offer of this share of the price or less always fails. The chance rises in a straight line to 1 at the full price. |
| `BribeResourceRate` | `0.8` | Now | Spec 958: resources count at this share of their station buy price in a bribe. |
| `BribeResourceKinds` | `3` | Now | Spec 958: the most resource kinds that a bribe page offers (the ones the fleet holds most value of). |

### RunModes

Run modes: difficulty pressure (spec 680 to 684) and the Strike music (688).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Combat` | `Level=no_death, HeatRate=0.8, HunterShips=0.67, HunterTiers=-1; Level=easy; Level=normal, HeatRate=1.1; … (5 entries)` | Now | Spec 680: pressure factors for each vanilla combat difficulty level. The rows of the career's combat, economy and crew levels multiply (HunterTiers add). A level without a row counts as 1. The vanilla defaults (Easy, Fast, Standard) stay at 1, because the balance numbers use them. |
| `Economy` | `Level=free_build; Level=fast; Level=normal, ContractFees=1.2, TechValue=0.9; Level=slow, ContractFees=1.4, TechValue=0.8` | Now | Spec 680: pressure factors for each vanilla economic difficulty level. |
| `Crew` | `Level=max, HeatRate=0.9; Level=plentiful, HeatRate=0.95; Level=standard; Level=scarce, HeatRate=1.1` | Now | Spec 680: pressure factors for each vanilla crew scarcity level. |
| `StrikeMusic` | `true` | Now | Spec 688: during the last heat stage (Strike), the music plays its battle layers. Off: vanilla music. |

### Scavenge

Scavenging (spec 1330 to 1359): ships that collect old wrecks and loose resources.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 1330: scavenging can happen. Off: no ship scavenges and no ages are kept. |
| `CooldownSeconds` | `90` | Now | Spec 1331: game seconds after the first check that saw a wreck or a loose resource before a scavenger takes it. At least 60. |
| `CheckSeconds` | `2` | Now | Spec 1332: game seconds between two age checks. |
| `SearchRange` | `4000` | Now | Spec 1333: a scavenger takes targets up to this edge distance from its hull. |
| `WorkDistance` | `80` | Now | Spec 1334: the gap that the scavenger's mining laser (or, without one, its hull) keeps outside the wreck's bounding circle. |
| `SalvageJobs` | `4` | Now | Spec 1334: at most this many open salvage orders on the wreck at a time. |
| `FullFraction` | `0.9` | Now | Spec 1336: a scavenger with this storage bay fill or more stops collecting and goes to sell. |
| `FactionsScavenge` | `true` | Now | Spec 1350: ships of the vanilla factions scavenge when idle, and sell what they collected. |
| `PiratesScavenge` | `true` | Now | Spec 1351: pirates (every side that is not a faction or the scavengers) scavenge when idle, while they have room. They keep the loot. |
| `FactionEnabled` | `true` | Now | Spec 1343: scavenger ships arrive in systems. Off: no new scavenger arrives; the ones in the system stay. |
| `MaxPerSystem` | `2` | Now | Spec 1343: at most this many live scavengers in a system. |
| `SpawnCheckSeconds` | `60` | Now | Spec 1343: game seconds between two arrival rolls. |
| `SpawnChance` | `0.35` | Now | Spec 1343: chance that a scavenger arrives at an arrival roll, while the system has room for one. |
| `SpawnDistanceMin` | `3000` | Now | Spec 1343: a scavenger arrives this far from the players' first ship (center distance), and at least SpawnDistanceMin from every station. |
| `SpawnDistanceMax` | `7000` | Now | Spec 1343: a scavenger arrives this far from the players' first ship (center distance), and at least SpawnDistanceMin from every station. |
| `ProvokedSeconds` | `300` | Now | Spec 1341: game seconds that the scavengers stay hostile to the players after a player hit a scavenger. Each hit starts it again. |
| `FleeRange` | `3000` | Now | Spec 1344: enemies within this edge distance count as threats. |
| `ApproachSpeed` | `15` | Now | Spec 1344: a threat that flies toward the scavenger at this speed or faster (world units per second) comes its way. |
| `SafeDistance` | `2500` | Now | Spec 1344: a fleeing scavenger stops when no threat comes its way and the nearest threat is this far (edge distance). |
| `StrongerRatio` | `2` | Now | Spec 1344: a scavenger with this many times the firepower of the threats, or more, is clearly stronger and does not flee. |

### Settle

Missions left behind (spec 2700 to 2719).

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 2700: missions of a past sector of the run map end as abandoned when the players move on. Off: they stay in the log. |
| `NewsDelaySeconds` | `120` | Next time it shows | Spec 2703: game seconds after the abandon until the news of a guard job or another client job comes. |
| `GuardReputation` | `1` | Now | Spec 2703: reputation that the client of a guard job left behind takes away, in standard mission reputation at the sector tier. |
| `GuardEnemyReputation` | `0.5` | Now | Spec 2703: reputation that the enemy of that client gives, in the same units. The corporate ally and the corporate rival (spec 640) are each other's enemy. 0 turns it off. |
| `JobReputation` | `0.25` | Now | Spec 2703: reputation that the client of another job left behind takes away, in standard mission reputation at the sector tier. |
| `LatePayChanceMin` | `0.65` | Now | Spec 2705: late pay chance at the lowest standing score. |
| `LatePayChanceMax` | `0.85` | Now | Spec 2705: late pay chance at the highest standing score. |
| `LatePayShareMin` | `0.5` | Now | Spec 2705: share of the reward that a late pay gives at the lowest standing score. |
| `LatePayShareMax` | `0.8` | Now | Spec 2705: share of the reward that a late pay gives at the highest standing score. |
| `LatePayHeatWeight` | `0.25` | Now | Spec 2705: the standing score drops by this at heat 100 (in a straight line from heat 0). A hot crew is a risk to pay. |
| `LatePayRange` | `3000` | Now | Spec 2704: a human ship this close to a station of the client (center to center) brings the late pay roll. |
| `LatePayRoundTo` | `500` | Now | Spec 2705: late pay is rounded to a multiple of this. |

### SharedChoice

Co-op shared choices: the vote timeout and the hover markers (live reload).

| Field | Default | Applies | Description |
|---|---|---|---|
| `VoteTimeoutSeconds` | `30` | Now | Vote mode: game seconds after the first vote on a page before the choice with the most votes wins. 0 turns the timeout off. |
| `PresenceSendSeconds` | `0.15` | Now | Real seconds between two hover updates that one machine sends, at least. Lower is smoother and sends more. |
| `PresenceExpirySeconds` | `3` | Now | Real seconds without an update from a player before that player's hover marker goes away. |
| `ListenLingerSeconds` | `4` | Now | Real seconds that a listen window stays open after the speaker closed the channel, so the listener sees the result. |

### ShipAi

Player ship tactics (spec 400 to 412). The rows themselves live on each ship, not here.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Off: no ship runs its tactics. The rows stay on the ships and in saved designs. |
| `TickSeconds` | `1` | Now | Game seconds between two evaluations of a ship's rows. |
| `KiteRangeFraction` | `0.9` | Now | Kite: hold the target at this fraction of the longest weapon range, edge to edge. |
| `CloseInDistance` | `100` | Now | Close in: edge-to-edge distance to the target. |
| `RetreatDistance` | `2000` | Now | Retreat and repair, flee: the edge distance from the nearest enemy that the ship runs to. Retreat stops there. |
| `AllyHelpRadius` | `2000` | Now | Spec 401, 402: "an ally under attack", "the enemy that attacks an ally" and the ally part of "the enemy that attacks a ship with a Tech Vault" count only allies within this edge distance of the ship, or of its guard target when it has a Guard row. A large value (20000) gives the old reach: any ally in the system. |
| `HoldTolerance` | `150` | Now | Hold position: the ship goes back to its spot when it drifts further than this. |
| `HysteresisMargin` | `0.03` | Now | Anti-flicker: a threshold condition that holds keeps holding until its value passes the threshold by this much. Percent conditions: this × 100 points. Distance and seconds conditions: this fraction of the threshold. 0 turns it off. |
| `MinHoldSeconds` | `2` | Now | Anti-flicker: a threshold condition keeps a new value at least this many game seconds. |
| `CollectDistance` | `150` | Now | Collect tech: the ship flies to the nearest tech crate until its hull is this close to the crate. |
| `DisruptorParts` | `["cosmoteer.disruptor", "cosmoteer.ion_beam_emitter", "cosmoteer.ion_beam_prism", …] (3 items)` | Now | "Fire: disruptors" uses the weapons of these parts. Limit: no rule marks a weapon as a disruptor, so this list names them. Revisit if the game rules gain such a flag. |
| `DisruptorAmmo` | `["missile_part_emp"]` | Now | "Fire: disruptors" also uses weapons whose part stores one of these resources (missile launchers set to EMP missiles). |
| `Log` | `false` | Now | Writes each tactics decision change to hot_cargo_log.txt. |

### Stash

The timed stash (spec 970 to 989).

| Field | Default | Applies | Description |
|---|---|---|---|
| `OfferChance` | `0.5` | Next new system | Spec 970: chance that a system offers a stash rumour at a trade station. |
| `FoundFirstBase` | `0.1` | Now | Spec 971: chance that the corporation found the stash first, at the moment of the offer. |
| `FoundFirstPerMinute` | `0.04` | Now | Spec 971: the found-first chance grows by this much for each game minute after the offer. |
| `FoundFirstMax` | `0.9` | Now | Spec 971: the found-first chance never goes above this. |
| `EmptyWeight` | `1` | Now | Spec 972: weight of an empty stash among the found-first stashes. The ambush has AmbushWeight. |
| `AmbushWeight` | `1` | Now | Spec 972: weight of an ambush among the found-first stashes. The empty stash has EmptyWeight. |
| `LootTechChance` | `0.5` | Now | Spec 973: chance that the stash also holds tech. |
| `LootTechUnits` | `1` | Now | Spec 973: tech units in a stash that holds tech. They float as a crate beside the cache. |

### Storyteller

The storyteller (spec 1720 to 1731): hunter pressure adapts to the run's losses.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `!Core.TestHarness.Active` | Now | Spec 1720. Off: the pressure is 1. The default is off in autotest games, like the Pursuit (spec 943); a test turns it on with story_set Enabled true. |
| `AllFightsEnabled` | `true` | Now | Spec 1732: the pressure also scales the fights that are not hunter waves (rules spawns, mechanics waves, thieves, police). |
| `AdaptMin` | `-30` | Now | Spec 1721, 1724: the lowest adapt minutes; the pressure there is PressureMin. |
| `AdaptMax` | `60` | Now | Spec 1721, 1724: the highest adapt minutes; the pressure there is PressureMax. |
| `PressureMin` | `0.85` | Now | Spec 1724: the pressure at AdaptMin. |
| `PressureMax` | `1.25` | Now | Spec 1724: the pressure at AdaptMax. |
| `AdaptPerMinute` | `1` | Now | Spec 1722: adapt minutes added per game minute (not above 0 in sector 1). |
| `AdaptLossShip` | `20` | Now | Spec 1723: adapt minutes taken for each lost human ship. |
| `AdaptLossCrew` | `1` | Now | Spec 1723: adapt minutes taken for each killed crew member of a human ship. |
| `CombinedMin` | `0.75` | Now | Spec 1726: the fleet factor × the pressure stays at or above this. |
| `CombinedMax` | `1.4` | Now | Spec 1726: the fleet factor × the pressure stays at or below this. |
| `Impact` | `Level=no_death, Impact=1; Level=easy, Impact=1; Level=normal, Impact=0.9; Level=hard, Impact=0.7; Level=very_hard, Impact=0.5` | Now | Spec 1725: the impact for each vanilla combat difficulty level (0 to 1). A level without an entry counts as 1. |

### Tactics

Spec 43-49 and 360-369. Each tactic has an on/off switch and a minimum stage: a Heat.Stages name, or "" for no minimum. The minimum stage applies to the hunter AI only: a hunter tactic works only while the current system has started it.

| Field | Default | Applies | Description |
|---|---|---|---|
| `KiteEnabled` | `true` | Now |  |
| `KiteMinStage` | `""` | Now |  |
| `KiteRangeFraction` | `0.9` | Now | A kiting ship holds its nearest edge at this fraction of its longest weapon range from the target's edge. |
| `PincerEnabled` | `true` | Now |  |
| `PincerMinStage` | `""` | Now |  |
| `PincerAngleDegrees` | `120` | Now | Angle between the attack sides of two hunters on the same target. Capped at 360 / group size. |
| `DisableEnabled` | `true` | Now |  |
| `DisableMinStage` | `"Hunt"` | Now |  |
| `DisableSwitchFactor` | `1.5` | Now | The current weapon or thruster target stays until another one is this many times closer. |
| `FallBackEnabled` | `true` | Now |  |
| `FallBackMinStage` | `""` | Now |  |
| `FallBackHealthFraction` | `0.35` | Now | A ship falls back below this health fraction (built value over blueprint value). |
| `FallBackRecoverFraction` | `0.6` | Now | A ship returns at this health fraction, or after FallBackMaxSeconds. |
| `FallBackMaxSeconds` | `45` | Now |  |
| `FallBackDistance` | `1500` | Now | Distance that a ship flies away from the nearest player ship before it repairs. |
| `FallBackResupplyEnabled` | `true` | Next time it shows | A ship that falls back picks where it repairs (spec 1305): behind a rock, next to a faction mate that holds the resources, or at a friendly station. Off: it always flies FallBackDistance away and repairs with what it has. |
| `FallBackTripSeconds` | `180` | Now | Time limit of a fall back to a faction mate or a station. Cover and away use FallBackMaxSeconds. |
| `FallBackCrewFraction` | `0.5` | Next time it shows | A ship with less crew than this fraction of its crew places goes to a station for crew. |
| `FallBackArriveDistance` | `100` | Now | A ship within this distance of its cover spot holds there and repairs. |
| `FallBackPoolRange` | `3000` | Next time it shows | A falling back ship that lacks resources goes to a faction mate within this edge-to-edge distance that holds them (spec 1307). |
| `FactionPoolEnabled` | `true` | Now | AI ships of one faction share construction resources within the vanilla pool range (400) and help each other build, like the ships of one player (spec 1307). Players are not affected. |
| `FallBackDockGap` | `150` | Now | A ship stops this far from the hull of a faction mate or a station. Must stay under the vanilla transfer distance (400). |
| `FallBackStationRepairsPerTick` | `2` | Now | A friendly station repairs a docked ship this many damaged or destroyed parts per AI check, at once and for free. |
| `RepairCombatHoldEnabled` | `true` | Now | An AI ship in combat (an enemy within the combat difficulty's no-build radius fired within its no-build time) cancels its queued repairs and starts none, except in cover behind its rock or at its station (spec 1317). |
| `BaitEnabled` | `true` | Now |  |
| `BaitMinStage` | `"Strike"` | Now |  |
| `BaitCloseDistance` | `150` | Now | The bait closes to this edge-to-edge distance from the target. |
| `BaitApproachSeconds` | `20` | Now | The bait pulls back after this time, even if it did not get close. |
| `BaitPullBackSeconds` | `12` | Now | The bait stays near the group this long, then comes close again. |
| `TeamEnabled` | `true` | Now |  |
| `TeamMinStage` | `""` | Now |  |
| `TeamRadius` | `2500` | Now | Allies with the Team trait within this distance of a ship form its team. |
| `TeamFlankDegrees` | `90` | Now | Flankers attack from this many degrees left or right of the side where the tank attacks. |
| `CoverEnabled` | `true` | Now |  |
| `CoverMinStage` | `""` | Now |  |
| `CoverSearchRange` | `2000` | Now | A ship looks for rocks to hide behind within this distance of itself. |
| `CoverEngageRange` | `1500` | Now | The cover cycle runs only while the target is within this edge-to-edge distance. |
| `CoverMinRockFactor` | `0.5` | Now | A rock gives cover only when its radius is at least this fraction of the ship's radius. |
| `CoverGap` | `30` | Now | Space between the rock and the hiding ship. |
| `CoverPeekSeconds` | `8` | Now |  |
| `CoverHideSeconds` | `6` | Now |  |
| `BrawlEnabled` | `true` | Now |  |
| `BrawlMinStage` | `""` | Now |  |
| `BrawlRangeFraction` | `0.5` | Now | Brawlers and team tanks close to this fraction of their longest weapon range, edge to edge. |
| `PersonalitiesEnabled` | `true` | Now | On: every hostile ship uses the traits that its personality and build choose. Off: hunters use every tactic (spec 43-48) and the vanilla AIs use none. |
| `PersonalityThreshold` | `0.45` | Now | A trait is on when its jittered weight × build fit is at least this. |
| `PersonalitiesOff` | `[]` | Now | Personality names that are switched off. A ship rolls only among the others of its group. |
| `ProfileRefreshSeconds` | `10` | Now | A ship measures its build again after this long (damage changes it). |
| `Profile.AccelHeavy` | `20` | Now | At or below this acceleration a ship is heavy: agility 0, it never kites or baits. |
| `Profile.AccelAgile` | `50` | Now |  |
| `Profile.TurnSlow` | `0.5` | Now |  |
| `Profile.TurnFast` | `4` | Now |  |
| `Profile.RangeShort` | `220` | Now |  |
| `Profile.RangeLong` | `600` | Now |  |
| `Profile.ArmorLight` | `0.15` | Now | Armor cells over all part cells: armor score 0 at ArmorLight, 1 at ArmorHeavy. |
| `Profile.ArmorHeavy` | `0.45` | Now |  |
| `Profile.ShieldsPerRadiusFull` | `0.25` | Now | Shield parts per unit of radius for a full shield score. |
| `Profile.RadiusSmall` | `8` | Now |  |
| `Profile.RadiusLarge` | `35` | Now |  |
| `Personalities` | `DefaultPersonalities()` | Now |  |
| `WeakSideEnabled` | `true` | Now | On: ships keep their strong side to the threat when they fly away or reposition, and a weak back or no guarded side blocks kite and bait. |
| `VulnerableParts` | `["command", "reactor", "yarden_zamir.tech_vault"]` | Now | Part categories that a ship protects: its control rooms, reactors and the tech vault. Part IDs count as categories. |
| `WeakSideCover` | `4` | Now | A side is weak when a protected part has less cover than this toward it. One part cell gives 1, one armor cell ArmorCoverWeight. |
| `ArmorCoverWeight` | `3` | Now | Cover of one armor cell between a protected part and the hull edge. Other part cells give 1. Damage lowers both. |
| `WeaponSideWeight` | `1` | Now | Score of each weapon that can fire toward a side, when the ship picks the side to turn toward a threat. |
| `FleeEnabled` | `true` | Now |  |
| `FleeOnVanilla` | `true` | Now |  |
| `FleeHealthFraction` | `0.25` | Now | A ship below this health fraction rolls FleeChance once to flee. A ship without offensive weapons always flees. |
| `FleeChance` | `0.5` | Now |  |
| `FleeDistance` | `1500` | Now | A fleeing ship keeps at least this edge-to-edge distance from the nearest enemy. |
| `FleeJumpSeconds` | `25` | Now | A fleeing hunter jumps out of the system this long after it starts to flee. |
| `FleeRecoverFraction` | `0.6` | Now | A fleeing vanilla ship repairs when clear and fights again at this health fraction, if it has weapons. |
| `CallEnabled` | `true` | Now |  |
| `CallOnVanilla` | `true` | Now |  |
| `CallSeconds` | `22` | Next time it shows | A call for help takes this long before allies answer. One disruptor, EMP or ion beam hit stops it. Long enough that the players can jam the caller or kill it. |
| `CallInterceptSeconds` | `30` | Next time it shows | A call takes this long instead of CallSeconds when, at its start, a human enemy ship has a CallInterceptParts part whose radar range reaches the caller (spec 1300). |
| `CallInterceptParts` | `["cosmoteer.sensor_array"]` | Next time it shows | Part IDs that intercept a call early when their radar range reaches the caller: the call takes CallInterceptSeconds. |
| `CallRange` | `6000` | Now | Allies within this distance of the caller hear the call. |
| `CallSightMargin` | `200` | Now | A ship calls when the players first see it, or when a human ship comes this much closer than "in its sight" would need (sight radius + this margin, spec 196). 0: only real sight. A radar blip alone never starts a call. |
| `CallCooldownSeconds` | `60` | Now | A ship that called, was stopped or answered a call does not call again for this long. |
| `CallAssistSeconds` | `60` | Now | An ally that answered a call hunts the caller's target for this long. |
| `CallDamageTrigger` | `0.02` | Now | A ship that loses this health fraction between two AI checks took damage, and calls. |
| `CallBlockedInNebulas` | `["ion_storm", "electron"]` | Now | Nebula types that block calls: a caller or listener inside one at CallStormStrength or more cannot call or hear. |
| `CallStormStrength` | `0.5` | Now |  |
| `CallInterruptParts` | `["cosmoteer.ion_beam_emitter", "cosmoteer.ion_beam_prism"]` | Now | Part IDs whose damage stops a call. Any hit that drains battery power (disruptors, EMP missiles) stops a call too. |
| `FocusEnabled` | `true` | Now |  |
| `FocusOnVanilla` | `true` | Now |  |
| `FocusWeakFactor` | `1.5` | Now | Attack value of a target × (1 + FocusWeakFactor × its lost health fraction). Higher focuses fire on weakened ships more. |
| `RegroupEnabled` | `true` | Now |  |
| `RegroupOnVanilla` | `true` | Now |  |
| `RegroupFirepowerRatio` | `0.75` | Now | A ship with less than this fraction of its target's firepower waits for allies before it attacks. |
| `RegroupRadius` | `1200` | Now | Allies within this distance count as close. |
| `RegroupSearchRange` | `5000` | Now | Only allies within this distance count as cover. Allies further away do not make the ship wait. |
| `RegroupMinGroup` | `2` | Now | The ship attacks once this many ships (itself included) are close, or all its allies are. |
| `RegroupMaxSeconds` | `25` | Now | The ship attacks anyway after this long, and does not regroup again for the same time. |
| `CounterKiteEnabled` | `true` | Now |  |
| `CounterKiteOnVanilla` | `true` | Now |  |
| `KiteReadSeconds` | `20` | Now | A ship that stays outranged this long and loses KiteReadLoss of its health in that time is kited. |
| `KiteReadLoss` | `0.03` | Now | Health fraction (as in requirement 47) that a ship loses in KiteReadSeconds before it counts as kited. |
| `CloseInAgility` | `0.5` | Now | A kited ship with this agility score or more closes in (with the Brawl or Pincer trait, or without personalities). |
| `CloseInSeconds` | `15` | Now | A close in that did not shrink the gap by CloseInGain of its start within this long becomes a break off. |
| `CloseInGain` | `0.2` | Now |  |
| `BreakOffMargin` | `600` | Now | A ship that breaks off holds this far outside the kiter's longest weapon range, edge to edge. |
| `AnvilNebulas` | `["electron", "cloudy"]` | Now | Nebula types that the attackers of a kiter push it into. Electron slows ships and blocks jumps; cloudy cuts sight. |
| `AnvilNebulaRange` | `4000` | Now | The attackers look for those nebulas up to this far from the kiter's center. |
| `AnvilNebulaStrength` | `0.5` | Now | A point counts as inside a nebula at this strength or more (0 to 1). |
| `AnvilSpreadDegrees` | `45` | Now | Attackers on the far side from a nebula spread this many degrees apart. |
| `AnvilMemorySeconds` | `60` | Now | A target counts as a kiter for this long after an ally was last kited by it. |
| `LearnEnabled` | `true` | Now |  |
| `HabitSampleSeconds` | `2` | Now | A ship samples its part health by kind this often while a player ship is on its radar. |
| `FocusShare` | `0.5` | Now | A part focus needs this share of the lost part health in one kind, and FocusMinLoss of the full part health in all. |
| `FocusMinLoss` | `0.05` | Now |  |
| `ReportJumps` | `2` | Now | A report of a group fades when it is this many jumps old. |
| `PreparedKiteReadSeconds` | `8` | Now | Ships of a group with a kite report read a kite after this long instead of KiteReadSeconds. |
| `CloudEdgeMargin` | `300` | Now | Ships of a group with a cloud report hold this far outside the nebula of their target, on the line to it. |
| `CloudEdgeStep` | `200` | Now | The nebula edge search steps this far along the line from the target. |
| `TraderFleeStopFactor` | `1.75` | Now | A fleeing trade ship keeps fleeing while an enemy is within its radar radius × this. It starts to flee at the radar radius, as in vanilla. 1: vanilla (it stops at the radar radius and turns back). |
| `FirepowerWeaponCap` | `8000` | Now | Hot Cargo firepower counts each weapon at most this much. The highest fixed vanilla rating is 7,500 (resonance beam); a missile launcher rates at the damage of its current missile, up to 50,000. |

### Tech

| Field | Default | Applies | Description |
|---|---|---|---|
| `StartingTechUnits` | `8` | New runs only | Spec 17, 1541: stolen tech units of a new run. The vaults that a starter ship needs come from it: StartingTechUnits / units per vault, rounded up. |
| `StartingResearch` | `["cosmoteer.hyperdrive_small"]` | New runs only | Spec 1015: research (career tech IDs) that a new run starts with. Default: the small FTL drive. |
| `TechShipFraction` | `0.25` | Now | Spec 19: tech value in fractions of the highest ship value of the peak tier (vanilla TierValueMaximums). Defaults: 0.25 of a ship at the start, about 0.5 mid-run, 0.8 at the Buyer of a 6-step run (BALANCE.md, finding 12), so 2 units buy a full ship of the tier. |
| `TechShipFractionPerGameHour` | `0.14` | Now |  |
| `TechShipFractionPer100Notoriety` | `0.07` | Now |  |
| `PriceStepMinutes` | `1` | Now | The price changes in steps of this many game minutes, so that a sale in flight sees the same price on all clients. |
| `NotorietyStep` | `5` | Now | The price changes in steps of this much notoriety, for the same reason. |
| `BuyBackFactor` | `1.5` | Now | Station buy-back price = sell price × this factor. Must be above 1 to stop a sell-and-buy-back money loop. |
| `LossGraceSeconds` | `180` | Now | Spec 12, 443: game seconds of the loss timer. When the fleet holds no tech, the players have this long to get tech back. |
| `VaultTechLossChance` | `0.1` | Now | Spec 445: chance that a destroyed vault burns its tech instead of dropping it as crates. |
| `HunterGrabChance` | `0.8` | Now | Spec 446: chance that a hunter goes for a tech crate it sees. Rolled once for each hunter and crate. |
| `HunterGrabRange` | `3000` | Now | Spec 446: hunters see tech crates within this distance. |
| `HunterGrabReach` | `40` | Now | Spec 446: a hunter takes a crate within this distance of its hull. |
| `TechMarkers` | `true` | Now | Spec 444: map markers for tech in the system (tech held on ship blips, crates in space). |
| `DecaySeconds` | `360` | Now | Spec 1547: game seconds that tech lasts outside a vault (normal storage, crew hands). Then it breaks down in air and heat. 0 turns decay off. |
| `DecayInVault` | `Pause` | Now | Spec 1548: what a vault does to the decay of tech that comes back into it. Pause: the decay stops and goes on later. Reset: the tech recovers fully. |

### Telemetry

Telemetry switches (TELEMETRY.md). Telemetry reads game state only and never changes the simulation, so these values can differ between co-op machines without a desync.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Master switch. Off: no file, no events. |
| `NoteKey` | `BackslashPipe` | Now | Spec 1984: the key that opens a playtest note: type a short note, Enter saves it (with a screenshot where the platform can), Escape cancels. The default, backslash, has no vanilla binding. |
| `Run` | `true` | Now | run.*, system.*: session, new run, load, save, jump, system entry, win, loss, quit. |
| `Heat` | `true` | Now | heat.*: every heat change with its source, stage starts, strike waves, heat accrual sums. |
| `Tech` | `true` | Now | tech.*: fleet tech count changes with a cause, tech value steps, vault hits. |
| `Economy` | `true` | Now | econ.*: money and fame changes with a source, reputation, station trades with prices. |
| `Missions` | `true` | Now | mission.*: offers, accepts with contract terms, results with time to finish, positions of mission objects. |
| `Story` | `true` | Now | event.*: event pages shown and choices with the rolled outcome. Chain calls come through Trace. |
| `Combat` | `true` | Now | combat.*: ship spawns, census at system entry, derelict and captured ships, damage sums. |
| `Ai` | `true` | Now | ai.*: AI strategy and tactics module switches per ship (rate limited) and module activity sums. |
| `Snapshots` | `true` | Now | snap: a full run state summary every SnapshotSeconds. |
| `Perf` | `true` | Now | perf: frame time, sim tick time, GC, memory and telemetry overhead every PerfSeconds. |
| `Coop` | `true` | Now | mp.*: player count changes and desyncs. |
| `Log` | `true` | Now | log: a copy of every hot_cargo_log.txt line, with the event context. |
| `Trace` | `true` | Now | trace: calls of the methods in Trace, with their arguments, result and duration. |
| `Diplomacy` | `true` | Now | dip.*: hails, surrender demands and offers, hail choices with their odds, price and result. |
| `SnapshotSeconds` | `30` | Now | Game seconds between two snapshots. |
| `PerfSeconds` | `10` | Now | Real seconds between two perf events. |
| `AccrualSeconds` | `5` | Now | Game seconds over which continuous heat (time, trail) and combat damage are summed into one event. |
| `ScanSeconds` | `5` | Now | Game seconds between two scans for new mission offers and ships that spawned into stasis. |
| `FightGapSeconds` | `90` | Now | Game seconds without damage to the players or their enemies that end a fight (combat.fight). |
| `TravelMinDistance` | `1500` | Now | A player ship with a move order to a point at least this far away travels (time use, spec 1761). |
| `AiSwitchMinSeconds` | `3` | Now | A ship logs at most one AI module switch per this many game seconds. |
| `AiEventsPerMinute` | `600` | Now | At most this many AI switch events per real minute, over all ships. The sums in snapshots count every switch. |
| `CallerLookupsPerSecond` | `50` | Now | At most this many stack walks per real second to find the caller of a money or heat change. Later ones log caller "rate_limited". |
| `MaxFileMegabytes` | `32` | Now | A file that reaches this size continues in a new part file. |
| `MaxFolderMegabytes` | `1024` | Now | At session start the oldest files go until the telemetry folder is below this size. |
| `RelayToHost` | `true` | Now | Co-op: a client sends its telemetry files to the host, which keeps a copy of each in telemetry/players/<player name>/. Each machine follows its own switch. |
| `TraceMethods` | `["HotCargo.Hunters.HunterSpawner:StartStage", "HotCargo.Hunters.HunterSpawner:SpawnWave", "HotCargo.Hunters.HunterSpawner:PullNextWave", "HotCargo.Contracts.ContractBook:OnAccepted", …] (17 items)` | Now | Methods to trace, as "Namespace.Type:Method". Every overload of the name gets traced. A missing method is a warning (telemetry.warning event and the autotest field tele_trace_missing), not an error. A change needs a game restart. |

### Thieves

Pirate thieves (spec 1770 to 1799). Live reload.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `!Core.TestHarness.Active` | Now | Off: no thief joins a group or arrives. Thieves already in the system keep their behavior. The default is off in autotest games (like the Pursuit, spec 943), so random thieves never change other game tests; a test turns it on with th_set Enabled true. |
| `JoinChance` | `0.25` | Now | Spec 1780: chance that a pirate group, the first time it is live, gets a thief at its side. |
| `EncounterChance` | `0.15` | Now | Spec 1781: chance, on the first visit of a system from MinSector on, of a thief-only encounter (paced, kind Thieves). |
| `MinSector` | `2` | Now |  |
| `EncounterDelaySeconds` | `90` | Now | Spec 1781: game seconds after the arrival before the encounter roll. |
| `EncounterMin` | `2` | Now | Spec 1781: thieves in an encounter, before the co-op scale. |
| `EncounterMax` | `3` | Now | Spec 1781: thieves in an encounter, before the co-op scale. |
| `EncounterDistanceMin` | `3000` | Now | Spec 1781: the encounter arrives this far from the players' first ship. |
| `EncounterDistanceMax` | `5000` | Now | Spec 1781: the encounter arrives this far from the players' first ship. |
| `LootRadius` | `2000` | Now | Spec 1778: loose resources within this distance of a thief's hull count for its group, and it collects within it. |
| `TriggerShare` | `0.04` | Now | Spec 1778: a group stops fighting when the player drops near it are worth this share of its tier's value maximum. |
| `CollectSeconds` | `60` | Now | Spec 1779: the most game seconds a thief collects before it flees. |
| `FleeSeconds` | `12` | Now | Spec 1779: game seconds that a thief flies away before it jumps out. |
| `SwitchFactor` | `2` | Now | Spec 1776: the guns keep their part unless another part of the same rank is this many times nearer. |

### Ux

On/off switches for every UI change, so that a bad change can be turned off live (UX.md). Hot Cargo switches act only in a Hot Cargo run. Vanilla switches act in every game while the mod is enabled.

| Field | Default | Applies | Description |
|---|---|---|---|
| `HeatPanel` | `true` | Now | Heat panel with the stage bar, top left. Off: the plain debug text block. |
| `StageWarnHeat` | `5` | Now | The heat bar pulses when the next stage is this close. |
| `StageAlerts` | `true` | Now | Stage strip under the heat panel and a chat log line when a stage starts. |
| `StageAlertSeconds` | `10` | Next time it shows | Seconds that the stage strip stays after a stage starts. |
| `HunterCenterText` | `true` | Now | A big center text when a hunter wave arrives. Off: only the heat panel strip, the chat line and the alarm sound tell you. |
| `RunIntro` | `true` | New runs only | Short premise and rules panel at the start of a new run. |
| `RunEndPanel` | `true` | Now | Win panel and the Hot Cargo lines on the game-over screen. Off: plain dialogs. |
| `BuyerMarker` | `true` | Now | "BUYER" tag on the Buyer station indicator, and the Buyer hint in the galaxy map tooltip. |
| `VaultMarker` | `true` | Now | Pulsing gold tint on Tech Vault parts of your ships. |
| `MissionSelect` | `true` | Next time it shows | Mission lists (comms and log): kind icons, chain colors, distance in jumps, risk, a filter and a risk sort, remembered per player. |
| `RiskHeatPerChance` | `20` | Now | Risk sort of the mission lists: a sure trap or informant counts as this much heat, a 50 % chance as half of it. |
| `TechSaleHint` | `true` | Now | Trade tab: what a tech sale does to the heat rate and the final score, and a note at the Buyer. |
| `TechWatch` | `true` | Now | Tech watch: a box under the heat panel lists tech outside your vaults (decaying, waiting, crates, derelicts, hunters, holders), each line clicks to it, and a banner warns. |
| `TechWatchAlarmSeconds` | `3` | Now | Seconds that tech stays at risk before the tech watch banner and sound. A short move between vaults stays quiet. |
| `TechWatchCrateGroupRadius` | `300` | Now | Tech crates within this distance of each other share one tech watch line. |
| `ShipIntegrity` | `true` | Now | Hull integrity: ShipsCard box, ship hover text, and off-screen blips of damaged own ships. |
| `ShipLossAlerts` | `true` | Now | Banner, sound and chat log line when one of your ships is destroyed, becomes derelict or loses control. |
| `JumpWarnings` | `true` | Now | Ships that stay behind on a jump: TOO BIG and NO CONTROL in the jump window, the list in the jump dialog, a hover line, a notice when a ship joins. |
| `RecallSeconds` | `30` | Now | Seconds with no own ship in the system before the game takes the players to their waiting fleet (in co-op the host starts the vanilla vote). 0: only the button. |
| `PaymentHint` | `true` | Now | A mission paid by any station in a system: its line says to call a station there, and one hint shows at the arrival. |
| `DamagePings` | `true` | Now | Pings the blip of your ship and marks it "under fire" when it loses part health. Polled on the GUI frame. |
| `DamagePingSeconds` | `4` | Now | Seconds that a blip stays marked "under fire" after the last damage. |
| `ShipIconHealth` | `true` | Now | A thin hull bar under each ship icon in the ships card. |
| `MultiPartInfo` | `true` | Now | Several selected parts: count, average health bar and damaged count in the parts card. |
| `LowSupplyWarnings` | `true` | Now | Low supply warnings for resources that parts burn in operation (UX.md V7): colors, a flash and an alert. |
| `LowSupplyFraction` | `0.25` | Now | Below this fraction of typed capacity, a supply shows orange. Above it again, a supply can alert again. |
| `CriticalSupplyFraction` | `0.1` | Now | Below this fraction of typed capacity, a supply shows red and alerts once. |
| `StationBadges` | `true` | Now | Service badges (trade, crew, techs, missions, rewards) in the comms list and in the station hover text. |
| `CommsStayOnMap` | `true` | Next time it shows | The galaxy map no longer closes an open comms window. Read when a comms window opens. |
| `TradeHints` | `true` | Now | Trade tab: the price factor of your reputation and the delivery missions of the station. |
| `WantedTimer` | `true` | Now | Wanted label: which factions, the time left, and "seen" when the timer waits. |
| `DialogueKeys` | `true` | Now | Keys 1 to 9 pick dialogue options in comms and in Hot Cargo event windows. |
| `MissionDistance` | `true` | Now | Fixes the mission HUD distance for other systems (vanilla divides light years by 1000) and adds the jump count. |
| `MissionHighlight` | `true` | Now | A left-click on a mission's marker or area highlights that mission in the Nearby Missions list (spec 2340). |
| `MissionDetails` | `true` | Now | A left-click on a mission's name in the Nearby Missions list opens the mission log with that mission (spec 2341). |
| `MapNodeDetails` | `true` | Now | Galaxy map node tooltip: route jumps, visited state, missions there, Hot Cargo heat and sector. |
| `EdgeLabels` | `true` | Now | Labels of off-screen blips at the left or right screen edge align toward the screen, so they do not run off it. |
| `FameTooltip` | `true` | Now | Fame tooltip: title, next title, crew limit. |
| `GameOverStats` | `true` | Now | Game-over screen: a backdrop panel, run statistics and a "waiting for the host" line for clients. |
| `PauseOnComms` | `true` | Next time it shows | A comms window with a station or ship pauses the game. Closing it unpauses, unless you paused by hand. |
| `PauseOnCommsMultiplayer` | `false` | Next time it shows | The same in multiplayer. Off by default, because one player's comms window pauses every player. |
| `HudRefreshSeconds` | `0.25` | Now | Seconds between refreshes of HUD texts that change all the time: heat panel, status overlay, wanted timer. Higher costs less on a slow machine; in co-op every machine runs the HUD, and the game runs at the speed of the slowest. |
| `CommsMaxScreenShare` | `0.9` | Now | The largest part of the screen height that a Hot Cargo comms page window takes (0.2 to 1). The window grows with the page up to this height; a longer page scrolls. |
| `PingSeconds` | `30` | Now | Seconds that a ping (Alt + left click in space or on the minimap) stays. Every player sees it. 0 turns pings off, and Alt + left click then does what it does in the vanilla game. |
| `BreakdownFactors` | `Percent` | Now | How number breakdowns on hover show a factor: Percent shows x1.20 as +20%, Multiplier shows x1.20. |

### Weld

Weld (spec 2480 to 2494). Live reload.

| Field | Default | Applies | Description |
|---|---|---|---|
| `Enabled` | `true` | Now | Spec 2493: off hides the Weld button and stops the weld orders. |
| `Range` | `40` | Now | Spec 2481: how far from the ship's hull a target may be. |
| `PullSpeed` | `4` | Now | Spec 2485: the top speed of the pull, relative to the ship. |
| `TurnSpeed` | `45` | Now | Spec 2485: the top turn rate of the pull, in degrees per second, relative to the ship. |
| `PullSeconds` | `30` | Now | Spec 2485: game seconds that the pull may take before the order ends. |
| `EdgeSeconds` | `3` | Now | Spec 2486: seconds of crew work that one joint edge takes. |

### Worlds

Numbers of the system archetypes (WORLDS.md, spec 220 to 229). The archetype weights apply when the galaxy is made, once per run (Journey/MapRules.cs writes them into the rules spawner of mod/worlds/archetypes.rules, spec 2414).

| Field | Default | Applies | Description |
|---|---|---|---|
| `CurrentFlowSpeed` | `45` | Now | Spec 221: the speed of the current along its flow, in world units per second. Ships slower than this downstream get pushed. |
| `CurrentAccel` | `9` | Now | Spec 221: the push of the current on a ship at rest, in world units per second squared, at full cloud strength. |
| `CurrentSideShare` | `0.25` | Now | Spec 221: the sideways part of the drift, as a share of the flow. The current also pushes across the flow, toward the nearer side of the band, at this share of the flow speed and push, so a drifting ship or item leaves the band. 0 turns it off. Drift leaves at the side when the share is above (distance to the side) ÷ (distance to the end). From the band center that is 1200 ÷ 3000 = 0.4; below it, drift from the center leaves at the far end. |
| `CurrentArrows` | `true` | Now | Spec 221: draw flow arrows over the current. |
| `PassHoldSeconds` | `120` | Now | Spec 222: seconds that a player ship must hold the pass, after the campers are gone. |
| `PassLostSeconds` | `15` | Now | Spec 222: seconds the pass may stay empty after the hold started, before the mission fails. |
| `PassWaveSeconds` | `35` | Now | Spec 222: seconds of holding between raider waves. The first wave comes after one interval. |
| `PassWaveDistance` | `2500` | Next spawned ships | Spec 222: distance from the pass center at which a wave appears. |
| `ClosePassDeadlineSeconds` | `300` | Now | Spec 2441: seconds after the accept before the convoy runs the pass, if no player ship came into the ring first. |
| `ClosePassRunLength` | `1700` | Now | Spec 2442: the convoy enters and leaves this far from the pass center. Keep it at most the game's StasisLiveRange (2,500) minus the pass radius (800): then a player ship in the ring keeps the whole run live. |
| `ClosePassRunSeconds` | `165` | Next spawned ships | Spec 2446: game seconds from the convoy's entry until its freighters can reach the exit, when their hulls are not above the convoy tier. They fly no faster. 165 = 1.5 × (29 s for the players to reach the convoy + 2 freighters × 40 s, the measured median time for one combat ship of the sector tier to kill one freighter). |
| `ClosePassRunFactorPerHullTier` | `2.6` | Next spawned ships | Spec 2446: ClosePassRunSeconds is multiplied by this for each tier that the largest freighter hull is above the convoy tier. Vanilla has no trade ships below tier 3, so low tiers get bigger hulls; one took 2.6 times as long to kill per tier above. |
| `ClosePassFreighters` | `2` | Now | Spec 2442: freighters and escorts (scaled for co-op), their tier offset, and the ship tags of each. |
| `ClosePassEscorts` | `2` | Now |  |
| `ClosePassTierOffset` | `-1` | Now |  |
| `ClosePassFreighterTags` | `["trade"]` | Now |  |
| `ClosePassEscortTags` | `["combat"]` | Now |  |
| `SundiveSalvageSeconds` | `5` | Now | Spec 223: seconds a player ship must stay at the sundive wreck. |
| `HeatWarnDepth` | `0.5` | Now | Spec 223: heat zone depth (0 = edge, 1 = kill radius) above which the HUD line turns red. |
| `LairDiscoverDistance` | `2000` | Now | Spec 224: a player ship this close to the lair finds it. |
| `ArrivalLine` | `true` | Next new system | Spec 225: the chat line that names the system type and its hazard on the first arrival. |
| `ArrivalLineDelaySeconds` | `4` | Next new system | Spec 225: seconds after the jump before the arrival line shows. The jump shows the system name first. |
| `SystemTypeWeights` | `Type=hc_trade_hub, Weight=1; Type=hc_mining_belt, Weight=1; Type=hc_solar_zone, Weight=0.8; … (9 entries)` | New runs only | Spec 220, 2414: the chance of each system type when the galaxy is made: its weight ÷ the sum of the weights that the system's tier allows (MinTier in mod/worlds/archetypes.rules). A type that this list leaves out does not appear. New runs only; in co-op the galaxy uses the defaults. With the defaults, about 3 of 4 systems are archetypes. |
<!-- END GENERATED: tunables-defaults -->
