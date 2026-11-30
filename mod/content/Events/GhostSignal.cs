// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class GhostSignal : Story
{
	[Id("ghost_signal")] readonly Page ghostSignal = new();

	public override void Define()
	{
		ghostSignal.Is(new()
		{
			Trigger = EventTrigger.Signal,
			Weight = 2f,
			MaxPerRun = 0,
			Title = "Ghost Signal",
			Text = "The signal fades as you arrive. Whatever sent it is gone. Only scattered debris remains.",
			Choices =
			[
				new("Sweep the debris.")
				{
					Outcomes =
					[
						new() { Text = "Your crew collects what is worth collecting.", Resources = [new(Game.Resources.Steel, 10, 2f)] },
					],
				},
				new("Move on.")
				{
					Outcomes =
					[
						new() { Text = "You leave the debris to drift." },
					],
				},
			],
		});
	}
}
