using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CleanRecord : Story
{
	[Id("clean_record")] readonly Page cleanRecord = new();

	public override void Define()
	{
		// Spec 811, 2622: credits or a crate clear it for sure; a crate also cuts heat by 5.
		cleanRecord.Is(new()
		{
			Trigger = EventTrigger.Wanted,
			Need = new() { Wanted = true },
			Title = "A Clean Record",
			Text = "A private channel opens. \"The local police want you, and the corporation is right behind them. I can fix the first problem. Records are only numbers.\"",
			Options =
			[
				new("Credits")
				{
					Pay = PayKind.Money,
					Unit = 0.5f,
					UnitPerHeat = 0.01f,
				},
				new("One crate")
				{
					Pay = PayKind.Tech,
					Need = new() { Tech = 1 },
					Effect = new() { Text = "A crate buys a lot of silence. The forger forgets the corporation's number.", Heat = -5f },
				},
			],
			Choices =
			[
				new("Buy the clean record: the police stop looking.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "Your file goes quiet. The police stop looking.", ClearWanted = true },
					],
				},
				new("Handle it yourself.")
				{
					Outcomes =
					[
						new() { Text = "\"Your call. The offer stands while you last.\"" },
					],
				},
			],
		});
	}
}
