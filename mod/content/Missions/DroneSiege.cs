using HotCargo.Content;

/// <summary>
/// Spec 132: a faction listening post in open space. Small raiders attack it in waves for five minutes of guarded time: the clock runs only
/// while a ship of the players (a built platform too) is near the post, so the players stay or build a gun platform there and fly on.
/// The players can leave early for the share of the wave intervals that they held (spec 141).
/// </summary>
sealed class DroneSiege : Story
{
    [Id("drone_siege")] readonly Mission siege = new();
    readonly Spawn outpost = new(), drones = new();
    readonly Step hold = new();

    public override void Define()
    {
        outpost.Is(Spawns.Ships(Allegiance.FactionMilitary) with
        {
            Anchor = Anchor.Tag,
            AnchorTag = Game.Tag("trade_station"),
            Distance = 3000,
            DistanceMax = 4500,
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(2500)), (Game.Tag("bounty"), Dist.Gap(2000))],
            // Inside the gate ring (spec 105).
            NearTo = [(Game.Tag("sun"), Dist.System(18750))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            Criteria = new() { Tiers = (1, 4), Tags = [Game.ShipTag("defense")] },
            Ai = new(Game.ShipAi("DefensePlatform")),
        });
        // Spec 132, 137: the raiders come from a random side and want the post, not its guards.
        drones.Is(Spawns.Wave(t => Wave.HoldOut(t.Mechanics.Siege)) with
        {
            Tags = [Game.Tag("hc_siege_drone")],
            Wants = new(outpost, t => t.Mechanics.Siege.TargetFocus),
        });

        // The guarded clock pauses while nobody is on station. The time limit stops an offer from lasting forever.
        hold.Is((Steps.Stay(Fleet.Any, outpost, t => t.Mechanics.Siege.GuardRadius, t => t.Mechanics.Siege.Seconds) with
        {
            Measure = Measure.ToHull,
            LeaveEarly = t => t.Mechanics.Siege.WaveSeconds,
            Empty = "No ship or drone near: clock stopped",
        }).Line($"Defend {Token.Ship(outpost)}: {Token.Left(hold)} left")
            .Every(t => t.Mechanics.Siege.WaveSeconds, t => t.Mechanics.Siege.FirstWaveSeconds, Outcomes.Spawn(drones))
            .TimeLimit(25 * 60));

        siege.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: t => t.Mechanics.DroneSiegeChance),
            Title = "Outpost Siege",
            Text = $"Hold the listening post <b>{Token.Ship(outpost)}</b> against small raiders for {Token.NeedMinutes(hold)} min.\nAny ship of yours near the post keeps the clock running: build a gun platform there and fly on. Leave early to keep partial pay.",
            Faction = Faction.OwnerOf(outpost),
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 1, InformantChance = 0 },
            Spawns = [outpost],
            Steps = [hold, Steps.CollectPay],
            // The raiders pay no kill fame, so the contract carries it all: 2x money like a vanilla station rescue, and 3x fame (its 2x plus
            // the kill fame) (BALANCE.md, finding 10).
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(3), Pay.StandardReputation(2)],
        });
    }
}
