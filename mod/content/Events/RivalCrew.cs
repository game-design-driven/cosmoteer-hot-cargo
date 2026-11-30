// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class RivalCrew : Story
{
	[Id("rival_crew")] readonly Page rivalCrew = new();
	[Id("rival_crew_bluff")] readonly Page rivalCrewBluff = new();

	public override void Define()
	{
		// Spec 2420: Rook's gunship hails and carries the page (and the bluff follow-up); it leaves after the answer, and a fight spawns the Magpies.
		// Spec 811: one crate, or 1.5 money units in credits, as before. A crate still marks you as a payer.
		rivalCrew.Is(new()
		{
			Carrier = EventSpawns.RookShip,
			Trigger = EventTrigger.Arrival,
			Need = new() { MinSector = 2, Tech = 2 },
			Title = "The Magpies",
			Text = "A battered gunship slides out of the sun's glare. \"Captain Rook of the Magpies. Heard you hit the lab. Nice haul.\" A pause. \"One crate and we never met. Otherwise we take the vault.\"",
			Options =
			[
				new("One crate")
				{
					Pay = PayKind.Tech,
					Need = new() { Tech = 1 },
					Effect = new() { SetFlags = [RunFlags.MagpiesPaid] },
				},
				new("Credits")
				{
					Pay = PayKind.Money,
					Unit = 1.5f,
					MinUnits = 0.1f,
					MaxUnits = 1f,
					StepUnits = 0.1f,
				},
			],
			OfferLine = "Your offer: {0}% of Rook's price.",
			Choices =
			[
				new("Pay Rook off.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "Rook's crew takes the payment and salutes. \"Pleasure doing business.\"", Effect = Game.Effects.Leave },
					],
				},
				new("Fake a vault breach on your own transponder.")
				{
					Gamble = true,
					Need = new() { Parts = [Game.Parts.CosmoteerSensorArray] },
					Outcomes =
					[
						new() { Weight = 60f, Text = "Your sensors broadcast a breached, empty vault. Rook laughs. \"Somebody beat us to it.\" The Magpies peel away.", Effect = Game.Effects.Leave },
						new() { Weight = 40f, Text = "Rook is quiet for a second too long.", Next = rivalCrewBluff },
					],
				},
				new("Tell Rook to come and take it.")
				{
					Outcomes =
					[
						new() { Text = "Rook sighs. \"Your funeral.\" The Magpies come in hot. Every station in the system has a bounty on them.", Spawn = EventSpawns.Magpies, Effect = Game.Effects.Leave },
					],
				},
			],
		});
		rivalCrewBluff.Is(new()
		{
			Title = "The Magpies",
			Text = "\"Cute trick,\" Rook says. \"My sensors are better than yours.\" Their guns come up.",
			Choices =
			[
				new("Hand over one crate.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "Rook takes the crate. \"Next time, don't insult me.\"", SetFlags = [RunFlags.MagpiesPaid], Effect = Game.Effects.Leave },
					],
				},
				new("Fight.")
				{
					Outcomes =
					[
						new() { Text = "So be it. Every station in the system has a bounty on the Magpies.", Spawn = EventSpawns.Magpies, Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
