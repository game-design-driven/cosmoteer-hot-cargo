// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CodesFence : Story
{
	[Id("codes_fence")] readonly Page codesFence = new();

	public override void Define()
	{
		codesFence.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Station,
			HailLine = "Sell corporate access codes.",
			MaxPerRun = 0,
			Need = new() { Resources = [new(Game.Resources.YardenZamir.AccessCodes, 1)] },
			Title = "Off the Books",
			Text = "The dock officer reads the first line of the codes and stops. \"I know a buyer. Half a job's pay, no questions.\"",
			Choices =
			[
				new("Sell the codes.")
				{
					Cost = new() { Resources = [new(Game.Resources.YardenZamir.AccessCodes, 1)] },
					Outcomes =
					[
						new() { Text = "The codes change hands. Nobody logs it.", Money = 0.5f },
					],
				},
				new("Not now.")
				{
					Outcomes =
					[
						new() { Text = "\"Come back when you need the money.\"" },
					],
				},
			],
		});
	}
}
