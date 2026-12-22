using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class DeadInSpace : Story
{
	[Id("broken_down")] readonly Page brokenDown = new();
	[Id("tow_job")] readonly Mission tow = new();
	readonly Spawn towed = new(), station = new();
	readonly Step pull = new();

	public override void Define()
	{
		// Spec 88: the Tow Job. The Dead in Space carrier (the nearest ship with its tag) goes to the nearest trade station at least 3,000
		// from it; when every station is closer, the farthest one. The carrier has no AI, so it moves only when the players pull or push it.
		towed.Is(Spawns.Existing(Game.Tag("hc_ev_towed")) with { Children = [station] });
		station.Is(Spawns.Existing(Game.Tag("trade_station")) with { AwayFrom = [(towed, 3000)] });
		pull.Is(Steps.Deliver(towed, station, Roles.DeadDrive).Line($"Tow {Token.Ship(towed)} to the nearest station"));
		tow.Is(new()
		{
			Offer = Offers.FromOutcome(Board.Encounter),
			Title = "Tow Job",
			Text = "Tow the dead freighter to the nearest station.\nKeep it in one piece.",
			Faction = Faction.OwnerOf(towed),
			// Straight into the log, not offered: no contract fee, heat, trail or informant (spec 100).
			Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
			Spawns = [towed],
			// Spec 88, 1877: the arrival completes the tow; the pay waits at a station of the system.
			Steps = [pull, Steps.CollectPay],
			Pay = [Pay.StandardMoney(_ => 1), Pay.StandardFame(1), Pay.StandardReputation(2)],
		});

		// Spec 767: the freighter carries the page. It hails you; its comms show the choices.
		// Spec 811: half the points from steel, half from coil, or any mix. One share of each is the old cost.
		brokenDown.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Weight = 8f,
			Carrier = EventSpawns.BrokenFreighter,
			Title = "Dead in Space",
			Text = "A freighter drifts with its drive dark. Its engineer hails you, hands black with soot. \"Main coupling is fried. We need parts to patch it, or a tow to the nearest station. We can pay either way.\"",
			Options =
			[
				new("Steel plating")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resource("steel"),
					Unit = 25f,
					UnitPerTier = 5f,
					MinUnits = 0.5f,
					MaxUnits = 2f,
					StepUnits = 0.5f,
					Points = 0.5f,
				},
				new("Coils")
				{
					Pay = PayKind.Resource,
					Resource = Game.Resource("coil"),
					Unit = 5f,
					UnitPerTier = 1f,
					MinUnits = 0.5f,
					MaxUnits = 2f,
					StepUnits = 0.5f,
					Points = 0.5f,
				},
			],
			OfferLine = "Parts for the repair: {0}% of what they need.",
			Choices =
			[
				new("Hand over the selected parts.")
				{
					NeedPoints = 1f,
					Outcomes =
					[
						new() { Text = "With your parts, their drive coughs back to life. The captain pays and promises to forget your hull number.", Money = 0.5f, Fame = 0.3f, Reputation = 0.5f },
					],
				},
				new("Tow them to the nearest station.")
				{
					Need = new() { Parts = [Game.Part("cosmoteer.tractor_beam_emitter")] },
					Outcomes =
					[
						new() { Text = "You lock a tractor beam onto their hull. Pull them to the station and keep them in one piece; the crew pays on arrival.", Mission = tow },
					],
				},
				new("Strip their cargo while they cannot run.")
				{
					Outcomes =
					[
						new() { Text = "Their hold is full of spare plating. Their distress call now has your ship's name in it.", Resources = [new(Game.Resource("steel"), 30, 6f)], Heat = 10f, Reputation = -1f },
					],
				},
				new("Leave them for someone else.")
				{
					Outcomes =
					[
						new() { Text = "Their beacon blinks behind you, patient and hopeful." },
					],
				},
			],
		});
	}
}
