// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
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
		// Spec 811: the bribe alone rolls like the old fee. A crate or the forged codes make it sure; the codes add heat -10 (old -20).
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
					Unit = 0.6f,
				},
				new("One crate as a \"seized sample\"")
				{
					Pay = PayKind.Tech,
					Need = new() { Tech = 1 },
					Sure = true,
				},
				new("Transmit the forged transponder codes")
				{
					Need = new() { Flags = [RunFlags.FakeCodes] },
					HideIfUnmet = true,
					Sure = true,
					Effect = new() { Text = "The scanner blinks green. \"Apologies for the delay, Inspector.\" The codes burn out after one use.", Heat = -10f, ClearFlags = [RunFlags.FakeCodes] },
				},
			],
			Choices =
			[
				new("Settle it quietly.")
				{
					Gamble = true,
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Weight = 80f, Text = "The inspector waves you through. Your file goes in a drawer, for now.", Heat = -10f, Effect = Game.Effects.Leave },
						new() { Weight = 20f, Text = "The inspector takes your offer and calls it in anyway.", Heat = 10f, Effect = Game.Effects.Leave },
					],
				},
				new("Submit to the scan and hope.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 60f, WeightPerTech = -8f, Text = "The scanner sweeps the vault twice and finds only old shielding. You fly on.", Effect = Game.Effects.Leave },
						new() { Weight = 20f, WeightPerTech = 8f, Text = "The scanner stops on your vault and stays there.", Next = checkpointCaught },
					],
				},
				new("Run the checkpoint.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 60f, Text = "You punch through before the cutter can lock on. They will report it.", Heat = 15f, Effect = Game.Effects.Leave },
						new() { Weight = 40f, Text = "The cutter was not alone.", Heat = 10f, Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effects.Leave },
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
						new() { Text = "They seize a crate and let you go with a warning. You both know the warning is a lie.", Heat = 5f, Effect = Game.Effects.Leave },
					],
				},
				new("Break away and fight.")
				{
					Outcomes =
					[
						new() { Text = "You do not stand by. The cutters open fire.", Heat = 20f, Spawn = EventSpawns.CorporatePatrol, Effect = Game.Effects.Leave },
					],
				},
			],
		});
	}
}
