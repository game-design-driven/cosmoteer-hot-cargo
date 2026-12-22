using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class OldHandshake : Story
{
	[Id("old_handshake")] readonly Page oldHandshake = new();

	public override void Define()
	{
		oldHandshake.Is(new()
		{
			Trigger = EventTrigger.Signal,
			Title = "Old Handshake",
			Text = "The signal repeats a corporate authentication request. It is old, very old. In your vault, the stolen tech starts to hum in answer.",
			Choices =
			[
				new("Let the stolen tech answer: open the cache and wake its guard.")
				{
					Need = new() { Tech = 1, VaultSpace = 1 },
					Outcomes =
					[
						new() { Text = "A hidden cache opens: a sealed crate, the same make as yours. The answer goes out on every corporate band, and the guard of the cache powers up.", Tech = 1, Heat = 20f, Spawn = EventSpawns.Drone },
					],
				},
				new("Record it and sell the recording.")
				{
					Outcomes =
					[
						new() { Text = "A data broker pays well for old corporate codes.", Money = 0.3f },
					],
				},
				new("Move on.")
				{
					Outcomes =
					[
						new() { Text = "The request repeats behind you, patient as ever." },
					],
				},
			],
		});
	}
}
