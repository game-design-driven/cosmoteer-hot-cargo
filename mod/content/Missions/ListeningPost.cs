using HotCargo.Content;

/// <summary>
/// Spec 140: a faction listening post sits in a gas cloud near a hostile base. Its scout follows the players until it is in scan range of
/// the base, and a click starts the scan there. Then the base sends waves for three minutes of guarded time: the clock runs only while a
/// ship of the players is near the scout. Intensive scans make the next wave harder and raise the pay; the players can leave early for the
/// share of the wave intervals that they held (spec 141).
/// </summary>
sealed class ListeningPost : Story
{
    [Id("listening_post")] readonly Mission listen = new();
    readonly Spawn site = new(), hostile = new(), cloud = new(), post = new(), scout = new(), raiders = new();
    readonly Step approach = new(), scan = new();

    public override void Define()
    {
        // The vanilla military station placement at the system scale (spec 105).
        site.Is(Spawns.Group() with
        {
            DistanceMax = Dist.System(20000),
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(7500)), (Game.Tag("station"), Dist.Gap(6000)), (Game.Tag("ftl_gate"), Dist.Gap(3000)), (Game.Tag("bounty"), Dist.Gap(3000))],
            AwayFromNebulas = [(Game.Nebula("electron"), 1000), (Game.Nebula("ion_storm"), 1000)],
            Children = [hostile, cloud],
        });
        hostile.Is(Spawns.Base());
        // The post and its scout, a few kilometres away inside the gas cloud: past the scan range, so the players bring the scout in.
        cloud.Is(Spawns.Group() with
        {
            Distance = 4000,
            DistanceMax = 5000,
            InNebulas = [Game.Nebula("cloudy")],
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(5000)), (Game.Tag("station"), Dist.Gap(2500))],
            // Inside the gate ring (spec 105).
            NearTo = [(Game.Tag("sun"), Dist.System(18750))],
            SameFaction = true,
            Children = [post, scout],
        });
        post.Is(Spawns.Ships(Allegiance.FactionMilitary) with
        {
            Criteria = new() { Tiers = (1, 4), Tags = [Game.ShipTag("defense")] },
            Ai = new(Game.ShipAi("DefensePlatform")),
        });
        // The mission ship AI of requirement 36 (no strategy modules): only the steps' move orders fly it.
        scout.Is(Spawns.Ships(Allegiance.FactionMilitary) with
        {
            Distance = 200,
            DistanceMax = 350,
            Criteria = new() { Tiers = (1, 3), Tags = [Game.ShipTag("combat")] },
            Ai = new(Game.ShipAi("HotCargoMissionShip")),
            // Test mechanics-listening-follow tracks the scout by this tag.
            Tags = [Game.Tag("hc_lp_scout")],
        });
        // Spec 140: the waves come from the base side and keep vanilla targeting (Scan.TargetFocus 0).
        raiders.Is(Spawns.Wave(t => Wave.HoldOut(t.Mechanics.Scan)) with
        {
            Tags = [Game.Tag("hc_scan_raider")],
            From = hostile,
        });

        approach.Is((Steps.Deliver(scout, hostile, Roles.Follow) with { Within = t => t.Mechanics.ScanRange })
            .Line($"Take {Token.Ship(scout)} within {Token.WithinKm(approach)} km of the base")
            .Order("<b>[Click]</b> Start the scan here", Orders.Confirm)
            // One limit of 30 minutes for the approach and the scan together: the scan is a step that the approach starts.
            .OnEnd(Outcomes.Then(scan))
            .TimeLimit(30 * 60));
        scan.Is((Steps.Stay(Fleet.Any, scout, t => t.Mechanics.Scan.GuardRadius, t => t.Mechanics.Scan.Seconds) with
        {
            Measure = Measure.ToHull,
            Holds = true,
            LeaveEarly = t => t.Mechanics.Scan.WaveSeconds,
            Empty = "No ship or drone near: clock stopped",
        }).Line($"Defend {Token.Ship(scout)}: {Token.Left(scan)} left")
            .Every(t => t.Mechanics.Scan.WaveSeconds, t => t.Mechanics.Scan.FirstWaveSeconds, Outcomes.Spawn(raiders))
            .Order($"<b>[Click]</b> Intensive scan: harder next wave, +{Token.BoostPercent(scan)}% pay (now x{Token.PayFactor(scan)})",
                Orders.Boost(raiders, t => t.Mechanics.MaxIntensivePerWave, t => t.Mechanics.IntensiveExtraShips, t => t.Mechanics.IntensiveExtraTier,
                    t => t.Mechanics.IntensivePayBonus)));

        listen.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: t => t.Mechanics.ListeningPostChance),
            Title = "Listening Post",
            Text = $"Take the scout <b>{Token.Ship(scout)}</b> within {Token.WithinKm(approach)} km of the hostile base, then start the scan.\nThe base sends {Token.Waves(scan)} waves. Each wave pays its share; leave early to keep it.",
            Faction = Faction.OwnerOf(scout),
            // Spies talk to spies: a small informant risk, and the scan itself is loud.
            Terms = new() { AcceptFee = 0, FlatHeat = 3, TrailWeight = 1, InformantChance = 0.1f },
            Spawns = [site],
            Steps = [approach, Steps.CollectPay],
            // Waves next to a hostile base: 2x money (more with intensive scans), 3x fame (C# waves pay no kill fame).
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(3), Pay.StandardReputation(2)],
        });
    }
}
