// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class SmugglerDen : Story
{
	[Id("smuggler_den")] readonly Page smugglerDen = new();

	public override void Define()
	{
		smugglerDen.Is(new()
		{
			Trigger = EventTrigger.Station,
			Need = new() { MinSector = 2, MinHeat = 20f },
			Title = "Smugglers' Den",
			Text = "Behind the ore bay, a smuggler crew runs a quiet business: transponder swaps, hull repaints and long silences. \"We can make you somebody else for a while,\" their boss says. \"It is not cheap.\"",
			Choices =
			[
				new("Pay for a new transponder and a repaint.")
				{
					Gamble = true,
					Cost = new() { Money = 1f },
					Outcomes =
					[
						new() { Weight = 85f, Text = "You leave with a new name and a dull grey hull. The corporate net loses you for a while.", Heat = -35f },
						new() { Weight = 15f, WeightPerHeat = 0.15f, Text = "The boss takes your money, then sells your new name to the corporation the same day.", Heat = 10f },
					],
				},
				new("Trade a crate for the full treatment, no questions.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "The boss opens the crate, whistles, and shuts it fast. \"You were never here.\"", Heat = -50f },
					],
				},
				new("Leave.")
				{
					Outcomes =
					[
						new() { Text = "\"Come back when they're closer,\" the boss says. \"You will.\"" },
					],
				},
			],
		});
	}
}
