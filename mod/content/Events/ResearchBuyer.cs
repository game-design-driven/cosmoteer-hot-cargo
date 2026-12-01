using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class ResearchBuyer : Story
{
	[Id("research_buyer")] readonly Page researchBuyer = new();

	public override void Define()
	{
		// Spec 1815: the broker's ship hails and carries the page; it leaves after the answer.
		researchBuyer.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Carrier = EventSpawns.BrokerShip,
			Offer = OfferKind.ResearchSale,
			Weight = 6f,
			Need = new() { MinSector = 2 },
			Title = "Data Broker",
			Text = $"A sleek research ship hails. \"Your shipyard data on {Token.OfferTechs} is worth {Token.OfferPrice} to my clients. A copy, nothing more. You keep the originals.\"",
			Choices =
			[
				new($"Sell copies for {Token.OfferPrice}.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 80f, Text = "The transfer takes a minute. The payment takes less.", OfferPrice = true, Effect = Game.Effect("leave") },
						new() { Weight = 20f, WeightPerHeat = 0.2f, Text = "The broker pays, but the transfer carried a corporate tracker.", OfferPrice = true, Heat = 15f, Effect = Game.Effect("leave") },
					],
				},
				new("Keep your data.")
				{
					Outcomes =
					[
						new() { Text = "\"Another time, perhaps.\"", Effect = Game.Effect("leave") },
					],
				},
			],
		});
	}
}
