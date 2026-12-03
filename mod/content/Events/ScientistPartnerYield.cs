using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;
using Slots = HotCargo.Core.Slots;

sealed class ScientistPartnerYield : Story
{
	[Id("scientist_partner_yield")] readonly Page scientistPartnerYield = new();

	public override void Define()
	{
		scientistPartnerYield.Is(new()
		{
			Slot = Slots.Scientist.PartnerYield,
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
						new() { Text = "The partner sends their ship home and comes aboard.", Effect = Game.Effect("partner_join") },
					],
				},
				new("Go home.")
				{
					Outcomes =
					[
						new() { Text = "\"As you wish.\" The ship turns away.", Effect = Game.Effect("partner_home") },
					],
				},
			],
		});
	}
}
