using HotCargo.Chains;
using HotCargo.Content;
using HotCargo.Events;

/// <summary>
/// Spec 85, 1100 to 1103: the Courier Job. The first trade station of a system offers it at a visit. The contact waits across the system;
/// the accept loads a sealed case, and the players hand it over in the contact's comms within the time limit. The pay waits at the station.
/// </summary>
sealed class CourierHandover : Story
{
	[Id("courier")] readonly Mission courier = new();
	readonly Spawn contact = new(), area = new(), station = new();
	readonly Step handOver = new(), pay = new();
	[Id("courier_handover")] readonly Page courierHandover = new();

	static readonly ResourceId Case = Game.Resource("yarden_zamir.sealed_case");

	public override void Define()
	{
		// Far across the system from the station, away from the sun and the stations.
		contact.Is(Spawns.Ships(Allegiance.Neutral) with
		{
			Distance = Dist.System(8000),
			DistanceMax = Dist.System(12000),
			AwayFrom = [(Game.Tag("sun"), Dist.SunGap(5000)), (Game.Tag("station"), Dist.Gap(4000))],
			AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
			Names = ["Quiet Contact", "The Night Ferry", "Dead Drop", "Grey Courier", "Silent Partner"],
			Criteria = new() { Tags = [Game.ShipTag("trade")] },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 100, AcquireRange = 200, UnacquireRange = 300 },
			// Tests (ev_contact_goto, the courier contact) find the contact by this tag.
			Tags = [Game.Tag("hc_courier_contact")],
			Children = [area],
		});
		// The map marks the contact's area until a human ship has the contact on radar.
		area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 2250, MarkerVisibility.Hidden) with { DistanceMax = 1500, RemoveWith = contact });
		// The accept loads the case. One step, so the lost-case check runs from the accept.
		handOver.Is((Steps.HandOver(Case, contact, courierHandover) with { GiveOnAccept = true, Area = area }).TimeLimit(420));
		// Only the offering station pays: the pay expires when it dies.
		station.Is(Spawns.Existing(Game.Tag("trade_station")));
		pay.Is(Steps.CollectPayAt(station));
		courier.Is(new()
		{
			Offer = Offers.StationVisit(Board.Deliveries, t => t.Events.CourierChance),
			Title = "Courier Job",
			Text = $"Carry a sealed case to the contact across the system and hail it, within {Token.TimeLimitMinutes(handOver)} min.\nThe case needs a free storage slot.",
			Faction = Faction.OfferStation,
			// A quiet job: free to take, little heat and trail, but the client may talk (spec 100).
			Terms = new() { AcceptFee = 0, FlatHeat = 3, TrailWeight = 0.5f, InformantChance = 0.15f },
			Spawns = [contact, station],
			Steps = [handOver, pay],
			// Good pay and a standard mission's fame, like a vanilla exploration (BALANCE.md, finding 10).
			Pay = [Pay.StandardMoney(_ => 1.25f, round: 500), Pay.StandardFame(1)],
		});

		// The cost is the need: the choice hides while no sealed case is aboard.
		courierHandover.Is(new()
		{
			Trigger = EventTrigger.Hail,
			HailTarget = HailTarget.Contact,
			HailLine = "Hand over the case.",
			MaxPerRun = 0,
			Title = "The Hand-Over",
			Text = "A hatch opens, and a gloved hand waits for the case. \"You didn't open it. Right?\"",
			Choices =
			[
				new("Hand over the sealed case.")
				{
					HideIfUnmet = true,
					Cost = new() { Resources = [new(Game.Resource("yarden_zamir.sealed_case"), 1)] },
					Outcomes =
					[
						new() { Text = "The hatch closes. Your pay waits at the station.", HandOver = true },
					],
				},
				new("Hand over the opened case.")
				{
					Gamble = true,
					HideIfUnmet = true,
					Cost = new() { Resources = [new(Game.Resource("yarden_zamir.opened_case"), 1)] },
					Outcomes =
					[
						new() { Weight = 40f, Text = "The contact does not check the seal. The hatch closes. Your pay waits at the station.", HandOver = true, Chat = true },
						new() { Weight = 30f, Text = "The contact sees the broken seal. \"You looked. That comes out of your pay.\" The station pays 20 % less.", HandOver = true, HandOverPay = 0.8f, Chat = true },
						new() { Weight = 15f, WeightPerHeat = 0.15f, Text = "The contact sees the broken seal, keeps the case, and opens fire. The job failed.", ContactTurns = ContactReaction.Hostile, Chat = true },
						new() { Weight = 15f, WeightPerHeat = 0.1f, Text = "The contact sees the broken seal and jumps away with the case. The job failed.", ContactTurns = ContactReaction.Leaves, Chat = true },
					],
				},
				new("Not yet.")
				{
					Outcomes =
					[
						new() { Text = "\"Don't make me wait long.\"" },
					],
				},
			],
		});
	}
}
