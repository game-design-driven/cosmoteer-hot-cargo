// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class DerelictSurvey : Story
{
	[Id("derelict_survey")] readonly Page derelictSurvey = new();

	public override void Define()
	{
		derelictSurvey.Is(new()
		{
			Trigger = EventTrigger.Signal,
			Wreck = "survey_wreck",
			Title = "Derelict Survey Ship",
		});
	}
}
