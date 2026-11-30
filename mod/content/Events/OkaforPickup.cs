// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class OkaforPickup : Story
{
	[Id("okafor_pickup")] readonly Page okaforPickup = new();

	public override void Define()
	{
		okaforPickup.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Get Okafor out.",
			MaxPerRun = 0,
			Title = "The Quiet Defector: The Airlock",
			Text = "The escorts are scrap. Sabine Okafor waits at the transport's airlock in a pressure suit. \"Get me out before they wipe the logs.\" Behind her, the hold is stacked with processor crates.",
			Choices =
			[
				new("Bring her aboard.")
				{
					Need = new() { Bunks = 1 },
					Outcomes =
					[
						new() { Text = "She crosses on a tether with one bag and takes a bunk.", Crew = 1, HandOver = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"Hurry. Somebody will miss me.\"" },
					],
				},
			],
		});
	}
}
