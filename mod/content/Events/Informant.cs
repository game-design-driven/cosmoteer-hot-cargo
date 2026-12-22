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
				new("Lean on him until he talks. The dock will remember: standing down here.")
				{
					Need = new() { Crew = 3 },
					Outcomes =
					[
						new() { Text = "He talks fast, and for free. Then he tells the whole dock how you asked.", Heat = -15f, Reputation = -0.5f },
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
