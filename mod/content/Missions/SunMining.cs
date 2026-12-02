using HotCargo.Content;

/// <summary>
/// Spec 138: Sunside Ore. Helion Ore asteroids lie in one seam inside the heat zone of a single sun. The players mine the ore and bring it
/// to the trade station within 30 minutes. Sun scale 3000: instant kill inside 1500, heat damage out to 3750. The seam sits at 2650 from
/// the sun, the asteroids within 700 of it. A binary sun is too small and its suns are too close together, so those systems get none.
/// </summary>
sealed class SunMining : Story
{
    [Id("sun_mining")] readonly Mission mining = new();
    readonly Spawn station = new(), seam = new(), ore = new(), area = new();
    readonly Step bring = new();

    public override void Define()
    {
        station.Is(Spawns.Existing(Game.Tag("trade_station")));
        seam.Is(Spawns.Group() with { Anchor = Anchor.Tag, AnchorTag = Game.Tag("sun"), Distance = 2650, Children = [ore, area] });
        ore.Is(Spawns.Doodads((Game.Doodad("yarden_zamir.asteroid_helion_m"), 2), (Game.Doodad("yarden_zamir.asteroid_helion_l"), 1)) with
        {
            Count = 6,
            CountMax = 8,
            DistanceMax = 700,
            AwayFrom = [(Game.Tag("hc_sun_ore"), 350), (Game.Tag("rare_asteroid"), 250)],
            Tags = [Game.Tag("hc_sun_ore")],
        });
        area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 900, MarkerVisibility.Hidden));

        bring.Is((Steps.Bring(Game.Resource("yarden_zamir.helion_ore"), 30, 45, station) with { Area = area }).TimeLimit(30 * 60));
        mining.Is(new()
        {
            Offer = Offers.Board(Board.Deliveries, at: Station.Trade, chance: t => t.Mechanics.SunMiningChance,
                notIn: [Game.SpawnFlag("binary_sun"), Game.SpawnFlag("no_sun")]),
            Title = "Sunside Ore",
            Text = $"Mine Helion Ore on the asteroids near the sun and bring it to {Token.Ship(station)} within {Token.TimeLimitMinutes(bring)} min.\nThe heat damages parts: keep moving.",
            Faction = Faction.OfferStation,
            // Rival of Claim Jumpers: two mining outfits, one claim.
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 1, RivalGroup = "ore_claims", InformantChance = 0.05f },
            Spawns = [station, seam],
            Steps = [bring, Steps.CollectPay],
            // 1.25x money, and the ore also sells at the station (50 each at the default refund).
            Pay = [Pay.StandardMoney(_ => 1.25f), Pay.StandardFame(1), Pay.StandardReputation(1)],
        });
    }
}
