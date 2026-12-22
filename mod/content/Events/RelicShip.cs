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
			Text = "The hull is cold, but your vault is sure: a crate like yours is aboard. Another crew stole from the corporation and never made it out. A corporate watcher sits on the wreck, asleep.",
			Choices =
			[
				new("Recover the crate, and wake the patrol that watches the wreck.")
				{
					Need = new() { VaultSpace = 1 },
					Outcomes =
					[
						new() { Text = "You get the crate. The watcher wakes as you leave, and it calls its patrol.", Tech = 1, SetFlags = [RunFlags.RelicTaken], Spawn = EventSpawns.CorporatePatrol },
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
