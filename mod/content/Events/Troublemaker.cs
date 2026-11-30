// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Troublemaker : Story
{
	[Id("troublemaker")] readonly Page troublemaker = new();

	public override void Define()
	{
		// Only a fleet with a free bunk gets the offer: the troublemaker needs a place to sleep.
		troublemaker.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 5f,
			Need = new() { Bunks = 1 },
			Carrier = EventSpawns.Recruit,
			Title = "The Troublemaker",
			Text = "A tired captain hails you. \"We have a troublemaker aboard, and my crew wants them gone before somebody gets hurt. Take them off our hands and we pay you for it. They can work. Mostly.\"",
			Choices =
			[
				new("Take them aboard.")
				{
					Need = new() { Bunks = 1 },
					Outcomes =
					[
						new() { Text = "The troublemaker drifts over with one bag and a grin. The captain looks very relieved.", Effect = Game.Effects.Troublemaker },
					],
				},
				new("Not our problem.")
				{
					Outcomes =
					[
						new() { Text = "\"Can't blame you.\" The captain cuts the channel.", Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
