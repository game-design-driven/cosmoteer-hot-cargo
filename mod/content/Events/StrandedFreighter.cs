// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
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
					Resource = Game.Resources.Hyperium,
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
						new() { Text = "The captain thanks you, then lowers her voice. \"Corporate cutters asked about a ship like yours. I'll tell them you went the other way.\"", Fame = 0.4f, Heat = -10f, Effect = Game.Effects.Leave },
					],
				},
				new("Sell it to them at three times the price.")
				{
					Gamble = true,
					NeedPoints = 0.25f,
					ScaleByPoints = true,
					Outcomes =
					[
						new() { Weight = 70f, Text = "They pay. They do not thank you.", Money = 0.8f, Effect = Game.Effects.Leave },
						new() { Weight = 30f, Text = "They pay, and then file a report about you on an open channel.", Money = 0.8f, Heat = 8f, Effect = Game.Effects.Leave },
					],
				},
				new("Take their cargo instead.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 60f, Text = "Their hold is full of machine parts. Their distress call now has your ship's name in it.", Resources = [new(Game.Resources.Steel, 30, 6f), new(Game.Resources.Coil, 10, 2f)], Heat = 15f },
						new() { Weight = 40f, Text = "Ships answer their call before you finish. They are not police.", Spawn = EventSpawns.Raiders, Heat = 10f },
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
