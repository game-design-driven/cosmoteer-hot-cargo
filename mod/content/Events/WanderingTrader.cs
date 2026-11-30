// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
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
					Resource = Game.Resources.Steel,
					Unit = 40f,
					MinUnits = 1f,
					MaxUnits = 3f,
					Points = 1f,
					Effect = new() { Resources = [new(Game.Resources.Processor, 1)] },
				},
				new("10 coils for 10 tristeel")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resources.Coil,
					Unit = 10f,
					MinUnits = 1f,
					MaxUnits = 3f,
					Points = 1f,
					Effect = new() { Resources = [new(Game.Resources.Tristeel, 10)] },
				},
				new("40 hyperium for 1 diamond")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resources.Hyperium,
					Unit = 40f,
					MinUnits = 1f,
					MaxUnits = 3f,
					Points = 1f,
					Effect = new() { Resources = [new(Game.Resources.Diamond, 1)] },
				},
			],
			Choices =
			[
				new("Make the trades.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "The crates change hulls. \"Pleasure.\" The trader spins up its drive.", Effect = Game.Effects.Leave },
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
