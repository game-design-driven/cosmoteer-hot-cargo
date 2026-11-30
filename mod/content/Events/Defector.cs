// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class Defector : Story
{
	[Id("defector")] readonly Page defector = new();

	public override void Define()
	{
		// Spec 2420: Varga's escape pod hails and carries the page; it leaves after the answer.
		defector.Is(new()
		{
			Carrier = EventSpawns.EscapePod,
			Trigger = EventTrigger.Arrival,
			Need = new() { MinSector = 3 },
			Title = "The Defector",
			Text = "An escape pod with a corporate logo hails you on a private band. \"My name is Dr. Ines Varga. I helped design what you stole. Get me out of here and I can make those tracking tags go quiet.\"",
			Choices =
			[
				new("Bring her aboard.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 75f, Text = "Varga goes straight to your vault with a toolkit. An hour later the tags whisper instead of shout.", Crew = 1, Heat = -20f, SetFlags = [RunFlags.Defector], Effect = Game.Effects.Leave },
						new() { Weight = 25f, WeightPerHeat = 0.2f, Text = "Varga smiles as the hatch seals. \"Sorry. They have my family.\" Her pod beacon was never off.", Heat = 25f, Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effects.Leave },
					],
				},
				new("Turn her in for the reward.")
				{
					Outcomes =
					[
						new() { Text = "The corporation pays bounties, even to thieves. It also notes the hull that collected one.", Money = 1f, Heat = 15f, Effect = Game.Effects.Leave },
					],
				},
				new("Leave the pod drifting.")
				{
					Outcomes =
					[
						new() { Text = "Her voice cuts off as you leave comms range." },
					],
				},
			],
		});
	}
}
