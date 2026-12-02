using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class WantedBroadcast : Story
{
	[Id("wanted_broadcast")] readonly Page wantedBroadcast = new();
	[Id("bounty_hunters")] readonly Mission bounty = new();
	readonly Spawn site = new(), hunters = new(), area = new();
	readonly Step defeat = new();

	public override void Define()
	{
		// Two local hunters, each on its own place from 2,000 to 2,600 of the fleet, at the system tier. Their own tag, never the corporate
		// hunter tag: the Hunters area does not count them. Spec 1972: the target area shows the mission on the map.
		site.Is(Spawns.Group() with { Anchor = Anchor.Fleet, Distance = 2000, DistanceMax = 2600, Children = [area] });
		area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden));
		hunters.Is(Spawns.Ships(Allegiance.Unique) with
		{
			Anchor = Anchor.Fleet,
			Count = 2,
			Distance = 2000,
			DistanceMax = 2600,
			SameAllegiance = true,
			Names = ["Bounty Hunter Kessa", "Bounty Hunter Varn", "Bounty Hunter Ostrova", "Bounty Hunter Mbeki", "Bounty Hunter Lisle", "Bounty Hunter Crane"],
			Criteria = new() { Tags = [Game.ShipTag("combat")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
			StandardFame = true,
		});
		defeat.Is(Steps.Defeat(hunters, area, sumValue: true));
		bounty.Is(new()
		{
			Offer = Offers.FromOutcome(Board.Encounter),
			Title = "Bounty Hunters",
			Text = "Destroy the bounty hunters. Each one pays its own bounty.",
			Faction = Faction.None,
			// Straight into the log, not offered: no contract fee, heat, trail or informant (spec 100).
			Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
			Spawns = [site, hunters],
			// Spec 2252: the pay waits at a station.
			Steps = [defeat, Steps.CollectPay],
			Pay = [Pay.StandardMoney(_ => 1)],
		});

		wantedBroadcast.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 6f,
			WeightPerHeat = 0.1f,
			Need = new() { MinSector = 2, MinHeat = 60f },
			Title = "Wanted Broadcast",
			Text = "Every comm buoy in the system is playing your hull number, your crew's faces and a reward figure with far too many zeros. Somewhere, local bounty hunters are already doing the math.",
			Choices =
			[
				new("Pay the broadcaster to pull the bounty notice.")
				{
					Cost = new() { Money = 1f },
					Outcomes =
					[
						new() { Text = "The station manager takes the credits and has a sudden technical fault. The buoys go back to playing shipping news.", Heat = -10f },
					],
				},
				new("Jam the nearest buoy and broadcast static.")
				{
					Gamble = true,
					Need = new() { Parts = [Game.Part("cosmoteer.sensor_array")] },
					Outcomes =
					[
						new() { Weight = 70f, Text = "The buoy chokes on your static. Nobody can see the notice, and nobody can trace the jam.", Heat = -5f },
						new() { Weight = 30f, Text = "Someone triangulates the jam. Hunters turn toward its source: you.", Mission = bounty },
					],
				},
				new("Let them come. Bounty hunters have bounties too.")
				{
					Outcomes =
					[
						new() { Text = "Local hunters take the job. Their own warrants are posted on every station in the system.", Mission = bounty },
					],
				},
				new("Ignore it and keep moving.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 50f, Text = "The hunters in this system are busy elsewhere. For now." },
						new() { Weight = 50f, WeightPerHeat = 0.3f, Text = "Ships drop out of the dark with their weapons warm. \"Nothing personal. The reward is very personal.\"", Mission = bounty },
					],
				},
			],
		});
	}
}
