// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class RefugeeConvoy : Story
{
	[Id("refugee_convoy")] readonly Page refugeeConvoy = new();

	public override void Define()
	{
		// Spec 2420: the refugees' crew transport hails and carries the page; it jumps on after the answer.
		// Spec 811: each refugee and each share of fuel has its own effects; two refugees or one share is the old choice.
		refugeeConvoy.Is(new()
		{
			Carrier = EventSpawns.ConvoyLead,
			Trigger = EventTrigger.Arrival,
			Need = new() { MinSector = 3 },
			Title = "Refugee Convoy",
			Text = "An overloaded crew transport limps along the lane: miners and their families, running from a corporate company town. Its captain hails you. \"The corporation searches every convoy now. Please.\"",
			Options =
			[
				new("Take refugees aboard")
				{
					Unit = 1f,
					MinUnits = 1f,
					MaxUnits = 4f,
					ValueText = "{0} people",
					Points = 0.5f,
					Effect = new() { Text = "Some of the miners know their way around a reactor and work for their passage. The corporation will search your hull too.", Crew = 1, Fame = 0.15f, Reputation = 0.5f, Heat = 5f },
				},
				new("Fuel and food for the trip")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resources.Hyperium,
					Unit = 15f,
					UnitPerTier = 3f,
					MinUnits = 0.5f,
					MaxUnits = 2f,
					StepUnits = 0.5f,
					Effect = new() { Fame = 0.3f, Reputation = 1f },
				},
			],
			Choices =
			[
				new("Help them.")
				{
					NeedPoints = 0.5f,
					Outcomes =
					[
						new() { Text = "The captain salutes as they turn for the jump point. The locals will hear about this.", Effect = Game.Effects.Leave },
					],
				},
				new("Sell their position to the corporation.")
				{
					Outcomes =
					[
						new() { Text = "The corporation pays, and for a few hours its cutters chase someone else. Nobody in this system will forget who sold the convoy.", Money = 1f, Heat = -15f, Fame = -0.5f, Reputation = -2f, Effect = Game.Effects.Leave },
					],
				},
				new("Wish them luck and fly on.")
				{
					Outcomes =
					[
						new() { Text = "You leave them to the lane.", Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
