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
				new("Hire the decoy: the police lose you.")
				{
					Cost = new() { Money = 0.65f },
					Outcomes =
					[
						new() { Text = "The police take the bait and follow the freighter out of the system.", ClearWanted = true, Heat = -10f },
					],
				},
				new("Fly a sensor ghost yourself: the police lose you, the corporation sees the broadcast.")
				{
					Need = new() { Parts = [Game.Part("cosmoteer.sensor_array")] },
					Outcomes =
					[
						new() { Text = "Your sensors paint a second ship far away. The police chase the ghost, and the corporation notes the broadcast.", ClearWanted = true, Heat = 5f },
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
