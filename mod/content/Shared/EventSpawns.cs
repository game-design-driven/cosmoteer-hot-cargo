using HotCargo.Content;
using Slots = HotCargo.Core.Slots;

/// <summary>
/// The ships that page outcomes, page carriers, hulk kinds (mod/events/hulks.rules) and C# areas spawn (spec 2624). Each spawns around the
/// point that its user gives: the player fleet for a page, the signal for a hulk. Tags that start with hc_ev_ let tests count the ships.
/// </summary>
sealed class EventSpawns : Story
{
	public static readonly Spawn Raiders = new();
	public static readonly Spawn CorporatePatrol = new();
	public static readonly Spawn Drone = new();
	public static readonly Spawn TollGuards = new();
	static readonly Spawn RelicPoi = new();
	public static readonly Spawn Relic = new();
	public static readonly Spawn SurveyWreck = new();
	public static readonly Spawn StashCache = new();
	public static readonly Spawn HunterWreck = new();
	public static readonly Spawn BrokenFreighter = new();
	public static readonly Spawn RescueTug = new();
	public static readonly Spawn Recruit = new();
	public static readonly Spawn Trader = new();
	public static readonly Spawn RiddleShip = new();
	public static readonly Spawn Wayfarers = new();
	public static readonly Spawn StationRaiders = new();
	public static readonly Spawn ScientistPartner = new();
	public static readonly Spawn ScientistRevenge = new();
	public static readonly Spawn LabShip = new();
	public static readonly Spawn BrokerShip = new();
	public static readonly Spawn DryFreighter = new();
	public static readonly Spawn CustomsCutter = new();
	public static readonly Spawn EscapePod = new();
	public static readonly Spawn RookShip = new();
	public static readonly Spawn OddMerchant = new();
	public static readonly Spawn ConvoyLead = new();
	public static readonly Spawn TollGunship = new();
	public static readonly Spawn BuyerCourier = new();
	public static readonly Spawn Returning = new();

	public override void Define()
	{
		// Two pirates, one tier below the system. A lure or a robbery that goes wrong.
		Raiders.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Distance = 1500,
			DistanceMax = 2000,
			Count = 2,
			Tags = [Game.Tag("hc_ev_raider")],
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 800, AcquireRange = 4000, UnacquireRange = 6000 },
		});
		// Two corporate ships at the system tier, with the hunter AI and its tactics. They prefer ships with Tech Vaults.
		// They are not tagged hc_hunter, so they do not count toward MaxLiveHunters and keep their own player index.
		CorporatePatrol.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Slot = Slots.OffBooks.Sting,
			Distance = 1800,
			DistanceMax = 2400,
			Count = 2,
			Tags = [Game.Tag("hc_ev_corp")],
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
		});
		// A dormant corporate security drone: one hostile ship one tier above the system.
		Drone.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Distance = 1200,
			DistanceMax = 1600,
			Tags = [Game.Tag("hc_ev_drone")],
			StandardFame = true,
			Criteria = new() { TierOffset = 1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 600, AcquireRange = 4000, UnacquireRange = 6000 },
		});
		// The toll gate's guns: three pirates at the system tier. No bounty: the gate is their business, not a crime anyone pays for.
		TollGuards.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Distance = 1400,
			DistanceMax = 1900,
			Count = 3,
			Tags = [Game.Tag("hc_ev_toll")],
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 800, AcquireRange = 4000, UnacquireRange = 6000 },
		});
		// The run's relic ship (spec 765): a dead ship that holds 1 tech unit. Junk allegiance and the vanilla "abandoned" label, like the
		// vanilla abandoned ships, so the players can also salvage it. 5,000 to 8,000 times the system scale from the fleet (spec 105), with an unknown POI.
		Relic.Is(Spawns.Ships(Allegiance.Junk) with
		{
			Slot = Slots.Relic.Ship,
			Distance = Dist.System(5000),
			DistanceMax = Dist.System(8000),
			Tags = [Game.Tag("hc_relic_ship")],
			AwayFrom = [(Game.Tag("sun"), Dist.SunGap(5000)), (Game.Tag("station"), Dist.Gap(3000))],
			AwayFromNebulas = [(Game.Nebula("ion_storm"), 500)],
			Names = ["Dead Courier"],
			Labels = ["abandoned"],
			Derelict = (0.25f, 0.6f),
			Criteria = new() { TierOffset = -2, Tags = [Game.ShipTag("civilian")] },
			Children = [RelicPoi],
		});
		RelicPoi.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_unknown"), size: 0, hidden: false) with { Unknown = true, Tags = [Game.Tag("poi_unknown")] });
		// Spec 2353: the signal wrecks (hulk kinds survey_wreck and hunter_wreck in hulks.rules). The Signal trigger spawns them at the signal.
		// The ship with the label "abandoned" is the hulk that holds the loot.
		SurveyWreck.Is(Spawns.Ships(Allegiance.Junk) with
		{
			Names = ["Dark Surveyor"],
			Labels = ["abandoned"],
			Derelict = (0.4f, 0.7f),
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("civilian")] },
		});
		// Spec 973: the Rumoured Stash cache (hulk kind stash_cache). A dark civilian hull of the sector tier: its storage holds the loot.
		StashCache.Is(Spawns.Ships(Allegiance.Junk) with
		{
			Names = ["Smuggler's Cache"],
			Labels = ["abandoned"],
			Derelict = (0.5f, 0.8f),
			Criteria = new() { Tags = [Game.ShipTag("civilian")] },
		});
		// Spec 2354: a dead corporate hunter. It is the hulk: its own storage holds the recorder, and a hull without storage gets a bay
		// (Hulks.EnsureHold).
		HunterWreck.Is(Spawns.Ships(Allegiance.Junk) with
		{
			Labels = ["abandoned"],
			Derelict = (0.2f, 0.5f),
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
		});
		// The freighter that carries Dead in Space (spec 767): it hails the players and its comms show the page.
		// It needs an AI to answer comms. Its AI has no strategy modules, so it stays where it is, also near enemies (#372 class).
		// Tagged hc_ev_towed too, so the tow choice (the content mission tow_job) tows this same ship.
		BrokenFreighter.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 600,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier"), Game.Tag("hc_ev_towed")],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("HotCargoMissionShip")),
		});
		// Spec 2352: the tug. A civilian hauler without AI: the Events area gives it its move orders and drags the towed ship.
		RescueTug.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Slot = Slots.Rescue.Tug,
			Distance = 600,
			DistanceMax = 800,
			Tags = [Game.Tag("hc_rescue_tug")],
			Names = ["Salvage Tug"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
		});
		// Spec 1361, 1362, 1367: a small armed ship that answers comms and waits: the join request, the apprentice and the debtor.
		Recruit.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 1364: the wandering trader, a civilian hauler that answers comms and waits.
		Trader.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Wandering Trader"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 1365: the riddle ship, a civilian ship that answers comms and waits.
		RiddleShip.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["The Riddler's Wake", "Odd Question", "Painted Sphinx"],
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("civilian")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 1369, 1370: the Wayfarers, a friendly fleet that helps outclassed players. C# gives them their own allegiance and a hire.
		Wayfarers.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Slot = Slots.PayItForward.Wayfarers,
			Distance = 1200,
			DistanceMax = 1600,
			Count = 2,
			Tags = [Game.Tag("hc_wayfarer")],
			Names = ["Wayfarer Kindness", "Wayfarer Second Chance", "Wayfarer Open Hand", "Wayfarer Lantern"],
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")),
		});
		// Station attack (spec 91, 93): three raiders, 2 tiers above the system. C# spawns them beside the station, on the far side from the players.
		// Unique allegiance: enemies of the station and of the players. The hunter AI, not tagged hc_hunter: a hunter override (spec 93) sends them
		// at the station, above every hunter tactic except fall back, call and flee.
		StationRaiders.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Slot = Slots.StationAttack.Raiders,
			Distance = 0,
			DistanceMax = 100,
			Count = 3,
			Tags = [Game.Tag("hc_ev_station_raider")],
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { TierOffset = 2, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 4000, UnacquireRange = 6000 },
		});
		// Scientist chain (spec 491): the partner of a dead scientist. One combat ship one tier above the system: strong for a duel with one
		// player ship. C# sets its allegiance (Scientist.Allegiance) and steers it with a hunter override.
		ScientistPartner.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Slot = Slots.Scientist.PartnerShip,
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_partner")],
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { TierOffset = 1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
		});
		// Scientist chain (spec 495): the revenge fleet. Three combat ships two tiers above the system, with the hunter AI.
		ScientistRevenge.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Slot = Slots.Scientist.RevengeFleet,
			Distance = 700,
			DistanceMax = 900,
			Count = 3,
			Tags = [Game.Tag("hc_ev_revenge")],
			SameAllegiance = true,
			StandardFame = true,
			Criteria = new() { TierOffset = 2, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
		});
		// Spec 1815: the rival lab's science ship (A Lab That Won't Take No). A civilian hauler that waits and answers comms.
		LabShip.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Rival Lab", "Cold Bench", "Second Opinion", "Prior Art"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 1815: the data broker's ship (Data Broker). A civilian hauler that waits and answers comms.
		BrokerShip.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Data Broker", "Clean Copy", "Mirror Image", "Quiet Market"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420: the freighter out of fuel (Running on Empty). A civilian hauler that waits and answers comms.
		DryFreighter.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Dry Tank", "Last Drop", "Empty Promise", "Fumes"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420: the corporate customs cutter (Corporate Checkpoint). Neutral until the players run; the patrol that follows is a separate spawn.
		CustomsCutter.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Customs Cutter", "Inspector", "Routine Check"],
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420, 2605: Dr. Varga's escape pod (The Defector): the mod's Escape Pod design (Events/EventShips.cs) of the local faction.
		EscapePod.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Escape Pod"],
			Criteria = new() { AnyTier = true, AllowTierRangeExpansion = false, Tags = [Game.ShipTag("hc_escape_pod")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420: Captain Rook's gunship (The Magpies, The Magpies Return). Neutral while they talk; the fight spawns the Magpies.
		RookShip.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Rook's Gunship"],
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420, 2606: the merchant's ship of three welded hulls (The Odd Merchant): the mod's Three Hulls design (Events/EventShips.cs) of the local faction.
		OddMerchant.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Three Hulls", "No Refunds", "Mystery Box"],
			Criteria = new() { AnyTier = true, AllowTierRangeExpansion = false, Tags = [Game.ShipTag("hc_odd_merchant")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420: the crew transport of the refugees (Refugee Convoy): a vanilla crew transport, because it carries people.
		ConvoyLead.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Company Town Exit", "Long Way Out", "Last Shift"],
			Criteria = new() { Tags = [Game.ShipTag("crew_transport")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420: the pirate gunship at the toll gate (Pirate Toll Gate). Neutral while it talks; running the gate spawns the guards.
		TollGunship.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Toll Gate", "Gap Keeper"],
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2420: the Buyer's courier (The Buyer's Agent), on the Buyer's neutral side.
		BuyerCourier.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Names = ["Buyer's Courier"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
		// Spec 2503: a ship from a memory comes back (callback pages). The page renames it to the ship in the memory. Neutral while it talks;
		// a fight outcome spawns its own hostile ships.
		Returning.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Distance = 700,
			DistanceMax = 900,
			Tags = [Game.Tag("hc_ev_carrier")],
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 50, AcquireRange = 100, UnacquireRange = 100 },
		});
	}
}
