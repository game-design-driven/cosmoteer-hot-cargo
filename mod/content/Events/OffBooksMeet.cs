using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class OffBooksMeet : Story
{
	[Id("off_books_meet")] readonly Page offBooksMeet = new();

	public override void Define()
	{
		offBooksMeet.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the crates.",
			MaxPerRun = 0,
			Title = "The Fence",
			Text = $"The fence keeps his engines warm. \"{Token.ObQuote} a crate, as agreed. Risk of a report: {Token.ObQuoteRisk} % per crate. {Token.ObSting}\"",
			Options =
			[
				new("Crates to hand over")
				{
					Pay = PayKind.Tech,
					MinUnits = 1f,
					MaxUnits = 3f,
				},
			],
			Choices =
			[
				new("Hand them over.")
				{
					NeedPoints = 1f,
					Need = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "Crates go across, credits come back.", Effect = Game.Effect("off_books_sale"), HandOver = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"Don't take long.\"" },
					],
				},
			],
		});
	}
}
