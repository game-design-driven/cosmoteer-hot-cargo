using HotCargo.Content;

/// <summary>
/// Spec 135, 2380: a stolen freighter with one or two escorts, all on one hostile side. Take the freighter intact: it surrenders when it
/// is beaten (accept in comms), or the players knock out its crew and claim it with their own. Then bring it to the bank at the station.
/// </summary>
sealed class Repossession : Story
{
    [Id("repossession")] readonly Mission repo = new();
    readonly Spawn site = new(), freighter = new(), escorts = new(), area = new(), bank = new();
    readonly Step take = new(), deliver = new();

    public override void Define()
    {
        // Inside the gate ring (spec 105).
        site.Is(Spawns.Group() with
        {
            DistanceMax = Dist.System(19000),
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(4000)), (Game.Tag("bounty"), Dist.Gap(3000)), (Game.Tag("hc_shady"), Dist.Gap(4000))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            SameAllegiance = true,
            Children = [freighter, escorts, area],
        });
        // A beaten freighter always considers a surrender. It keeps its damage in stasis.
        freighter.Is(Spawns.Ships(Allegiance.Unique) with
        {
            Criteria = new() { TierOffset = 1, Tags = [Game.ShipTag("trade")] },
            Ai = new(Game.ShipAi("Normal")) { SurrenderChance = 1, PatrolRadius = 600, AcquireRange = 1500, UnacquireRange = 2500 },
            StandardFame = true,
            KeepsDamage = true,
            // Tests (ev_goto) find the freighter by this tag.
            Tags = [Game.Tag("hc_repo_freighter")],
        });
        escorts.Is(Spawns.Ships(Allegiance.Unique) with
        {
            Count = 1,
            CountMax = 2,
            Distance = 200,
            DistanceMax = 500,
            Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
            Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 600, AcquireRange = 2500, UnacquireRange = 3500 },
            StandardFame = true,
        });
        area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden) with { DistanceMax = 800, Tags = [Game.Tag("poi_unknown")] });
        bank.Is(Spawns.Existing(Game.Tag("trade_station")));

        take.Is((Steps.Take(freighter) with { Area = area }).Line($"Capture {Token.Ship(freighter)} intact"));
        // Spec 2380, 1877: the arrival completes it once no player crew is aboard.
        deliver.Is(Steps.HandOverShip(freighter, bank).Line($"Bring the freighter to the bank at {Token.Ship(bank)}"));

        repo.Is(new()
        {
            Offer = Offers.Board(Board.Bounties, at: Station.Trade, chance: t => t.Mechanics.CaptureChance),
            Title = "Repossession",
            Text = $"Capture the freighter <b>{Token.Ship(freighter)}</b>: force a surrender or board it.\nThen bring it to the bank at the station. If it is destroyed, no pay.",
            Faction = Faction.None,
            // The bank wants a bond up front. Rival of Salvage Rights.
            Terms = new() { AcceptFee = 0.4f, FlatHeat = 4, TrailWeight = 1, RivalGroup = "salvage_rights", InformantChance = 0.1f },
            Spawns = [site, bank],
            Steps = [take, deliver, Steps.CollectPay],
            // A fight with restraint: 2x money and fame, like a vanilla pirate hunt, one tier above the freighter's place. The escorts pay
            // kill fame on top.
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2)],
            TierOffset = 1,
        });
    }
}
