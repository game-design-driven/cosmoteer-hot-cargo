using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Siege : Story
{
	[Id("siege")] readonly Page siege = new();
	[Id("freighter_siege")] readonly Mission rescue = new();
	readonly Spawn freighter = new(), raiders = new(), area = new();
	readonly Step defeat = new(), protect = new(), fight = new();

	public override void Define()
	{
		// A civilian freighter 2,000 to 2,600 from the fleet, and two raiders one tier lower that circle it.
		freighter.Is(Spawns.Ships(Allegiance.FactionCivilian) with
		{
			Anchor = Anchor.Fleet,
			Distance = 2000,
			DistanceMax = 2600,
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 200, AcquireRange = 600, UnacquireRange = 800 },
			Children = [raiders, area],
		});
		// Spec 1972: the target area shows the mission on the map.
		area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden));
		raiders.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Count = 2,
			Distance = 700,
			DistanceMax = 1000,
			SameAllegiance = true,
			Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 500, AcquireRange = 2500, UnacquireRange = 3500, Origin = freighter },
			StandardFame = true,
		});
		defeat.Is(Steps.Defeat(raiders, area, sumValue: true));
		protect.Is(Steps.Protect(freighter));
		fight.Is(Steps.All([defeat], [protect]).TimeLimit(240));
		rescue.Is(new()
		{
			Offer = Offers.FromOutcome(Board.Encounter),
			Title = "Freighter Under Fire",
			Text = "Drive the raiders off a pinned freighter before its shields fail.",
			Faction = Faction.OwnerOf(freighter),
			// Straight into the log, not offered: no contract fee, heat, trail or informant (spec 100).
			Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
			Spawns = [freighter],
			// Spec 2252: the pay waits at a station.
			Steps = [fight, Steps.CollectPay],
			// 2x money and fame, like a vanilla station rescue (BALANCE.md, finding 10). The raiders also pay kill fame.
			Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2), Pay.StandardReputation(2)],
		});

		siege.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Need = new() { MinSector = 2 },
			Title = "Freighter Under Fire",
			Text = "Weapons fire flickers at the edge of your sensors. A freighter is screaming for help: raiders, and its shields are failing. Nobody else is answering.",
			Choices =
			[
				new("Go help them.")
				{
					Outcomes =
					[
						new() { Text = "You turn toward the fight. The freighter's captain starts a countdown on the open channel. Its shields will not last long.", Mission = rescue },
					],
				},
				new("Stay out of it. A fight means attention.")
				{
					Outcomes =
					[
						new() { Text = "The freighter's calls stop a few minutes later." },
					],
				},
			],
		});
	}
}
