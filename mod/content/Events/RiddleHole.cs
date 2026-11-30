// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class RiddleHole : Story
{
	[Id("riddle_hole")] readonly Page riddleHole = new();

	public override void Define()
	{
		// Spec 2270: the effects stay off the buttons, or a wrong answer would show its heat.
		riddleHole.Is(new()
		{
			HideEffects = true,
			Trigger = EventTrigger.Arrival,
			Weight = 1f,
			Need = new() { MinHeat = 10f, NotFlags = [RunFlags.RiddleMet] },
			Carrier = EventSpawns.RiddleShip,
			Title = "Riddle Ship",
			Text = "A painted ship hails you. Its captain grins. \"Answer my riddle, and I talk to my contacts for you. What gets bigger the more you take away from it?\"",
			Choices =
			[
				new("A hole.")
				{
					Outcomes =
					[
						new() { Text = "\"Ha! Right.\" They open a channel to their contacts and talk about you for a long time.", Effect = Game.Effects.HalveHeat, SetFlags = [RunFlags.RiddleMet] },
					],
				},
				new("A debt.")
				{
					Outcomes =
					[
						new() { Text = "\"Wrong!\" They tell the story on an open channel, with your ship's name in it.", Heat = 3f, SetFlags = [RunFlags.RiddleMet] },
					],
				},
				new("A shadow.")
				{
					Outcomes =
					[
						new() { Text = "\"Wrong!\" They tell the story on an open channel, with your ship's name in it.", Heat = 3f, SetFlags = [RunFlags.RiddleMet] },
					],
				},
				new("No time for games.")
				{
					Outcomes =
					[
						new() { Text = "\"Your loss.\" The channel closes." },
					],
				},
			],
		});
	}
}
