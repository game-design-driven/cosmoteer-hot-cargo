// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class ScientistRevenge : Story
{
	[Id("scientist_revenge")] readonly Page scientistRevenge = new();

	public override void Define()
	{
		scientistRevenge.Is(new()
		{
			MaxPerRun = 0,
			Title = "Revenge",
			Text = "\"You could not even fight fair. Now you face all of us. This is for my partner.\"",
			Choices =
			[
				new("Bring it on.")
				{
					Outcomes =
					[
						new() { Text = "Their guns swing toward you." },
					],
				},
			],
		});
	}
}
