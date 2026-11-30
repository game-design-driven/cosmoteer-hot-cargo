// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class PrototypeBroker : Story
{
	[Id("prototype_broker")] readonly Page prototypeBroker = new();

	public override void Define()
	{
		// Spec 1121: a clear deal, not a gamble. More money, and the broker sells your hull number to make it back.
		prototypeBroker.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the prototype core.",
			MaxPerRun = 0,
			Need = new() { Resources = [new(Game.Resources.YardenZamir.PrototypeCoreCargo, 1)] },
			Title = "Prototype Retrieval: The Broker",
			Text = "The broker runs a scanner over the core twice. \"Intact. Good. My client will be pleased.\"",
			Choices =
			[
				new("Hand it over.")
				{
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.PrototypeCoreCargo, 1)] },
					Outcomes =
					[
						new() { Text = "The core goes into a shielded crate. Your pay waits at the station.", HandOver = true },
					],
				},
				new("Ask for more. The broker will make it back off you.")
				{
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.PrototypeCoreCargo, 1)] },
					Outcomes =
					[
						new() { Text = "The broker adds to the price, then sells your hull number to the corporation for the difference.", Money = 0.5f, Heat = 10f, HandOver = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"Don't take it far.\"" },
					],
				},
			],
		});
	}
}
