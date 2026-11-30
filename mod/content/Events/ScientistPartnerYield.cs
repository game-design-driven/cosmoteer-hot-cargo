// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class ScientistPartnerYield : Story
{
	[Id("scientist_partner_yield")] readonly Page scientistPartnerYield = new();

	public override void Define()
	{
		scientistPartnerYield.Is(new()
		{
			MaxPerRun = 0,
			Title = "I Yield",
			Text = "\"Enough! You fight fair, and you fight well. Maybe my partner chose well after all. Let me join your crew. I know a lab as well as they did.\"",
			Choices =
			[
				new("Welcome aboard.")
				{
					Need = new() { Bunks = 1 },
					Outcomes =
					[
						new() { Text = "The partner sends their ship home and comes aboard.", Effect = Game.Effects.PartnerJoin },
					],
				},
				new("Go home.")
				{
					Outcomes =
					[
						new() { Text = "\"As you wish.\" The ship turns away.", Effect = Game.Effects.PartnerHome },
					],
				},
			],
		});
	}
}
