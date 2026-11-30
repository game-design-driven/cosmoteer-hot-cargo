// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CbRescued : Story
{
	[Id("cb_rescued")] readonly Page cbRescued = new();

	public override void Define()
	{
		cbRescued.Is(new()
		{
			Trigger = EventTrigger.Callback,
			CallbackChance = 0.5f,
			Recalls = MemoryKind.Rescued,
			Carrier = EventSpawns.Trader,
			Title = "Thank-You Run",
			Text = $"{Token.MemShip} hails you. \"You pulled us out of the fire at {Token.MemSystem}. We kept something back for you.\"",
			Choices =
			[
				new("Take the cargo.")
				{
					Outcomes =
					[
						new() { Text = "Steel and coils, with a note: thank you.", Resources = [new(Game.Resources.Steel, 30, 6f), new(Game.Resources.Coil, 10, 2f)], Effect = Game.Effects.Leave },
					],
				},
				new("Put in a quiet word for us.")
				{
					Outcomes =
					[
						new() { Text = "\"We never saw you.\" Their reports send the patrols elsewhere.", Heat = -10f, Effect = Game.Effects.Leave },
					],
				},
				new("Tell your friends about us.")
				{
					Outcomes =
					[
						new() { Text = "Your name gets a good story in every bar on their route.", Fame = 0.3f, Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
