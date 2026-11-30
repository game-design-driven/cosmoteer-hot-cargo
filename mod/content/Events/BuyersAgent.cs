// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class BuyersAgent : Story
{
	[Id("buyers_agent")] readonly Page buyersAgent = new();

	public override void Define()
	{
		// Spec 2420: the Buyer's courier hails and carries the page; it leaves after the answer.
		buyersAgent.Is(new()
		{
			Carrier = EventSpawns.BuyerCourier,
			Trigger = EventTrigger.Arrival,
			Weight = 40f,
			Need = new() { MinSectorsLeft = 1, MaxSectorsLeft = 2, Tech = 1 },
			Title = "The Buyer's Agent",
			Text = "A sleek courier matches your course. \"I represent the Buyer. My client offers an advance: credits now, against a lower price at delivery.\" The terms are already on your screen.",
			Choices =
			[
				new("Take a small advance: the Buyer pays 80% at delivery.")
				{
					Outcomes =
					[
						new() { Text = "The credits arrive before the courier finishes its turn. The contract terms update.", MoneyTech = 1.5f, BuyerPrice = 0.8f, Effect = Game.Effects.Leave },
					],
				},
				new("Take a large advance: the Buyer pays 60% at delivery.")
				{
					Outcomes =
					[
						new() { Text = "\"A pleasure.\" The courier is gone, and so is a good part of your final payday.", MoneyTech = 3f, BuyerPrice = 0.6f, Effect = Game.Effects.Leave },
					],
				},
				new("Decline. You will be paid in full or not at all.")
				{
					Outcomes =
					[
						new() { Text = "\"As you wish. My client will be waiting.\"", Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
