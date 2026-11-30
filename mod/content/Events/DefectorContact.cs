// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class DefectorContact : Story
{
	[Id("defector_contact")] readonly Page defectorContact = new();

	public override void Define()
	{
		defectorContact.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 30f,
			Need = new() { MinSector = 5, Flags = [RunFlags.Defector], Tech = 2 },
			Title = "Varga's Old Office",
			Text = "Dr. Varga finds you on the bridge. \"My old research office is in this system. My assistant still has access. He could book a crate back into the company as recovered property. The payment would be very good.\"",
			Choices =
			[
				new("Sell one crate through her assistant.")
				{
					Gamble = true,
					Need = new() { Tech = 1 },
					Cost = new() { Tech = 1 },
					Outcomes =
					[
						new() { Weight = 80f, Text = "The crate disappears into the corporate supply chain, booked as recovered. The payment is generous, and nobody is looking for that crate anymore.", MoneyTech = 1.6f, Heat = -10f },
						new() { Weight = 20f, WeightPerHeat = 0.2f, Text = "The assistant was already working for security. The crate is gone, and so is your head start.", Heat = 25f, Spawn = EventSpawns.CorporatePatrol },
					],
				},
				new("Ask her to clean the tags one more time instead.")
				{
					Outcomes =
					[
						new() { Text = "She works through the night. \"That's all I can do,\" she says. \"After this they'll recognize my work.\"", Heat = -20f, ClearFlags = [RunFlags.Defector] },
					],
				},
				new("Too risky.")
				{
					Outcomes =
					[
						new() { Text = "Varga nods. \"Probably wise.\"" },
					],
				},
			],
		});
	}
}
