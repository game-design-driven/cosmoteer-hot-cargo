// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CleanRecord : Story
{
	[Id("clean_record")] readonly Page cleanRecord = new();

	public override void Define()
	{
		// Spec 811: credits roll like the old fee; a crate makes it sure and cuts heat by 5, as before.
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
					Unit = 0.4f,
					UnitPerHeat = 0.01f,
				},
				new("One crate")
				{
					Pay = PayKind.Tech,
					Need = new() { Tech = 1 },
					Sure = true,
					Effect = new() { Text = "A crate buys a lot of silence. The forger forgets the corporation's number.", Heat = -5f },
				},
			],
			Choices =
			[
				new("Buy the clean record.")
				{
					Gamble = true,
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Weight = 80f, Text = "Your file goes quiet. The police stop looking.", ClearWanted = true },
						new() { Weight = 20f, WeightPerHeat = 0.2f, Text = "The forger takes your payment, then sells your new record to the corporation.", Heat = 15f },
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
