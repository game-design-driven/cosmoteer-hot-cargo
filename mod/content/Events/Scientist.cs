// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Scientist : Story
{
	[Id("scientist")] readonly Page scientist = new();

	public override void Define()
	{
		scientist.Is(new()
		{
			Trigger = EventTrigger.Station,
			Weight = 5f,
			Need = new() { Bunks = 1 },
			Title = "The Scientist",
			Text = "The dock officer patches through a passenger. A scientist with a battered case asks for a berth. \"I had to leave the corporate labs in a hurry. I can earn my keep in your workshop.\"",
			Choices =
			[
				new("Welcome aboard.")
				{
					Need = new() { Bunks = 1 },
					Outcomes =
					[
						new() { Text = "The scientist carries the case aboard and asks where the workbench is.", Effect = Game.Effects.Scientist },
					],
				},
				new("No passengers.")
				{
					Outcomes =
					[
						new() { Text = "The scientist nods and walks back into the crowd." },
					],
				},
			],
		});
	}
}
