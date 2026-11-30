// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Apprentice : Story
{
	[Id("apprentice")] readonly Page apprentice = new();

	public override void Define()
	{
		apprentice.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 5f,
			Carrier = EventSpawns.Recruit,
			Title = "Apprentice",
			Text = "A young crew hails you, eager. \"Everyone talks about you. Let us fly with you for a while and learn how it's done. We'll fight at your side.\"",
			Choices =
			[
				new("Let them follow.")
				{
					Outcomes =
					[
						new() { Text = "They fall in behind you.", Effect = Game.Effects.Apprentice },
					],
				},
				new("Not now.")
				{
					Outcomes =
					[
						new() { Text = "\"Maybe next time.\"" },
					],
				},
			],
		});
	}
}
