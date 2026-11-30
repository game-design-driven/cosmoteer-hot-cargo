// Batch 3 of spec 2697: converted from the rules files by tools/content-convert.py. Edit this file; the rules files are gone.
using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class VaultCoolantLeak : Story
{
	[Id("vault_coolant_leak")] readonly Page vaultCoolantLeak = new();

	public override void Define()
	{
		// The category cap (Events.MaxUnavoidablePerRun) limits it, not a per-event limit.
		// Spec 811: one crate, two crew (each 20 % to lose one, hull damage) or 0.5 money units, as before, or a mix.
		// Spec 476: the way out when the players can pay nothing. Twice the hull damage of two crew on the line, and no tech: the
		// crate option keeps the last unit, so this one must not take it either.
		vaultCoolantLeak.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Category = EventCategory.Unavoidable,
			MaxPerRun = 0,
			Need = new() { Tech = 2 },
			Title = "Vault Coolant Leak",
			Text = "An alarm from the vault: a coolant line has ruptured, and the temperature is climbing. Prototype tech does not like heat. Something has to give.",
			Options =
			[
				new("Vent one crate")
				{
					Pay = PayKind.Tech,
					Need = new() { Tech = 1 },
					Effect = new() { Text = "The crate goes out the airlock in a cloud of frozen coolant." },
				},
				new("Crew with extinguishers")
				{
					Pay = PayKind.CrewWork,
					MinUnits = 1f,
					MaxUnits = 2f,
					Points = 0.5f,
					Effect = new() { Text = "Your crew seal the line by hand. Burns and scorched panels.", HullDamage = 0.075f },
					RiskChance = 0.2f,
					Risk = new() { Text = "The vault flashes over before everyone is out.", Crew = -1 },
				},
				new("Emergency coolant from a station tug")
				{
					Pay = PayKind.Money,
					Unit = 0.5f,
					MinUnits = 0.25f,
					MaxUnits = 1f,
					StepUnits = 0.25f,
				},
			],
			OfferLine = "Your fix covers {0}% of the leak.",
			Choices =
			[
				new("Stop the leak.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "The coolant line holds. The vault cools down, slowly." },
					],
				},
				new("Let it run hot.")
				{
					Outcomes =
					[
						new() { Text = "The line freezes shut on its own, after the heat buckles the panels around the vault.", HullDamage = 0.15f },
					],
				},
			],
		});
	}
}
