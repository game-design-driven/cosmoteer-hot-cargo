// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class TheFence : Story
{
	[Id("the_fence")] readonly Page theFence = new();

	public override void Define()
	{
		// Spec 811: each crate pays 0.75 tech value; heat -20 for the first and -15 for each more, as one or two crates did before.
		theFence.Is(new()
		{
			Trigger = EventTrigger.Station,
			Need = new() { Tech = 2 },
			Title = "The Fence",
			Text = "A message arrives on a band the station does not officially have. \"Heard you carry something hot. I pay below market, but I sell it on in pieces, three systems the other way. The corporation chases the pieces, not you.\"",
			Options =
			[
				new("Crates to sell")
				{
					Pay = PayKind.Tech,
					MinUnits = 1f,
					MaxUnits = 3f,
					Effect = new() { MoneyTech = 0.75f, Heat = -15f },
					Once = new() { Heat = -5f },
				},
			],
			Choices =
			[
				new("Sell through the fence.")
				{
					NeedPoints = 1f,
					Need = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "The crates leave on a garbage scow. Credits arrive an hour later, and so does a lot of corporate traffic, somewhere else." },
					],
				},
				new("Not today.")
				{
					Outcomes =
					[
						new() { Text = "\"Offer stands. For now.\"" },
					],
				},
			],
		});
	}
}
