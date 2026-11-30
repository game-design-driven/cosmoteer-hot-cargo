// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class RelicShip : Story
{
	[Id("relic_ship")] readonly Page relicShip = new();

	public override void Define()
	{
		relicShip.Is(new()
		{
			Trigger = EventTrigger.Relic,
			MaxPerRun = 0,
			Need = new() { NotFlags = [RunFlags.RelicTaken] },
			Title = "Dead Courier",
			Text = "The hull is cold, but your vault is sure: a crate like yours is aboard. Another crew stole from the corporation and never made it out.",
			Choices =
			[
				new("Recover the crate.")
				{
					Gamble = true,
					Need = new() { VaultSpace = 1 },
					Outcomes =
					[
						new() { Weight = 85f, Text = "You carry the crate home. Your vault takes it like it was always yours.", Tech = 1, SetFlags = [RunFlags.RelicTaken] },
						new() { Weight = 15f, WeightPerHeat = 0.1f, Text = "You get the crate, but the corporation left a watcher on the wreck. It wakes as you leave.", Tech = 1, SetFlags = [RunFlags.RelicTaken], Spawn = EventSpawns.CorporatePatrol },
					],
				},
				new("Leave it for now.")
				{
					Outcomes =
					[
						new() { Text = "The crate will wait. Its owners are not coming back." },
					],
				},
			],
		});
	}
}
