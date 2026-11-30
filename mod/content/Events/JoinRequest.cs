// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class JoinRequest : Story
{
	[Id("join_request")] readonly Page joinRequest = new();

	public override void Define()
	{
		joinRequest.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 5f,
			Carrier = EventSpawns.Recruit,
			Title = "Join Request",
			Text = "A small crew hails you. \"Our captain sold us to the corporation and ran. We heard who you are. Clear our dock debts, and we fly under your colors.\"",
			Choices =
			[
				new("Take them in.")
				{
					Cost = new() { Money = 1f },
					Outcomes =
					[
						new() { Text = "They paint your colors on the hull.", Effect = Game.Effects.Join },
					],
				},
				new("Not now.")
				{
					Outcomes =
					[
						new() { Text = "\"Your loss.\" They turn away." },
					],
				},
			],
		});
	}
}
