using HotCargo.Content;
using HotCargo.Events;

/// <summary>
/// Spec 133, 1108, 1121: a pirate ship in deep space carries a Prototype Core part. Disable it or make it surrender, cut the core off
/// and salvage it, pick it up, and hand it to the broker at the station.
/// </summary>
sealed class PrototypeRetrieval : Story
{
    [Id("prototype")] readonly Mission proto = new();
    readonly Spawn site = new(), carrier = new(), area = new(), station = new();
    readonly Step recover = new(), handOver = new();
    [Id("prototype_broker")] readonly Page broker = new();

    static readonly ResourceId Core = Game.Resource("yarden_zamir.prototype_core_cargo");

    public override void Define()
    {
        // Inside the gate ring (spec 105), like the vanilla bounties.
        site.Is(Spawns.Group() with
        {
            DistanceMax = Dist.System(19000),
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(6000)), (Game.Tag("station"), Dist.Gap(4000)), (Game.Tag("bounty"), Dist.Gap(3000)), (Game.Tag("hc_shady"), Dist.Gap(4000))],
            AwayFromNebulas = [(Game.Nebula("ion_storm"), 1000)],
            Children = [carrier, area],
        });
        // Always willing to consider surrender: a beaten carrier hails the players instead of fighting to the last part. It keeps the
        // core and its damage in stasis.
        carrier.Is(Spawns.Ships(Allegiance.Unique) with
        {
            Criteria = new() { Tags = [Game.ShipTag("combat")], EvenTypes = true },
            Ai = new(Game.ShipAi("Normal")) { SurrenderChance = 1, PatrolRadius = 800, AcquireRange = 2500, UnacquireRange = 3500 },
            StandardFame = true,
            KeepsDamage = true,
        });
        area.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 1800, MarkerVisibility.Hidden) with { DistanceMax = 1000, Tags = [Game.Tag("poi_unknown")] });
        station.Is(Spawns.Existing(Game.Tag("trade_station")));

        recover.Is((Steps.Recover(Core, carrier, Game.Part("yarden_zamir.prototype_core")) with
        {
            Area = area,
            LooseText = "The prototype core floats free: pick it up",
            LostText = "The prototype core was destroyed",
        }).Line($"Recover the prototype core from {Token.Ship(carrier)} intact"));
        handOver.Is(Steps.HandOver(Core, station, broker));

        // Spec 1121: a clear deal, not a gamble. More money, and the broker sells your hull number to make it back.
        broker.Is(new()
        {
            Trigger = EventTrigger.Hail,
            HailTarget = HailTarget.Contact,
            HailLine = "Hand over the prototype core.",
            MaxPerRun = 0,
            Need = new() { Resources = [new(Core, 1)] },
            Title = "Prototype Retrieval: The Broker",
            Text = "The broker runs a scanner over the core twice. \"Intact. Good. My client will be pleased.\"",
            Choices =
            [
                new("Hand it over.")
                {
                    Cost = new() { Resources = [new(Core, 1)] },
                    Outcomes =
                    [
                        new() { Text = "The core goes into a shielded crate. Your pay waits at the station.", HandOver = true },
                    ],
                },
                new("Ask for more. The broker will make it back off you.")
                {
                    Cost = new() { Resources = [new(Core, 1)] },
                    Outcomes =
                    [
                        new() { Text = "The broker adds to the price, then sells your hull number to the corporation for the difference.", Money = 0.5f, Heat = 10f, HandOver = true },
                    ],
                },
                new("Not yet.")
                {
                    Outcomes =
                    [
                        new() { Text = "\"Don't take it far.\"" },
                    ],
                },
            ],
        });

        proto.Is(new()
        {
            Offer = Offers.Board(Board.Bounties, at: Station.Trade, chance: t => t.Mechanics.PrototypeChance),
            Title = "Prototype Retrieval",
            Text = $"Disable <b>{Token.Ship(carrier)}</b> or make it surrender. Cut the core off and salvage it, then pick it up.\nHand it to the broker. If it breaks, no pay.",
            Faction = Faction.None,
            // The broker sells the carrier's position: a fee up front. Pirates talk, so the corporation may hear of it.
            Terms = new() { AcceptFee = 0.3f, FlatHeat = 5, TrailWeight = 1, InformantChance = 0.1f },
            Spawns = [site, station],
            Steps = [recover, handOver, Steps.CollectPay],
            // A careful fight against a ship of the sector tier: 2x money and fame, like a vanilla pirate hunt. The carrier also pays kill
            // fame when it is wrecked.
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2)],
        });
    }
}
