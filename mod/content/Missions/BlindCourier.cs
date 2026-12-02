using HotCargo.Content;
using HotCargo.Core;

/// <summary>
/// Spec 1890 to 1897: the Blind Courier. A small unarmed courier with a dead navigation core waits next to a trade station. After the
/// players answer its hail, it follows their nearest ship to the jump point whose straight route passes the most encounters. Raiders come
/// at a share of the route, and the guard rule holds (requirements 1881 to 1885).
/// </summary>
sealed class BlindCourier : Story
{
    [Id("blind_courier")] readonly Mission courierJob = new();
    readonly Spawn station = new(), courier = new(), jump = new(), raid = new();
    readonly Step meet = new(), lead = new();

    public override void Define()
    {
        station.Is(Spawns.Group() with { Anchor = Anchor.Tag, AnchorTag = Game.Tag("trade_station"), Children = [jump, courier] });
        jump.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 500, MarkerVisibility.Hidden) with
        {
            Distance = 4500,
            DistanceMax = 6500,
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(3000)), (Game.Tag("bounty"), Dist.Gap(2000))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            OnRoute = Route.Watched(courier),
        });
        // Spec 1891: the courier design (Missions/CourierShip.cs) with the module-less AI of the Ore Tender, so it follows only its orders.
        courier.Is(Spawns.Ships(Allegiance.FactionCivilian) with
        {
            Distance = Dist.Tuned(t => t.Missions.LeadSpawnDistanceMin),
            DistanceMax = Dist.Tuned(t => t.Missions.LeadSpawnDistanceMax),
            Criteria = new() { Tags = [Game.ShipTag("hc_courier")], AllowTierRangeExpansion = true },
            Ai = new(Game.ShipAi("HotCargoMiner")),
        });

        // Spec 1893: one raid of the mission's raiders ahead of the courier, toward the jump point; they want the courier (ConvoyTargetPatch).
        raid.Is(Spawns.Wave(t => Wave.Fixed(t.Missions.EscortRaidShips, t.Missions.EscortRaidMaxLive, t.Missions.EscortRaidTierOffset, t.Missions.EscortRaidShipTags,
            t.Missions.LeadAmbushDistanceMin, t.Missions.LeadAmbushDistanceMax)) with { Tags = [Game.Tag(EscortRaiders.TagName)] });

        meet.Is((Steps.Meet(courier) with { Answer = $"Answer the hail of {Token.Ship(courier)} when you are ready" })
            .Line($"Meet {Token.Ship(courier)}. It comes to you")
            .OnEnd(Outcomes.Chat($"{Token.Ship(courier)} locks onto your transponder. Lead the way. {Token.RouteHint(jump)}")));
        // Spec 1886: a weak ship that follows the players the whole way, so a short 3 minutes alone.
        lead.Is(Steps.Deliver(courier, jump, Roles.Lead(_ => 180)).Line($"Lead {Token.Ship(courier)} to the jump point")
            .AtShare(t => t.Missions.LeadAmbushAt, Outcomes.Spawn(raid), Outcomes.Chat($"{Token.Ship(courier)}: contacts ahead! Raiders on the lane.")));

        courierJob.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: _ => 0.5f),
            Title = "Blind Courier",
            Text = $"Raiders burned out the navigation core of the courier {Token.Ship(courier)}. It can only follow a transponder now.\nLead it to the jump point. It cannot take a hit, so lead it around trouble. {Token.RouteHint(jump)}",
            Faction = Faction.OfferStationOnly,
            // Spec 100: a legal courier job, quiet like a convoy. It leaves only half a trail.
            Terms = new() { TrailWeight = 0.5f },
            Spawns = [station],
            Steps = [meet, lead, Steps.CollectPay],
            // Like Convoy Duty (BALANCE.md, finding 10): 2x money, fame and reputation. The ambush raiders also pay kill fame.
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2), Pay.StandardReputation(2)],
        });
    }
}
