// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class HunterIntel : Story
{
	[Id("hunter_intel")] readonly Page hunterIntel = new();

	public override void Define()
	{
		// Spec 2230: the line only sells a heat cut, so it hides while the paid heat cuts are closed.
		hunterIntel.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.FactionShip,
			HailLine = "Ask about hunters nearby.",
			MaxPerRun = 0,
			Need = new() { MinHeat = 10f, HeatBuyOpen = true },
			Title = "Patrol Chatter",
			Text = "The pilot shrugs. \"Corporate ships? We see them. Information costs, though.\"",
			Choices =
			[
				new("Pay for their patrol logs.")
				{
					Cost = new() { Money = 0.2f },
					Outcomes =
					[
						new() { Text = "They send the corporate patrol routes. You plot around them.", Heat = -8f },
					],
				},
				new("Never mind.")
				{
					Outcomes =
					[
						new() { Text = "The channel closes." },
					],
				},
			],
		});
	}
}
