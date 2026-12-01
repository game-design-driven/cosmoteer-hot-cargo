using HotCargo.Content;

/// <summary>
/// Spec 134: Salvage Rights. A crewless freighter drifts near a trade station. The players bring it in: they tow it, push it, or crew it
/// and fly it. It fails when the hulk is gone, the station dies or 25 minutes pass.
/// </summary>
sealed class SalvageRights : Story
{
    [Id("salvage_rights")] readonly Mission salvage = new();
    readonly Spawn hulk = new(), station = new();
    readonly Step tow = new();

    public override void Define()
    {
        hulk.Is(Spawns.Ships(Allegiance.Junk) with
        {
            Anchor = Anchor.Tag,
            AnchorTag = Game.Tag("trade_station"),
            Distance = 3000,
            DistanceMax = 4500,
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(5000)), (Game.Tag("station"), Dist.Gap(2500)), (Game.Tag("bounty"), Dist.Gap(2000))],
            // Inside the gate ring (spec 105).
            NearTo = [(Game.Tag("sun"), Dist.System(18750))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            Derelict = (0.6f, 0.9f),
            Criteria = new() { Tags = [Game.ShipTag("trade")] },
        });
        station.Is(Spawns.Existing(Game.Tag("trade_station")));

        tow.Is(Steps.Deliver(hulk, station, Roles.Towed).TimeLimit(25 * 60).Line($"Bring {Token.Ship(hulk)} in to {Token.Ship(station)}"));

        salvage.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: t => t.Mechanics.TowChance),
            Title = "Salvage Rights",
            Text = $"Bring the derelict <b>{Token.Ship(hulk)}</b> to {Token.Ship(station)} within {Token.TimeLimitMinutes(tow)} min.\nTow it or crew it. Do not destroy it.",
            Faction = Faction.OfferStation,
            // Rival of Repossession: two salvage firms, one license.
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 1, RivalGroup = "salvage_rights", InformantChance = 0 },
            Spawns = [hulk, station],
            Steps = [tow, Steps.CollectPay],
            // No fight, but slow work: 1.25x money, normal fame.
            Pay = [Pay.StandardMoney(_ => 1.25f), Pay.StandardFame(1), Pay.StandardReputation(2)],
        });
    }
}
