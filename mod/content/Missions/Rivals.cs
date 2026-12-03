using HotCargo.Content;

/// <summary>
/// Spec 2420: the Magpies, a rival crew, come to take the players' tech crates (the pages Rival Crew and Magpies Return). Destroy them;
/// every station in the system pays the bounty. The return fleet is one tier higher and pays more.
/// </summary>
sealed class Rivals : Story
{
    [Id("rivals")] public static readonly Mission First = new();
    [Id("rivals_return")] public static readonly Mission Return = new();
    readonly Spawn site = new(), magpies = new(), area = new(), siteReturn = new(), magpiesReturn = new(), areaReturn = new();
    readonly Step defeat = new(), defeatReturn = new();

    public override void Define()
    {
        Define(First, site, magpies, area, defeat, tierOffset: 0, money: 1);
        Define(Return, siteReturn, magpiesReturn, areaReturn, defeatReturn, tierOffset: 1, money: 1.5f);
    }

    static void Define(Mission mission, Spawn site, Spawn crew, Spawn area, Step defeat, int tierOffset, float money)
    {
        // From 1,600 to 2,200 of the fleet. Spec 1972: the target area shows the mission on the map.
        site.Is(Spawns.Group() with { Anchor = Anchor.Fleet, Distance = 1600, DistanceMax = 2200, Children = [crew, area] });
        area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden));
        // Hunter AI, so they go for the vault. The tier follows the players' fleet.
        crew.Is(Spawns.Ships(Allegiance.Unique) with
        {
            SameAllegiance = true,
            Criteria = new() { TierOffset = tierOffset, Tags = [Game.ShipTag("combat")], FleetTier = true },
            Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
            StandardFame = true,
            // Tests (expecttagged) count the Magpies by this tag.
            Tags = [Game.Tag("hc_ev_magpie")],
        });
        defeat.Is(Steps.Defeat(crew, area, sumValue: true));
        mission.Is(new()
        {
            Offer = Offers.FromOutcome(Board.Encounter),
            Title = "Rival Crew",
            Text = "Destroy the rival thieves. Every station here pays a bounty on them.",
            Faction = Faction.None,
            // Straight into the log, not offered: no contract fee, heat, trail or informant (spec 100).
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0, InformantChance = 0 },
            Spawns = [site],
            // Spec 2252: the pay waits at a station.
            Steps = [defeat, Steps.CollectPay],
            Pay = [Pay.StandardMoney(_ => money)],
        });
    }
}
