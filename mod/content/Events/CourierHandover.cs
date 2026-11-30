// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CourierHandover : Story
{
	[Id("courier_handover")] readonly Page courierHandover = new();

	public override void Define()
	{
		// The cost is the need: the choice hides while no sealed case is aboard.
		courierHandover.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the case.",
			MaxPerRun = 0,
			Title = "The Hand-Over",
			Text = "A hatch opens, and a gloved hand waits for the case. \"You didn't open it. Right?\"",
			Choices =
			[
				new("Hand over the sealed case.")
				{
					HideIfUnmet = true,
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.SealedCase, 1)] },
					Outcomes =
					[
						new() { Text = "The hatch closes. Your pay waits at the station.", HandOver = true },
					],
				},
				new("Hand over the opened case.")
				{
					Gamble = true,
					HideIfUnmet = true,
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.OpenedCase, 1)] },
					Outcomes =
					[
						new() { Weight = 40f, Text = "The contact does not check the seal. The hatch closes. Your pay waits at the station.", HandOver = true, Chat = true },
						new() { Weight = 30f, Text = "The contact sees the broken seal. \"You looked. That comes out of your pay.\" The station pays 20 % less.", HandOver = true, HandOverPay = 0.8f, Chat = true },
						new() { Weight = 15f, WeightPerHeat = 0.15f, Text = "The contact sees the broken seal, keeps the case, and opens fire. The job failed.", ContactTurns = ContactReaction.Hostile, Chat = true },
						new() { Weight = 15f, WeightPerHeat = 0.1f, Text = "The contact sees the broken seal and jumps away with the case. The job failed.", ContactTurns = ContactReaction.Leaves, Chat = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"Don't make me wait long.\"" },
					],
				},
			],
		});
	}
}
