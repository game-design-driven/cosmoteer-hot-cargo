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
			MaxPerRun = 0,
			Title = "Derelict Survey Ship",
		});
	}
}
