using HotCargo.Content;

/// <summary>
/// Spec 38 to 40: a discreet bounty. It looks like a vanilla fugitive bounty, with tells: no faction seal (no reputation), money times
/// ShadyRewardFactor, and odd wording. When the players come near the target, or kill it from afar, the corporation's trap can spring.
/// </summary>
sealed class DiscreetBounty : Story
{
	[Id("shady_bounty")] readonly Mission bounty = new();
	/// <summary>The fugitive. Other offers keep their gap from it.</summary>
	public static readonly Spawn Target = new();
	readonly Spawn area = new();
	readonly Roll trap = new();
	readonly Step hunt = new(), kill = new(), watch = new(), survive = new();

	public override void Define()
	{
		const int AreaSize = 2250, PatrolRadius = 1000;
		Target.Is(Spawns.Ships(Allegiance.Unique) with
		{
			// Spec 105: like a vanilla bounty, inside the scaled bounty ring and away from suns, stations and other bounties.
			DistanceMax = Dist.System(19000),
			AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(4000)), (Game.Tag("bounty"), Dist.Gap(6000))],
			AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
			StandardFame = true,
			Criteria = new() { Tags = [Game.ShipTag("combat")], EvenTypes = true },
			Ai = new(Game.ShipAi("Normal")) { PatrolRadius = PatrolRadius, AcquireRange = 3000, UnacquireRange = 4000 },
			Children = [area],
		});
		// The target area: the target patrols inside it, so the area center stays within its radius less the patrol radius.
		area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: AreaSize, MarkerVisibility.Hidden) with
		{
			DistanceMax = AreaSize - PatrolRadius,
			RemoveWith = Target,
			Tags = [Game.Tag("poi_unknown")],
		});

		// Spec 39: the trap chance grows with the heat at the moment the players reach the target.
		trap.Is(new()
		{
			Chance = Chance.ByHeat(t => t.Missions.ShadyTrapChanceBase, t => t.Missions.ShadyTrapChancePerHeat),
			Hit = [new() { Text = "It was a setup. Corporate hunters drop out of the dark!", Do = [Outcomes.Alarm(), Outcomes.Spawn(Ambush.Corporate), Outcomes.Then(survive)] }],
		});

		kill.Is(Steps.Defeat(Target, area));
		// Spec 39: no line, so the offer looks like a normal bounty until the trap springs.
		watch.Is(Steps.Reach(Fleet.Any, Target, radius: 2500).OnEnd(Outcomes.Roll(trap)));
		// Spec 40: the survival pay waits until the trap springs. Players who leave lose it; the bounty goes on.
		survive.Is(Steps.Defeat(Ambush.Corporate)
			.Line($"Survive the ambush ({Token.Defeated(Ambush.Corporate)})")
			.OnLeave(Leave.Skip)
			.OnEnd(Outcomes.Pay(Pay.StandardMoney(t => t.Missions.ShadyTrapSurvivalReward), Pay.StandardFame(t => t.Missions.ShadyTrapSurvivalReward))));
		hunt.Is(Steps.All([kill], [watch]));

		bounty.Is(new()
		{
			Offer = Offers.Board(Board.Bounties, at: Station.Trade, chance: t => t.Missions.ShadyOfferChance),
			Title = "Discreet Bounty",
			Text = $"Destroy the <b>{Token.Ship(Target)}</b>. No faction, no questions.\nIt can be a corporate trap.",
			// Spec 100: an illegal hit. The client wants buy-in money, and the job is noisy. No informant roll: the trap is this offer's own sell-out.
			Terms = new() { AcceptFee = 0.5f, FlatHeat = 4, InformantChance = 0 },
			Spawns = [Target],
			Steps = [hunt, Steps.CollectPay],
			Pay = [Pay.StandardMoney(t => t.Missions.ShadyRewardFactor), Pay.StandardFame(1)],
			Risk = trap,
		});
	}
}
