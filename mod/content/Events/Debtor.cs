// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Debtor : Story
{
	[Id("debtor")] readonly Page debtor = new();

	public override void Define()
	{
		debtor.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 5f,
			Carrier = EventSpawns.Recruit,
			Title = "The Debtor",
			Text = "A worn crew hails you. \"The dock bank wants its money today, and we don't have it. Buy our debt, and we fight for you until we can pay it back in full.\"",
			Choices =
			[
				new("Buy their debt.")
				{
					Cost = new() { Money = 1.5f },
					Outcomes =
					[
						new() { Text = "They fall in behind you, guns ready.", Effect = Game.Effects.Debtor },
					],
				},
				new("Not my problem.")
				{
					Outcomes =
					[
						new() { Text = "\"We'll find someone.\" The channel closes." },
					],
				},
			],
		});
	}
}
