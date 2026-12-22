using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class CorporateCheckpoint : Story
{
	[Id("corporate_checkpoint")] readonly Page corporateCheckpoint = new();
	[Id("checkpoint_caught")] readonly Page checkpointCaught = new();

	public override void Define()
	{
		// Spec 2420: the customs cutter hails and carries the page (and the caught follow-up); it leaves when the matter is settled.
		// Spec 811, 2622: the fee, a crate or the forged codes settle it for sure; the codes add heat -10.
		corporateCheckpoint.Is(new()
		{
			Carrier = EventSpawns.CustomsCutter,
			Trigger = EventTrigger.Arrival,
			Weight = 8f,
			WeightPerHeat = 0.15f,
			Need = new() { MinSector = 2, MinHeat = 10f },
			Title = "Corporate Checkpoint",
			Text = "A corporate customs cutter sits across the jump lane, its scanner already sweeping. \"Unidentified vessel, hold position for a routine cargo inspection.\"\n\nNothing about this is routine.",
			Options =
			[
				new("A private fee for the inspector")
				{
					Pay = PayKind.Money,
					Unit = 0.7f,
				},
				new("One crate as a \"seized sample\"")
				{
					Pay = PayKind.Tech,
					Need = new() { Tech = 1 },
				},
				new("Transmit the forged transponder codes")
				{
					Need = new() { Flags = [RunFlags.FakeCodes] },
					HideIfUnmet = true,
					Effect = new() { Text = "The scanner blinks green. \"Apologies for the delay, Inspector.\" The codes burn out after one use.", Heat = -10f, ClearFlags = [RunFlags.FakeCodes] },
				},
			],
			Choices =
			[
				new("Settle it quietly.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "The inspector waves you through. Your file goes in a drawer, for now.", Heat = -10f, Effect = Game.Effect("leave") },
					],
				},
				// The tech aboard decides, not a roll: with none the first outcome has the only weight, with any the second.
				new("Submit to the scan. An empty vault passes; any tech aboard gets you caught.")
				{
					Outcomes =
					[
						new() { Weight = 1f, WeightPerTech = -1f, Text = "The scanner sweeps the vault twice and finds only old shielding. You fly on.", Effect = Game.Effect("leave") },
						new() { Weight = 0f, WeightPerTech = 1f, Text = "The scanner stops on your vault and stays there.", Next = checkpointCaught },
					],
				},
				new("Run the checkpoint and fight the patrol behind it.")
				{
					Outcomes =
					[
						new() { Text = "You punch through. The cutter was not alone.", Heat = 10f, Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effect("leave") },
					],
				},
			],
		});
		checkpointCaught.Is(new()
		{
			Title = "Corporate Checkpoint",
			Text = "\"Cargo mismatch. Stand by for boarding.\" Two more cutters power up behind the first.",
			Choices =
			[
				new("Hand over one crate as evidence and take the fine.")
				{
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Text = "They seize a crate and let you go with a warning. You both know the warning is a lie.", Heat = 5f, Effect = Game.Effect("leave") },
					],
				},
				new("Break away and fight.")
				{
					Outcomes =
					[
						new() { Text = "You do not stand by. The cutters open fire.", Heat = 20f, Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effect("leave") },
					],
				},
			],
		});
	}
}
