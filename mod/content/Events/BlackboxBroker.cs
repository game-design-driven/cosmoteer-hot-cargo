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
			Need = new() { Resources = [new(Game.Resource("yarden_zamir.flight_recorder"), 1)] },
			Title = "The Black Box: The Broker",
			Text = "The broker's man waits at the airlock with a padded case. Your navigator asks for one minute with the recorder first.",
			Choices =
			[
				new("Hand it over.")
				{
					Cost = new() { Resources = [new(Game.Resource("yarden_zamir.flight_recorder"), 1)] },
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
