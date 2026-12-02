using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;
using Slots = HotCargo.Core.Slots;

sealed class ScientistRevenge : Story
{
	[Id("scientist_revenge")] readonly Page scientistRevenge = new();

	public override void Define()
	{
		scientistRevenge.Is(new()
		{
			Slot = Slots.Scientist.Revenge,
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
