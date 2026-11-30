// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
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
