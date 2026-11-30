// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class ResearchTrade : Story
{
	[Id("research_trade")] readonly Page researchTrade = new();

	public override void Define()
	{
		researchTrade.Is(new()
		{
			Trigger = EventTrigger.Station,
			Offer = OfferKind.ResearchTrade,
			Weight = 8f,
			Need = new() { Tech = 2 },
			Title = "The Archive",
			Text = $"The station's research office has seen your manifest. \"Our archive for your cargo: {Token.OfferTechs}. You would pay {Token.OfferValue} for that research anywhere else.\"",
			Choices =
			[
				new($"Trade {Token.OfferUnits} (worth {Token.OfferWorth}) for research worth {Token.OfferValue}.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { OfferUnits = true },
					Outcomes =
					[
						new() { Text = "The archive loads into your shipyard computers. New parts are ready to build.", UnlockOffer = true },
					],
				},
				new("Keep the crates.")
				{
					Outcomes =
					[
						new() { Text = "\"The archive will be here.\"" },
					],
				},
			],
		});
	}
}
