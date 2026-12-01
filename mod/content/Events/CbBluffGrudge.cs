using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CbBluffGrudge : Story
{
	[Id("cb_bluff_grudge")] readonly Page cbBluffGrudge = new();

	public override void Define()
	{
		cbBluffGrudge.Is(new()
		{
			Trigger = EventTrigger.Callback,
			CallbackChance = 0.15f,
			Recalls = MemoryKind.Bluffed,
			Carrier = EventSpawns.Returning,
			Title = "That Wasn't All",
			Text = $"{Token.MemShip} hails you. \"That was all you had, you said at {Token.MemSystem}. Our scanners say otherwise. One more crate, and we stay fooled.\"",
			Choices =
			[
				new("Hand over a crate.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "\"Now that's honest.\" They log you as clean.", Effect = Game.Effect("leave") },
					],
				},
				new("Come and take it.")
				{
					Outcomes =
					[
						new() { Text = $"{Token.MemShip} pulls back and calls it in. A corporate patrol drops in.", Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effect("leave") },
					],
				},
			],
		});
	}
}
