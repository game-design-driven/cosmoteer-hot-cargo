// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

/// <summary>Run flags: a page sets one, another page or a chain row reads it (spec 22). The ID is the flag name.</summary>
sealed class RunFlags : Story
{
	[Id("defector")] public static readonly Flag Defector = new();
	[Id("fake_codes")] public static readonly Flag FakeCodes = new();
	[Id("magpies_paid")] public static readonly Flag MagpiesPaid = new();
	[Id("relic_taken")] public static readonly Flag RelicTaken = new();
	[Id("riddle_met")] public static readonly Flag RiddleMet = new();

	public override void Define() { }
}
