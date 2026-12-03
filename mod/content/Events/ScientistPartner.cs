using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;
using Slots = HotCargo.Core.Slots;

sealed class ScientistPartner : Story
{
	[Id("scientist_partner")] readonly Page scientistPartner = new();

	public override void Define()
	{
		scientistPartner.Is(new()
		{
			Slot = Slots.Scientist.Partner,
			MaxPerRun = 0,
			Title = "A Challenge",
			Text = "A heavy ship drops out of FTL and hails. \"My partner flew with you, and now they are dead. Your careless command killed them. Face me, captain: your ship against mine. No one else joins in.\"",
			Choices =
			[
				new("We accept.")
				{
					Outcomes =
					[
						new() { Text = "\"Good. One ship against one ship.\"", Effect = Game.Effect("partner_accept") },
					],
				},
				new("We decline.")
				{
					Outcomes =
					[
						new() { Text = "\"Then you are a coward as well.\"", Effect = Game.Effect("partner_decline") },
					],
				},
			],
		});
	}
}
