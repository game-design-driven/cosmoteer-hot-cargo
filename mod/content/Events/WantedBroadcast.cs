// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class WantedBroadcast : Story
{
	[Id("wanted_broadcast")] readonly Page wantedBroadcast = new();

	public override void Define()
	{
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
					Need = new() { Parts = [Game.Parts.CosmoteerSensorArray] },
					Outcomes =
					[
						new() { Weight = 70f, Text = "The buoy chokes on your static. Nobody can see the notice, and nobody can trace the jam.", Heat = -5f },
						new() { Weight = 30f, Text = "Someone triangulates the jam. Hunters turn toward its source: you.", Spawn = EventSpawns.BountyHunters },
					],
				},
				new("Let them come. Bounty hunters have bounties too.")
				{
					Outcomes =
					[
						new() { Text = "Local hunters take the job. Their own warrants are posted on every station in the system.", Spawn = EventSpawns.BountyHunters },
					],
				},
				new("Ignore it and keep moving.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 50f, Text = "The hunters in this system are busy elsewhere. For now." },
						new() { Weight = 50f, WeightPerHeat = 0.3f, Text = "Ships drop out of the dark with their weapons warm. \"Nothing personal. The reward is very personal.\"", Spawn = EventSpawns.BountyHunters },
					],
				},
			],
		});
	}
}
