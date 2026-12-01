using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CbPirateDebt : Story
{
	[Id("cb_pirate_debt")] readonly Page cbPirateDebt = new();

	public override void Define()
	{
		cbPirateDebt.Is(new()
		{
			Trigger = EventTrigger.Callback,
			CallbackChance = 0.4f,
			Recalls = MemoryKind.SparedPirate,
			Carrier = EventSpawns.Returning,
			Title = "Pirate's Honor",
			Text = $"{Token.MemShip} hails you. \"You let us run at {Token.MemSystem}. Pirates pay their debts, whatever they say about us.\" Their cargo bay opens on a stack of crates.",
			Choices =
			[
				new("Take the crates.")
				{
					Outcomes =
					[
						new() { Text = "They push the crates out: processors and steel, no questions asked.", DropNear = Game.Tag("hc_ev_carrier"), Resources = [new(Game.Resource("processor"), 2, 1f), new(Game.Resource("steel"), 20, 4f)], Effect = Game.Effect("leave") },
					],
				},
				new("Keep your crates.")
				{
					Outcomes =
					[
						new() { Text = "\"Suit yourself.\" They close the bay and go.", Effect = Game.Effect("leave") },
					],
				},
			],
		});
	}
}
