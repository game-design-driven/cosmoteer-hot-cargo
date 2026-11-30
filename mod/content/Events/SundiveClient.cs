// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class SundiveClient : Story
{
	[Id("sundive_client")] readonly Page sundiveClient = new();

	public override void Define()
	{
		sundiveClient.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the recorder.",
			MaxPerRun = 0,
			Need = new() { Resources = [new(Game.Resources.YardenZamir.FlightRecorder, 1)] },
			Title = "Sundive: The Client",
			Text = "The client's tech checks the recorder for heat damage. \"It held. That's what we paid for.\"",
			Choices =
			[
				new("Hand it over.")
				{
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.FlightRecorder, 1)] },
					Outcomes =
					[
						new() { Text = "The recorder goes into a cold case. Your pay waits at the station.", HandOver = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"Don't take long. It's still warm.\"" },
					],
				},
			],
		});
	}
}
