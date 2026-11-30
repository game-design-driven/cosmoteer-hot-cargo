// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class DecoyRun : Story
{
	[Id("decoy_run")] readonly Page decoyRun = new();

	public override void Define()
	{
		decoyRun.Is(new()
		{
			Trigger = EventTrigger.Wanted,
			Need = new() { Wanted = true },
			Title = "Decoy Run",
			Text = "A freighter captain hails on a tight beam. \"I can fly a copy of your transponder out the far side of the system. The police chase me, you slip away. Hunters might chase me too, if they are good.\"",
			Choices =
			[
				new("Hire the decoy.")
				{
					Gamble = true,
					Cost = new() { Money = 0.5f },
					Outcomes =
					[
						new() { Weight = 70f, Text = "The police take the bait and follow the freighter out of the system.", ClearWanted = true, Heat = -10f },
						new() { Weight = 30f, WeightPerHeat = 0.3f, Text = "The police see through it. The captain keeps your money anyway." },
					],
				},
				new("Fly the decoy yourself: a sensor ghost on the far side.")
				{
					Gamble = true,
					Need = new() { Parts = [Game.Parts.CosmoteerSensorArray] },
					Outcomes =
					[
						new() { Weight = 60f, Text = "Your sensors paint a second ship far away. The police chase the ghost.", ClearWanted = true },
						new() { Weight = 40f, WeightPerHeat = 0.2f, Text = "The ghost fools nobody. Worse, the corporation saw the broadcast.", Heat = 5f },
					],
				},
				new("No thanks.")
				{
					Outcomes =
					[
						new() { Text = "\"Good luck out there.\"" },
					],
				},
			],
		});
	}
}
