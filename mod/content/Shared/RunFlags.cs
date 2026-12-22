using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

/// <summary>Run flags: a page sets one, another page or a chain row reads it (spec 22). The ID is the flag name.</summary>
sealed class RunFlags : Story
{
	[Id("fake_codes")] public static readonly Flag FakeCodes = new();
	[Id("relic_taken")] public static readonly Flag RelicTaken = new();
	[Id("riddle_met")] public static readonly Flag RiddleMet = new();

	public override void Define() { }
}
