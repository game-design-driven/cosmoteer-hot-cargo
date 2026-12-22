using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class StrandedFreighter : Story
{
	[Id("stranded_freighter")] readonly Page strandedFreighter = new();

	public override void Define()
	{
		// Spec 2420: the dry freighter hails and carries the page; it jumps out once it has fuel.
		// The pay scales with the fuel sold: one share pays the old price.
		strandedFreighter.Is(new()
		{
			Carrier = EventSpawns.DryFreighter,
			Trigger = EventTrigger.Arrival,
			Title = "Running on Empty",
			Text = "A freighter drifts dead in the lane, its captain hailing on every channel. \"We're dry. Give us enough hyperium to reach the next station and we'll pay what we can.\"",
			Options =
			[
				new("Hyperium")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resource("hyperium"),
					Unit = 20f,
					UnitPerTier = 5f,
					MinUnits = 0.25f,
					MaxUnits = 2f,
					StepUnits = 0.25f,
				},
			],
			OfferLine = "Fuel to reach the station: {0}% of what they need.",
			Choices =
			[
				new("Give them the fuel.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "The captain thanks you, then lowers her voice. \"Corporate cutters asked about a ship like yours. I'll tell them you went the other way.\"", Fame = 0.4f, Heat = -10f, Effect = Game.Effect("leave") },
					],
				},
				new("Sell it to them at three times the price.")
				{
					NeedPoints = 0.25f,
					ScaleByPoints = true,
					Outcomes =
					[
						new() { Text = "They pay, and then file a report about you on an open channel.", Money = 0.95f, Heat = 8f, Effect = Game.Effect("leave") },
					],
				},
				new("Take their cargo instead.")
				{
					Outcomes =
					[
						new() { Text = "Their hold is full of machine parts. Their distress call now has your ship's name in it.", Resources = [new(Game.Resource("steel"), 20, 4f), new(Game.Resource("coil"), 6, 1f)], Heat = 15f },
					],
				},
				new("Leave them.")
				{
					Outcomes =
					[
						new() { Text = "Their hails follow you for a while, then stop." },
					],
				},
			],
		});
	}
}
