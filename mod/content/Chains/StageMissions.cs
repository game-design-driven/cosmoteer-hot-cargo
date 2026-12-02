using HotCargo.Content;
using HotCargo.Core;

/// <summary>
/// Spec 2628: the chain stage missions. A stage names one; the chain spawns it from the stage's root (the chain's station for a Station
/// stage, the station or the fleet for a Return or Arrival stage). A Station stage pays twice a standard mission's money and fame and a
/// standard mission's reputation, like a vanilla station rescue (BALANCE.md, finding 10). A Return or Arrival stage goes straight into the
/// log and pays a standard mission's money and fame, with no faction behind it. Tests (chain_kill) find the enemies by the tag hc_ch_enemy.
/// </summary>
sealed class StageMissions : Story
{
	[Id("chain_escort")] public static readonly Mission Escort = new();
	[Id("chain_extraction")] public static readonly Mission Extraction = new();
	[Id("chain_courier_hit")] public static readonly Mission CourierHit = new();
	[Id("chain_mine")] public static readonly Mission Mine = new();
	[Id("chain_salvage_race")] public static readonly Mission SalvageRace = new();
	[Id("chain_clear_raiders")] public static readonly Mission ClearRaiders = new();
	[Id("chain_black_box")] public static readonly Mission BlackBox = new();
	[Id("chain_station_raid")] public static readonly Mission StationRaid = new();
	[Id("chain_ambush")] public static readonly Mission Ambush = new();
	[Id("chain_depot")] public static readonly Mission Depot = new();

	readonly Spawn escortJump = new(), escortGang = new(), escortShip = new(), escortAhead = new();
	readonly Step escortMeet = new(), escortGo = new(), escortProtect = new(), escortDuty = new();
	readonly Spawn extractionSite = new(), extractionArea = new(), extractionCargo = new(), extractionRaiders = new();
	readonly Step extractionDefeat = new(), extractionProtect = new(), extractionFight = new(), extractionPickup = new();
	readonly Spawn hitSite = new(), hitArea = new(), hitCargo = new(), hitRaiders = new();
	readonly Step hitDefeat = new(), hitProtect = new(), hitFight = new();
	readonly Spawn mineStation = new();
	readonly Step mineBring = new();
	readonly Spawn racePod = new(), raceArea = new(), raceRivals = new(), raceStation = new();
	readonly Step raceBring = new();
	readonly Spawn clearSite = new(), clearArea = new(), clearRaiders = new();
	readonly Step clearDefeat = new();
	readonly Spawn boxWreck = new(), boxArea = new(), boxDrone = new(), boxStation = new();
	readonly Step boxDefeat = new(), boxHandOver = new();
	readonly Spawn raidArea = new(), raidShips = new();
	readonly Step raidDefeat = new();
	readonly Spawn ambushArea = new(), ambushShips = new();
	readonly Step ambushDefeat = new();
	readonly Spawn depotSite = new(), depotArea = new(), depotPlatforms = new(), depotGuard = new();
	readonly Step depotPlatformsDefeat = new(), depotGuardDefeat = new(), depotDefeat = new();

	static readonly Tag EnemyTag = Game.Tag("hc_ch_enemy");

	/// <summary>Open space away from the sun and the stations, from the stage's root.</summary>
	static SpawnDef Site(SpawnDef spawn, int distance, int distanceMax, float sunGap = 6000, bool awayFromStations = true) => spawn with
	{
		Distance = distance,
		DistanceMax = distanceMax,
		AwayFrom = awayFromStations ? [(Game.Tag("sun"), Dist.SunGap(sunGap)), (Game.Tag("station"), Dist.Gap(3000))] : [(Game.Tag("sun"), Dist.SunGap(sunGap))],
		AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
	};

	/// <summary>The target area of a defeat: hidden until the players explore it, so the map shows the mission (spec 1972).</summary>
	static MarkerSpawn Area(int size, MarkerVisibility visibility = MarkerVisibility.Hidden) => Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: size, visibility);

	/// <summary>Raiders one tier below the system: the escorts of a transport, or a gang.</summary>
	static ShipsSpawn Raiders(int count, int countMax, int distance, int distanceMax, int tierOffset = -1, int patrol = 600) =>
		Spawns.Ships(Allegiance.Unique) with
		{
			Count = count,
			CountMax = countMax,
			Distance = distance,
			DistanceMax = distanceMax,
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { TierOffset = tierOffset, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = patrol, AcquireRange = 2500, UnacquireRange = 3500 },
			Tags = [EnemyTag],
		};

	/// <summary>Corporate ships at the system tier with the hunter AI: they go for the ships that carry Tech Vaults.</summary>
	static ShipsSpawn Corporate(int count, bool fleetTier) => Spawns.Ships(Allegiance.Unique) with
	{
		Count = count,
		DistanceMax = 300,
		SameAllegiance = true,
		StandardFame = true,
		Criteria = new() { Tags = [Game.ShipTag("combat")], FleetTier = fleetTier },
		Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
		Tags = [EnemyTag],
	};

	/// <summary>A hostile transport with real cargo (spec 1120): wreck it after the pickup, and its storage drops the processors.</summary>
	static ShipsSpawn Transport() => Spawns.Ships(Allegiance.Unique) with
	{
		DistanceMax = 200,
		Cargo = (Game.Resource("processor"), 1, 2),
		Criteria = new() { Tags = [Game.ShipTag("trade")] },
		Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 300, AcquireRange = 900, UnacquireRange = 1200 },
		Tags = [Game.Tag("hc_ch_cargo")],
	};

	static IReadOnlyList<PayDef> StationPay => [Pay.StandardMoney(_ => 2), Pay.StandardFame(2), Pay.StandardReputation(1)];
	static IReadOnlyList<PayDef> LogPay => [Pay.StandardMoney(_ => 1), Pay.StandardFame(1)];

	public override void Define()
	{
		DefineEscort();
		DefineCareful();
		DefineDeliveries();
		DefineFights();
	}

	/// <summary>Spec 36: a freighter must reach a jump point past raiders. It meets the players first, like Convoy Duty.</summary>
	void DefineEscort()
	{
		// The jump point moves onto the convoy route at the offer; the gang waits where it spawned, near the first pick.
		escortJump.Is(Site(Area(500) with { OnRoute = Route.Convoy(escortShip), Children = [escortGang] }, 4500, 6500));
		escortGang.Is(Raiders(2, 3, 900, 1400, patrol: 500));
		// Its AI has no strategy modules; the escort role gives its move orders. Convoy raiders want it (Missions/ConvoyTargetPatch.cs).
		escortShip.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 500,
			DistanceMax = 800,
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("HotCargoMissionShip")),
			Tags = [Game.Tag("hc_escort_ship"), Game.Tag("hc_ch_escort")],
		});
		escortAhead.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Count = 2,
			CountMax = 3,
			DistanceMax = 500,
			SameAllegiance = true,
			StandardFame = true,
			Tags = [Game.Tag(EscortRaiders.TagName)],
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 500 },
		});
		escortMeet.Is((Steps.Meet(escortShip) with { Answer = $"Answer the hail of {Token.Ship(escortShip)} when you are ready" })
			.Line($"Meet {Token.Ship(escortShip)}. It comes to you")
			.OnEnd(Outcomes.Chat($"{Token.Ship(escortShip)} is under way. Stay close.")));
		// Spec 1886: the convoy's 4 minutes alone. Spec 1889: at a share of the route the raiders jump in ahead of it.
		escortGo.Is(Steps.Deliver(escortShip, escortJump, Roles.Escort(_ => 240)).Line($"Escort {Token.Ship(escortShip)} to the jump point")
			.AtShare(t => t.Missions.EscortAmbushAt, Outcomes.SpawnAhead(escortAhead, t => t.Missions.EscortAmbushLead)));
		escortProtect.Is(Steps.Protect(escortShip));
		escortDuty.Is(Steps.All([escortMeet, escortGo], [escortProtect]));
		Escort.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Escort",
			Text = $"Escort {Token.Ship(escortShip)} to the jump point. Raiders wait on the way.",
			Spawns = [escortJump, escortShip],
			Steps = [escortDuty, Steps.CollectPay],
			Pay = StationPay,
		});
	}

	/// <summary>The careful fight: destroy the escorts, keep the transport whole, before the time runs out.</summary>
	static void CarefulFight(Step fight, Step defeat, Step protect, Spawn raiders, Spawn area, Spawn transport)
	{
		defeat.Is(Steps.Defeat(raiders, area, sumValue: true));
		protect.Is(Steps.Protect(transport));
		fight.Is(Steps.All([defeat], [protect]).TimeLimit(420));
	}

	void DefineCareful()
	{
		// Extraction (The Quiet Defector, spec 1105): the careful fight, then Okafor's pickup in the transport's comms.
		extractionSite.Is(Site(Spawns.Group() with { SameAllegiance = true, Children = [extractionArea, extractionCargo, extractionRaiders] }, 3500, 5000));
		extractionArea.Is(Area(1200));
		extractionCargo.Is(Transport());
		extractionRaiders.Is(Raiders(2, 0, 400, 800));
		CarefulFight(extractionFight, extractionDefeat, extractionProtect, extractionRaiders, extractionArea, extractionCargo);
		extractionPickup.Is(Steps.HandOver(extractionCargo, OkaforPickup.Pickup).Line($"Get Okafor off {Token.Ship(extractionCargo)}: hail it"));
		Extraction.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Extraction",
			Text = $"Destroy the escorts of {Token.Ship(extractionCargo)} and keep the transport whole. Then get Okafor off it.",
			Spawns = [extractionSite],
			Steps = [extractionFight, extractionPickup, Steps.CollectPay],
			Pay = StationPay,
		});

		// Arrival version: the transport crosses the players' path in a new system.
		hitSite.Is(Site(Spawns.Group() with { SameAllegiance = true, Children = [hitArea, hitCargo, hitRaiders] }, 2500, 3500, sunGap: 4000, awayFromStations: false));
		hitArea.Is(Area(1200));
		hitCargo.Is(Transport());
		hitRaiders.Is(Raiders(2, 0, 400, 800));
		CarefulFight(hitFight, hitDefeat, hitProtect, hitRaiders, hitArea, hitCargo);
		CourierHit.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Courier Hit",
			Text = $"Destroy the escorts of {Token.Ship(hitCargo)} and keep the transport whole.",
			Spawns = [hitSite],
			Steps = [hitFight, Steps.CollectPay],
			Pay = LogPay,
		});
	}

	void DefineDeliveries()
	{
		// Mining: deliver ore to the station before the time runs out. Asteroids hold it; stations sell it too.
		mineStation.Is(Spawns.Existing(Game.Tag("station")));
		mineBring.Is(Steps.Bring(Game.Resource("iron"), 40, 60, mineStation).TimeLimit(900));
		Mine.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Ore Run",
			Text = "Bring iron to the station before the time runs out.",
			Spawns = [mineStation],
			Steps = [mineBring, Steps.CollectPay],
			Pay = StationPay,
		});

		// Salvage race: a corporate cargo pod drifts in open space and a rival crew wants it too. Haul its processors to the station first.
		racePod.Is(Site(Spawns.Ships(Allegiance.Junk) with
		{
			KeepsDamage = true,
			Cargo = (Game.Resource("processor"), 4, 4),
			Criteria = new() { LocalFaction = false, Tags = [Game.ShipTag("storage_pod")] },
			Children = [raceArea, raceRivals],
		}, 3500, 5000));
		raceArea.Is(Area(800, MarkerVisibility.FogOnly));
		raceRivals.Is(Raiders(2, 0, 900, 1300) with { Tags = [EnemyTag, Game.Tag("hc_ch_rival")] });
		raceStation.Is(Spawns.Existing(Game.Tag("station")));
		raceBring.Is((Steps.Bring(Game.Resource("processor"), 3, 3, raceStation) with { Area = raceArea }).TimeLimit(480));
		SalvageRace.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Salvage Race",
			Text = "Haul the processors of the cargo pod to the station before the rival crew gets them.",
			Spawns = [racePod, raceStation],
			Steps = [raceBring, Steps.CollectPay],
			Pay = StationPay,
		});
	}

	void DefineFights()
	{
		// Clear the lane: raiders at the system tier in open space near the station.
		clearSite.Is(Site(Spawns.Group() with { SameAllegiance = true, Children = [clearArea, clearRaiders] }, 3500, 5500));
		clearArea.Is(Area(1500));
		clearRaiders.Is(Raiders(2, 3, 0, 800, tierOffset: 0));
		clearDefeat.Is(Steps.Defeat(clearRaiders, clearArea, sumValue: true));
		ClearRaiders.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Clear the Lane",
			Text = "Destroy the raiders near the station.",
			Spawns = [clearSite],
			Steps = [clearDefeat, Steps.CollectPay],
			Pay = StationPay,
		});

		// A guarded wreck: a security drone (sector tier + 1) guards a hunter wreck. Destroy the drone, recover the flight recorder from the
		// wreck (spec 1107: the hand-over puts it there, and a hull without storage gets a bay), and hand it to the station's broker.
		boxWreck.Is(Site(Spawns.Ships(Allegiance.Junk) with
		{
			Derelict = (0.2f, 0.5f),
			KeepsCargo = true,
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Tags = [Game.Tag("hc_ch_wreck")],
			Children = [boxArea, boxDrone],
		}, 3500, 5000));
		boxArea.Is(Area(1000));
		boxDrone.Is(Raiders(1, 0, 500, 800, tierOffset: 1));
		boxStation.Is(Spawns.Existing(Game.Tag("station")));
		boxDefeat.Is(Steps.Defeat(boxDrone, boxArea));
		boxHandOver.Is(Steps.HandOver(Game.Resource("yarden_zamir.flight_recorder"), boxStation, BlackboxBroker.Broker) with { Source = boxWreck });
		BlackBox.Is(new()
		{
			Offer = Offers.Stage,
			Title = "The Black Box",
			Text = "Destroy the drone that guards the wreck. Recover the flight recorder and hand it to the broker at the station.",
			Spawns = [boxWreck, boxStation],
			Steps = [boxDefeat, boxHandOver, Steps.CollectPay],
			Pay = StationPay,
		});

		// Return stage: corporate ships wait near the root and go for the vault. The hidden area shows the mission on the map (spec 1972).
		raidArea.Is(Area(1200) with { Distance = 1800, DistanceMax = 2400, Children = [raidShips] });
		raidShips.Is(Corporate(2, fleetTier: false));
		raidDefeat.Is(Steps.Defeat(raidShips, raidArea, sumValue: true));
		StationRaid.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Corporate Raid",
			Text = "Corporate ships came for the vault. Destroy them.",
			Spawns = [raidArea],
			Steps = [raidDefeat, Steps.CollectPay],
			Pay = LogPay,
		});

		// Arrival stage: a ship drops in near the players at the fleet's tier (hunter AI, it goes for the vault).
		ambushArea.Is(Area(1200) with { Distance = 1800, DistanceMax = 2400, Children = [ambushShips] });
		ambushShips.Is(Corporate(1, fleetTier: true));
		ambushDefeat.Is(Steps.Defeat(ambushShips, ambushArea, sumValue: true));
		Ambush.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Ambush",
			Text = "A corporate ship dropped in to take the vault. Destroy it.",
			Spawns = [ambushArea],
			Steps = [ambushDefeat, Steps.CollectPay],
			Pay = LogPay,
		});

		// Arrival stage: a corporate supply depot (defense platforms and a guard ship) in a new system. A defeat targets one ship spawn, so
		// the platforms and the guard are two defeats side by side (the old rules had one objective over both).
		depotSite.Is(Site(Spawns.Group() with { SameAllegiance = true, Children = [depotArea, depotPlatforms, depotGuard] }, 3000, 4000, sunGap: 4000, awayFromStations: false));
		depotArea.Is(Area(1200, MarkerVisibility.FogOnly));
		depotPlatforms.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Count = 2,
			Distance = 200,
			DistanceMax = 600,
			StandardFame = true,
			Criteria = new() { Tags = [Game.ShipTag("defense")] },
			Ai = new(Game.ShipAi("DefensePlatform")),
			Tags = [EnemyTag],
		});
		depotGuard.Is(Raiders(1, 0, 300, 700, tierOffset: 0));
		depotPlatformsDefeat.Is(Steps.Defeat(depotPlatforms, depotArea, sumValue: true));
		depotGuardDefeat.Is(Steps.Defeat(depotGuard, depotArea, sumValue: true));
		depotDefeat.Is(Steps.All([depotPlatformsDefeat], [depotGuardDefeat]));
		Depot.Is(new()
		{
			Offer = Offers.Stage,
			Title = "Supply Depot",
			Text = "Destroy the corporate supply depot: its defense platforms and its guard.",
			Spawns = [depotSite],
			Steps = [depotDefeat, Steps.CollectPay],
			Pay = LogPay,
		});
	}
}
