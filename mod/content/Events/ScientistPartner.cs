// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class ScientistPartner : Story
{
	[Id("scientist_partner")] readonly Page scientistPartner = new();

	public override void Define()
	{
		scientistPartner.Is(new()
		{
			MaxPerRun = 0,
			Title = "A Challenge",
			Text = "A heavy ship drops out of FTL and hails. \"My partner flew with you, and now they are dead. Your careless command killed them. Face me, captain: your ship against mine. No one else joins in.\"",
			Choices =
			[
				new("We accept.")
				{
					Outcomes =
					[
						new() { Text = "\"Good. One ship against one ship.\"", Effect = Game.Effects.PartnerAccept },
					],
				},
				new("We decline.")
				{
					Outcomes =
					[
						new() { Text = "\"Then you are a coward as well.\"", Effect = Game.Effects.PartnerDecline },
					],
				},
			],
		});
	}
}
