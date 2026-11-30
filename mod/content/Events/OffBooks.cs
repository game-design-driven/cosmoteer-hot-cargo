// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class OffBooks : Story
{
	[Id("off_books")] readonly Page offBooks = new();

	public override void Define()
	{
		// Spec 1801 to 1807: the station sets up a meet with a fence; the sale happens at the fence (off_books_meet).
		offBooks.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Station,
			HailLine = "Sell crates off the books.",
			MaxPerRun = 0,
			Need = new() { Tech = 2 },
			Title = "Off the Books",
			Text = $"The dock officer lowers her voice. \"Not here: everything here is logged. A buyer of mine waits out in the dark. No tax, no trade log. He pays {Token.ObPrice} a crate today. A word of warning: each crate has about a {Token.ObRisk} % chance to end up in a corporate report, and corporate ships near the meet make it worse.\"",
			Choices =
			[
				new("Set up the meet.")
				{
					Need = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "\"He'll wait for you. Bring the crates yourself.\"", Effect = Game.Effects.OffBooksMeet },
					],
				},
				new("Changed my mind.")
				{
					Outcomes =
					[
						new() { Text = "\"Suit yourself.\"" },
					],
				},
			],
		});
	}
}
