using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

sealed class DistressBeacon : Story
{
	[Id("distress_beacon")] readonly Page distressBeacon = new();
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

		// Spec 1815: the tender itself sends the call and carries the page; Dead in Space (Next) stays on it.
		distressBeacon.Is(new()
		{
			Trigger = EventTrigger.Arrival,
			Carrier = EventSpawns.BrokenFreighter,
			Title = "Distress Beacon",
			Text = "A looped distress call cuts through the static: a mining tender with a failing reactor and six crew still aboard. The voice sounds tired. The beacon is close.",
			Choices =
			[
				new("Answer the call.")
				{
					Gamble = true,
					Outcomes =
					[
						new() { Weight = 40f, Text = "The crew is real and very grateful. They pay you from the ore money and promise to forget your hull number.", Money = 0.4f, Fame = 0.3f },
						new() { Weight = 20f, Text = "You get them off before the reactor goes. One of their engineers asks to stay. \"You run fast. I like fast.\"", Crew = 1, Fame = 0.3f },
						new() { Weight = 20f, Text = "The tender is an empty hull with a transmitter bolted to it. Pirate ships drop out of the dark.", Spawn = EventSpawns.Raiders },
						new() { Weight = 20f, Text = "The reactor story was a panic. The real trouble is a dead drive.", Next = brokenDown },
					],
				},
				new("Scan the tender before you go in.")
				{
					Gamble = true,
					Need = new() { Parts = [Game.Part("cosmoteer.sensor_array")] },
					Outcomes =
					[
						new() { Weight = 55f, Text = "Six heat signatures and a real reactor leak. You pull them out with minutes to spare. The captain pays from the ore money.", Money = 0.5f, Fame = 0.3f },
						new() { Weight = 25f, Text = "Your scan shows an empty hull and ships running dark behind an asteroid. You leave them waiting." },
						new() { Weight = 20f, Text = "Your scan shows a cold reactor and a dead drive. Not a trap, just bad luck.", Next = brokenDown },
					],
				},
				new("Ignore it. You have your own problems.")
				{
					Outcomes =
					[
						new() { Text = "You leave the beacon looping behind you." },
					],
				},
			],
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
