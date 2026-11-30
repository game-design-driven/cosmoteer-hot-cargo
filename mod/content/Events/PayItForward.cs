// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class PayItForward : Story
{
	[Id("pay_it_forward")] readonly Page payItForward = new();

	public override void Define()
	{
		payItForward.Is(new()
		{
			MaxPerRun = 0,
			Title = "The Wayfarers",
			Text = "The Wayfarer captain hails you, grinning. \"Someone pulled us out of a fight like that once. No charge. Pay it forward to the next one in need.\"",
			Choices =
			[
				new("We will.")
				{
					Outcomes =
					[
						new() { Text = "They patch their hulls and spin up their drives.", Effect = Game.Effects.WayfarersLeave },
					],
				},
			],
		});
	}
}
