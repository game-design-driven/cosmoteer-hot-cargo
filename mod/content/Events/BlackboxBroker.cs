// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class BlackboxBroker : Story
{
	[Id("blackbox_broker")] readonly Page blackboxBroker = new();

	public override void Define()
	{
		blackboxBroker.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the flight recorder.",
			MaxPerRun = 0,
			Need = new() { Resources = [new(Game.Resources.YardenZamir.FlightRecorder, 1)] },
			Title = "The Black Box: The Broker",
			Text = "The broker's man waits at the airlock with a padded case. Your navigator asks for one minute with the recorder first.",
			Choices =
			[
				new("Hand it over.")
				{
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.FlightRecorder, 1)] },
					Outcomes =
					[
						new() { Text = "The case snaps shut. Your navigator got the logs, and your pay waits at the station.", HandOver = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"The broker doesn't like to wait.\"" },
					],
				},
			],
		});
	}
}
