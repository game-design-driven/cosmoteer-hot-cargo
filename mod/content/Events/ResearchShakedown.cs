using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class ResearchShakedown : Story
{
	[Id("research_shakedown")] readonly Page researchShakedown = new();

	public override void Define()
	{
		// Spec 1815: the rival lab's science ship hails and carries the page; it leaves after the answer.
		researchShakedown.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Carrier = EventSpawns.LabShip,
			Offer = OfferKind.ResearchTrade,
			Weight = 6f,
			WeightPerHeat = 0.1f,
			Need = new() { MinSector = 2, Tech = 2 },
			Title = "A Lab That Won't Take No",
			Text = $"A rival lab's science ship hails. \"We want samples of what you stole. {Token.OfferUnits} for our research: {Token.OfferTechs}. Refuse, and the corporation hears where you are.\"",
			Choices =
			[
				new($"Trade {Token.OfferUnits} (worth {Token.OfferWorth}) for research worth {Token.OfferValue}.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { OfferUnits = true },
					Outcomes =
					[
						new() { Text = "The samples go over. The research comes back, and the lab keeps its mouth shut.", UnlockOffer = true, Effect = Game.Effect("leave") },
					],
				},
				new("Pay them to forget you.")
				{
					Cost = new() { Money = 0.6f },
					Outcomes =
					[
						new() { Text = "\"Credits work too.\" The channel closes.", Effect = Game.Effect("leave") },
					],
				},
				new("Refuse.")
				{
					Outcomes =
					[
						new() { Text = "They keep their word. Your position goes out on a corporate band.", Heat = 20f, Effect = Game.Effect("leave") },
					],
				},
			],
		});
	}
}
