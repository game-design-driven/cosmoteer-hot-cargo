// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CbRouteSold : Story
{
	[Id("cb_route_sold")] readonly Page cbRouteSold = new();

	public override void Define()
	{
		cbRouteSold.Is(new()
		{
			Trigger = EventTrigger.Callback,
			CallbackChance = 0.2f,
			Recalls = MemoryKind.PaidOff,
			Carrier = EventSpawns.Returning,
			Title = "Sold Out",
			Text = $"{Token.MemShip} hails you, all smiles. \"You paid us well at {Token.MemSystem}. The corporation pays better for your route. Unless you top it.\"",
			Choices =
			[
				new("Top it.")
				{
					Cost = new() { Money = 0.5f },
					Outcomes =
					[
						new() { Text = "\"Pleasure doing business. Twice.\"", Effect = Game.Effects.Leave },
					],
				},
				new("Come and take it.")
				{
					Outcomes =
					[
						new() { Text = $"{Token.MemShip} jumps away. A corporate patrol drops in on its signal.", Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effects.Leave },
					],
				},
				new("Let them talk.")
				{
					Outcomes =
					[
						new() { Text = "Your route goes out on every corporate channel.", Heat = 15f, Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
