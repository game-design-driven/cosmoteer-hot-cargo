using HotCargo.Content;
using HotCargo.Core;

/// <summary>
/// Spec 36: Convoy Duty. A civilian freighter waits next to a trade station. It meets the players and waits for "Ready" (requirements
/// 1850 to 1855), then flies to a jump point on the convoy route at the pace of the players; alone it holds and draws raiders (requirements
/// 1881 to 1889). Raiders know the route: at a share of it they jump in ahead.
/// </summary>
sealed class ConvoyDuty : Story
{
    [Id("convoy")] readonly Mission convoy = new();
    readonly Spawn station = new(), freighter = new(), jump = new(), raiders = new();
    readonly Step meet = new(), escort = new(), protect = new(), duty = new();

    public override void Define()
    {
        station.Is(Spawns.Group() with { Anchor = Anchor.Tag, AnchorTag = Game.Tag("trade_station"), Children = [jump, freighter] });
        // The jump point. Its direction from the station is the first route that the escort tries; it moves onto the route at the offer.
        jump.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 500, MarkerVisibility.Hidden) with
        {
            Distance = 4500,
            DistanceMax = 6500,
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(3000)), (Game.Tag("bounty"), Dist.Gap(2000))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            OnRoute = Route.Convoy(freighter),
        });
        // Its AI has no strategy modules; the escort role gives its move orders.
        freighter.Is(Spawns.Ships(Allegiance.FactionCivilian) with
        {
            Distance = 500,
            DistanceMax = 800,
            Tags = [Game.Tag("hc_escort_ship")],
            Criteria = new() { Tags = [Game.ShipTag("trade")] },
            Ai = new(Game.ShipAi("HotCargoMissionShip")),
        });
        // Unique allegiance, so they are hostile to everyone, the freighter too. No range from the origin: they chase the convoy as long as
        // they see it, and Missions/ConvoyTargetPatch.cs makes them want the freighter.
        raiders.Is(Spawns.Ships(Allegiance.Unique) with
        {
            Count = 2,
            CountMax = 3,
            DistanceMax = 500,
            SameAllegiance = true,
            StandardFame = true,
            Tags = [Game.Tag(EscortRaiders.TagName)],
            Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
            Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 500 },
        });

        meet.Is((Steps.Meet(freighter) with { Answer = $"Answer the hail of {Token.Ship(freighter)} when you are ready" })
            .Line($"Meet {Token.Ship(freighter)}. It comes to you")
            .OnEnd(Outcomes.Chat($"{Token.Ship(freighter)} is under way. Stay close.")));
        // Spec 1886: a route of about 9,000; 4 minutes alone before raiders take it. Spec 1889: at a share of the route the raiders jump in
        // ahead of it (the share counts only while it is guarded, so every raider spawns live).
        escort.Is(Steps.Deliver(freighter, jump, Roles.Escort(_ => 240)).Line($"Escort {Token.Ship(freighter)} to the jump point")
            .AtShare(t => t.Missions.EscortAmbushAt, Outcomes.SpawnAhead(raiders, t => t.Missions.EscortAmbushLead)));
        protect.Is(Steps.Protect(freighter));
        duty.Is(Steps.All([meet, escort], [protect]));

        convoy.Is(new()
        {
            // BALANCE.md, finding 10: no Hot Cargo type in more than half of the systems.
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: _ => 0.5f),
            Title = "Convoy Duty",
            Text = $"Escort the freighter {Token.Ship(freighter)} to the jump point.\nRaiders know the route. Stay close: it waits for you, and alone it draws raiders. After 4 minutes alone, raiders take it.",
            Faction = Faction.OwnerOf(freighter),
            // Spec 100: a registered convoy is a quiet, legal job. It leaves only half a trail. Fee and informant use the normal roll.
            Terms = new() { TrailWeight = 0.5f },
            Spawns = [station],
            Steps = [duty, Steps.CollectPay],
            // 2x money and fame, like a vanilla station rescue (BALANCE.md, finding 10). The raiders also pay kill fame. Convoy cover: spec 36.
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2), Pay.StandardReputation(2), Pay.EscortCover()],
        });
    }
}
