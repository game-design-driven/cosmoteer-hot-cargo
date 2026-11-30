// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class MagpiesReturn : Story
{
	[Id("magpies_return")] readonly Page magpiesReturn = new();

	public override void Define()
	{
		// Spec 2420: Rook's gunship hails again and carries the page; it leaves after the answer.
		// Spec 811: two crates or 2 money units, as before, or one crate and half the credits.
		magpiesReturn.Is(new()
		{
			Carrier = EventSpawns.RookShip,
			Trigger = EventTrigger.Arrival,
			Weight = 30f,
			Need = new() { Tech = 3, FlagAges = [(RunFlags.MagpiesPaid, 2)] },
			Title = "The Magpies Return",
			Text = "A familiar battered gunship, now with friends. \"Captain Rook again. You paid so nicely last time.\" A pause. \"Two crates now. Inflation.\"\n\nPaying once made you a mark.",
			Options =
			[
				new("Crates")
				{
					Pay = PayKind.Tech,
					MinUnits = 1f,
					MaxUnits = 2f,
					Points = 0.5f,
					Once = new() { SetFlags = [RunFlags.MagpiesPaid] },
				},
				new("Credits")
				{
					Pay = PayKind.Money,
					Unit = 2f,
					MinUnits = 0.1f,
					MaxUnits = 1f,
					StepUnits = 0.1f,
				},
			],
			OfferLine = "Your offer: {0}% of Rook's price.",
			Choices =
			[
				new("Pay Rook.")
				{
					NeedPoints = 1f,
					Need = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "Rook's crew carries the payment off, laughing. \"See you around.\" You will, unless you end it.", Effect = Game.Effects.Leave },
					],
				},
				new("Hand over a crate that Varga rigged to blow.")
				{
					Need = new() { Flags = [RunFlags.Defector], Tech = 1 },
					HideIfUnmet = true,
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "Rook docks the crate in his own hold. A minute later his ship lights up like a flare. The other Magpies scatter and do not come back.", Fame = 0.5f, Heat = 5f, ClearFlags = [RunFlags.MagpiesPaid], Effect = Game.Effects.Leave },
					],
				},
				new("Not this time. Come and take them.")
				{
					Outcomes =
					[
						new() { Text = "\"Wrong answer.\" The Magpies come in hot, more of them and better armed. Their bounty has grown too.", Spawn = EventSpawns.MagpiesReturn, ClearFlags = [RunFlags.MagpiesPaid], Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
