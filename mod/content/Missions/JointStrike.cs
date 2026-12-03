using HotCargo.Content;

/// <summary>
/// Spec 37: a raider stronghold (the vanilla military station shape on a hostile side) and a navy strike group of the system's faction
/// that attacks it. The strike group waits at a rally point away from the stronghold; out of stasis, it flies in. Destroy the stronghold.
/// </summary>
sealed class JointStrike : Story
{
    [Id("joint_strike")] readonly Mission strike = new();
    readonly Spawn site = new(), stronghold = new(), area = new(), rally = new(), allies = new();
    readonly Step destroy = new();

    public override void Define()
    {
        // The vanilla military station placement at the system scale (spec 105).
        site.Is(Spawns.Group() with
        {
            DistanceMax = Dist.System(20000),
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(7500)), (Game.Tag("station"), Dist.Gap(6000)), (Game.Tag("ftl_gate"), Dist.Gap(3000)), (Game.Tag("bounty"), Dist.Gap(3000))],
            AwayFromNebulas = [(Game.Nebula("electron"), 1000), (Game.Nebula("ion_storm"), 1000)],
            Children = [stronghold, area, rally],
        });
        // Tests (hc_allies_vs_target) find the stronghold by this tag.
        stronghold.Is(Spawns.Base() with { Tags = [Game.Tag("hc_assault_station")] });
        area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden));
        // The strike group is not a child of the stronghold, because the stronghold gives its children its side.
        rally.Is(Spawns.Group() with
        {
            Distance = 2800,
            DistanceMax = 3400,
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(5000))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            SameFaction = true,
            Children = [allies],
        });
        // Faction military: friendly to the players, hostile to the stronghold. Their AI origin is the stronghold.
        allies.Is(Spawns.Ships(Allegiance.FactionMilitary) with
        {
            Count = 2,
            CountMax = 3,
            DistanceMax = 250,
            Criteria = new() { Tags = [Game.ShipTag("combat")] },
            Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 600, AcquireRange = 1800, UnacquireRange = 2600, Origin = stronghold },
            // Tests (hc_allies) count the strike group by this tag.
            Tags = [Game.Tag("hc_assault_ally")],
        });

        destroy.Is(Steps.Defeat(stronghold, area, tierOffset: 1).Line("Destroy the raider stronghold"));

        strike.Is(new()
        {
            // BALANCE.md, finding 10: 50 % (was 30 %, before that 40 %).
            Offer = Offers.Board(Board.FactionWars, at: Station.Trade, chance: _ => 0.5f),
            Title = "Joint Strike",
            Text = "Join the navy strike group and destroy the raider stronghold.",
            Faction = Faction.OwnerOf(allies),
            // Spec 100: a navy strike is loud (flat heat). The navy does not sell its jobs and does not talk.
            Terms = new() { AcceptFee = 0, FlatHeat = 5, InformantChance = 0 },
            Spawns = [site],
            Steps = [destroy, Steps.CollectPay],
            // A vanilla pirate base pays 2x, and so does this (BALANCE.md, finding 10). The strike group helps, but it takes a whole fleet.
            Pay = [Pay.StandardMoney(_ => 2, round: 1000), Pay.StandardFame(2), Pay.StandardReputation(3)],
        });
    }
}
