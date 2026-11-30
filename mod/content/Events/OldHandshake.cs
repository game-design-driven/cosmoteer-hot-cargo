// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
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
				new("Let the stolen tech answer.")
				{
					Gamble = true,
					Need = new() { Tech = 1, VaultSpace = 1 },
					Outcomes =
					[
						new() { Weight = 35f, Text = "A hidden cache opens. Inside: a sealed crate, the same make as the ones in your vault.", Tech = 1 },
						new() { Weight = 35f, Text = "A dormant security drone powers up and turns toward you.", Spawn = EventSpawns.Drone },
						new() { Weight = 30f, Text = "The answer goes out on every corporate band at once.", Heat = 20f },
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
