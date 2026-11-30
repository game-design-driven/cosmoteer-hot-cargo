// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class TollGate : Story
{
	[Id("toll_gate")] readonly Page tollGate = new();

	public override void Define()
	{
		// Spec 2420: the toll gunship hails and carries the page; it leaves after the toll or the run.
		// Spec 811: one toll is the old money cost (0.3 + 0.01 per heat money units); steel and crew count too.
		tollGate.Is(new()
		{
			Carrier = EventSpawns.TollGunship,
			Trigger = EventTrigger.Arrival,
			Need = new() { MinSector = 2 },
			Title = "Pirate Toll Gate",
			Text = "Mines across the lane and pirate gunships at the gap. \"Toll gate. We know who you are, and we know the corporation pays for sightings. The hotter you are, the more you pay.\"",
			Options =
			[
				new("Credits")
				{
					Pay = PayKind.Money,
					Unit = 0.3f,
					UnitPerHeat = 0.01f,
					MinUnits = 0.25f,
					MaxUnits = 2f,
					StepUnits = 0.25f,
				},
				new("Steel")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resources.Steel,
					Unit = 30f,
					UnitPerTier = 6f,
					MinUnits = 0.5f,
					MaxUnits = 2f,
					StepUnits = 0.5f,
				},
				new("Crew who join them")
				{
					Pay = PayKind.Crew,
					MinUnits = 1f,
					MaxUnits = 4f,
					Points = 0.5f,
				},
			],
			OfferLine = "Your payment: {0}% of the toll.",
			Choices =
			[
				new("Pay the toll.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "They wave you through. \"You pay better than the corporation. For now.\"", Effect = Game.Effects.Leave },
					],
				},
				new("Pay double, and they report you heading the wrong way.")
				{
					NeedPoints = 2f,
					Outcomes =
					[
						new() { Text = "The pirates sell the corporation a sighting three systems off. Everyone gets paid, except the corporation.", Heat = -20f, Effect = Game.Effects.Leave },
					],
				},
				new("Run the gate.")
				{
					Outcomes =
					[
						new() { Text = "You punch through the minefield. The gunships open fire, and their sighting goes out anyway.", Heat = 15f, Spawn = EventSpawns.TollGuards, Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
