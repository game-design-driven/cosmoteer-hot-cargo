using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CbSpared : Story
{
	[Id("cb_spared")] readonly Page cbSpared = new();

	public override void Define()
	{
		cbSpared.Is(new()
		{
			Trigger = EventTrigger.Callback,
			CallbackChance = 0.4f,
			Recalls = MemoryKind.Spared,
			Carrier = EventSpawns.Returning,
			JoinDeal = true,
			Title = "An Old Debt",
			Text = $"{Token.MemShip} hails you. \"You let us live at {Token.MemSystem}. We have not forgotten. Say the word.\" {Token.JoinDeal}",
			Choices =
			[
				new("Fly with us.")
				{
					Cost = new() { JoinDeal = true },
					Outcomes =
					[
						new() { Text = "They paint your colors over their old ones.", Effect = Game.Effect("join") },
					],
				},
				new("Share what you can spare.")
				{
					Outcomes =
					[
						new() { Text = "They send over a share of their pay.", Money = 0.5f, Effect = Game.Effect("leave") },
					],
				},
				new("Tell the patrols you saw us go the other way.")
				{
					Outcomes =
					[
						new() { Text = "\"Consider it done.\" Their report sends the corporation the wrong way.", Heat = -10f, Effect = Game.Effect("leave") },
					],
				},
				new("Go in peace.")
				{
					Outcomes =
					[
						new() { Text = "\"Fair skies, then.\"", Effect = Game.Effect("leave") },
					],
				},
			],
		});
	}
}
