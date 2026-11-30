// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CbPirateGrudge : Story
{
	[Id("cb_pirate_grudge")] readonly Page cbPirateGrudge = new();

	public override void Define()
	{
		cbPirateGrudge.Is(new()
		{
			Trigger = EventTrigger.Callback,
			CallbackChance = 0.25f,
			Recalls = MemoryKind.SparedPirate,
			Carrier = EventSpawns.Returning,
			Title = "Unfinished Business",
			Text = $"{Token.MemShip} hails you, and this time it brought friends. \"You let us run at {Token.MemSystem}. Our boss calls that a debt. Pay it, or we take it out of your hull.\"",
			Choices =
			[
				new("Pay the boss.")
				{
					Cost = new() { Money = 0.6f },
					Outcomes =
					[
						new() { Text = "They count it twice and peel away.", Effect = Game.Effects.Leave },
					],
				},
				new("Come and take it.")
				{
					Outcomes =
					[
						new() { Text = $"{Token.MemShip} pulls back. Its friends open fire.", Spawn = EventSpawns.TollGuards, Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
