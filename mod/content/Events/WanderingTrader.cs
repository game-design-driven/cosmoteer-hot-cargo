using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class WanderingTrader : Story
{
	[Id("wandering_trader")] readonly Page wanderingTrader = new();

	public override void Define()
	{
		wanderingTrader.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 5f,
			Carrier = EventSpawns.Trader,
			Title = "Wandering Trader",
			Text = "A battered hauler, its hold full of odd goods, hails you. \"I trade, I don't haggle. These rates are good for today only.\"",
			Options =
			[
				new("40 steel for 1 processor")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resource("steel"),
					Unit = 40f,
					MinUnits = 1f,
					MaxUnits = 3f,
					Points = 1f,
					Effect = new() { Resources = [new(Game.Resource("processor"), 1)] },
				},
				new("10 coils for 10 tristeel")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resource("coil"),
					Unit = 10f,
					MinUnits = 1f,
					MaxUnits = 3f,
					Points = 1f,
					Effect = new() { Resources = [new(Game.Resource("tristeel"), 10)] },
				},
				new("40 hyperium for 1 diamond")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resource("hyperium"),
					Unit = 40f,
					MinUnits = 1f,
					MaxUnits = 3f,
					Points = 1f,
					Effect = new() { Resources = [new(Game.Resource("diamond"), 1)] },
				},
			],
			Choices =
			[
				new("Make the trades.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "The crates change hulls. \"Pleasure.\" The trader spins up its drive.", Effect = Game.Effect("leave") },
					],
				},
				new("Not today.")
				{
					Outcomes =
					[
						new() { Text = "\"Your loss. I won't pass this way again.\"" },
					],
				},
			],
		});
	}
}
