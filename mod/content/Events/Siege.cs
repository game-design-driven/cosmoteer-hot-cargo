using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Siege : Story
{
	[Id("siege")] readonly Page siege = new();

	public override void Define()
	{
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
						new() { Text = "You turn toward the fight. The freighter's captain starts a countdown on the open channel. Its shields will not last long.", Spawn = EventSpawns.Siege },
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
