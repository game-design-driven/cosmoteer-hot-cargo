using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class VaultCoolantLeak : Story
{
	[Id("vault_coolant_leak")] readonly Page vaultCoolantLeak = new();

	public override void Define()
	{
		// The category cap (Events.MaxUnavoidablePerRun) limits it, not a per-event limit.
		// Spec 811, 2622: one crate, one crew member or 0.5 money units, each for sure, or a mix.
		// Spec 476: the way out when the players can pay nothing. Hull damage and no tech: the crate option keeps the last unit, so this
		// one must not take it either.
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
				new("One crew member seals the line by hand, and does not come back")
				{
					Pay = PayKind.Crew,
					Effect = new() { Text = "The line holds. The vault flashed over before your crew member was out." },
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
				new("Let it run hot: the heat damages up to six hull parts.")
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
