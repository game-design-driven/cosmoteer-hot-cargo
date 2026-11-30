using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class HunterWreck : Story
{
	[Id("hunter_wreck")] readonly Page hunterWreck = new();

	public override void Define()
	{
		hunterWreck.Is(new()
		{
			Trigger = EventTrigger.Signal,
			Need = new() { MinSector = 3 },
			Wreck = "hunter_wreck",
			Title = "Hunter Wreck",
		});
	}
}
