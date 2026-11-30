// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Informant : Story
{
	[Id("informant")] readonly Page informant = new();

	public override void Define()
	{
		informant.Is(new()
		{
			Trigger = EventTrigger.Station,
			Need = new() { MinSector = 2 },
			Title = "The Informant",
			Text = "A dock worker falls into step beside your crew. \"Corporate hunters asked about you an hour ago. For a price, I can tell you where they plan to wait.\"",
			Choices =
			[
				new("Pay for the information.")
				{
					Cost = new() { Money = 0.3f },
					Outcomes =
					[
						new() { Text = "The routes check out. You plot a course around the ambush.", Heat = -15f },
					],
				},
				new("Lean on him until he talks.")
				{
					Gamble = true,
					Need = new() { Crew = 3 },
					Outcomes =
					[
						new() { Weight = 55f, Text = "He talks fast, and for free.", Heat = -15f },
						new() { Weight = 45f, Text = "He talks. Then he goes and talks to the corporation.", Heat = 15f },
					],
				},
				new("Tell him to get lost.")
				{
					Outcomes =
					[
						new() { Text = "He shrugs and disappears into the crowd." },
					],
				},
			],
		});
	}
}
