using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Core;
using HotCargo.Events;

sealed class OffBooks : Story
{
	[Id("off_books")] readonly Page offBooks = new();
	[Id("off_books_meet")] readonly Page meetPage = new();
	[Id("off_books")] readonly Mission meet = new();
	readonly Spawn fence = new();
	readonly Step handOver = new();

	public override void Define()
	{
		// Spec 1804: the fence waits 3,000 to 4,000 from the players' ship, away from the station's logs. C# finds it by the tag
		// hc_ob_fence (the effect off_books_meet starts the mission through its slot).
		fence.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Anchor = Anchor.Fleet,
			Distance = 3000,
			DistanceMax = 4000,
			AwayFrom = [(Game.Tag("station"), 2500)],
			Names = ["The Quiet Hold", "No Questions", "Back Channel", "Grey Ledger", "Night Market"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 100, AcquireRange = 200, UnacquireRange = 300 },
			Tags = [Game.Tag("hc_ob_fence")],
		});
		handOver.Is(Steps.HandOver(fence, meetPage).Line($"Hand the crates to {Token.Ship(fence)}: hail it"));
		meet.Is(new()
		{
			Offer = Offers.Slot(Slots.OffBooks.Meet, Board.Deliveries),
			Title = "Off the Books",
			Text = "Fly your tech crates to the fence and hand them over in its comms. He does not wait long.",
			Faction = Faction.None,
			// Straight into the log, not offered: no contract terms. The sale pays in the fence's comms, not as a mission reward.
			Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
			Spawns = [fence],
			Steps = [handOver],
		});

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
						// The effect fixes the quote and starts the meet mission, which spawns the fence.
						new() { Text = "\"He'll wait for you. Bring the crates yourself.\"", Effect = Game.Effect("off_books_meet") },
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

		meetPage.Is(new()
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
