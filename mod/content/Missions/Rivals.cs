using HotCargo.Content;

/// <summary>
/// Spec 2420: the Magpies, a rival crew, come to take the players' tech crates (the page The Magpies). Destroy them;
/// every station in the system pays the bounty.
/// </summary>
sealed class Rivals : Story
{
    [Id("rivals")] public static readonly Mission First = new();
    readonly Spawn site = new(), magpies = new(), area = new();
    readonly Step defeat = new();

    public override void Define()
    {
        // From 1,600 to 2,200 of the fleet. Spec 1972: the target area shows the mission on the map.
        site.Is(Spawns.Group() with { Anchor = Anchor.Fleet, Distance = 1600, DistanceMax = 2200, Children = [magpies, area] });
        area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden));
        // Hunter AI, so they go for the vault. The tier follows the players' fleet.
        magpies.Is(Spawns.Ships(Allegiance.Unique) with
        {
            SameAllegiance = true,
            Criteria = new() { Tags = [Game.ShipTag("combat")], FleetTier = true },
            Ai = new(Game.ShipAi("HotCargoHunter")) { PatrolRadius = 800, AcquireRange = 5000, UnacquireRange = 7000 },
            StandardFame = true,
            // Tests (expecttagged) count the Magpies by this tag.
            Tags = [Game.Tag("hc_ev_magpie")],
        });
        defeat.Is(Steps.Defeat(magpies, area, sumValue: true));
        First.Is(new()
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
            Pay = [Pay.StandardMoney(_ => 1)],
        });
    }
}
