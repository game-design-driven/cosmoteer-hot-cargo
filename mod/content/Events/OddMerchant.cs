// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class OddMerchant : Story
{
	[Id("odd_merchant")] readonly Page oddMerchant = new();

	public override void Define()
	{
		// Spec 2420: the merchant's ship hails and carries the page; it leaves after the answer.
		oddMerchant.Is(new()
		{
			Carrier = EventSpawns.OddMerchant,
			Trigger = EventTrigger.Arrival,
			Title = "The Odd Merchant",
			Text = "A ship made of three hulls welded together pulls alongside. Its owner grins through the comm. \"Mystery crate! Could be anything. Could be wonderful. No refunds.\"",
			Choices =
			[
				new("Buy the crate.")
				{
					Gamble = true,
					Cost = new() { Money = 0.5f },
					Outcomes =
					[
						new() { Weight = 35f, Text = "Processors, still in the factory wrap.", Resources = [new(Game.Resources.Processor, 15, 3f)] },
						new() { Weight = 20f, Text = "Diamonds. Real ones.", Resources = [new(Game.Resources.Diamond, 10, 2f)] },
						new() { Weight = 20f, Text = "A stowaway climbs out, stretches, and asks where her bunk is.", Crew = 1, Effect = Game.Effects.Leave },
						new() { Weight = 15f, Text = "Scrap. You should have expected that.", Effect = Game.Effects.Leave },
						new() { Weight = 10f, Text = "The crate is empty, except for a blinking corporate tracker. Clever merchant.", Heat = 15f, Effect = Game.Effects.Leave },
					],
				},
				new("Offer him one tech crate for his whole hold.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "He nearly faints. His whole hold is yours, plus every credit on board.", Money = 0.6f, Resources = [new(Game.Resources.Processor, 20, 4f), new(Game.Resources.Steel, 40, 8f)] },
					],
				},
				new("No thanks.")
				{
					Outcomes =
					[
						new() { Text = "\"Your loss!\" The merchant is already hailing someone else.", Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
