using HotCargo.Content;
using HotCargo.Events;

/// <summary>
/// Spec 223, 1144, 2707: a flight recorder in the wreck of a ship that fell toward the sun. Get to it, stay for the salvage, get out of
/// the heat, and hand the recorder to the client at the station.
/// </summary>
sealed class Sundive : Story
{
    [Id("sundive")] readonly Mission sundive = new();
    readonly Spawn site = new(), station = new();
    readonly Step dive = new(), escape = new(), handOver = new();
    [Id("sundive_client")] readonly Page client = new();

    static readonly ResourceId Recorder = Game.Resource("yarden_zamir.flight_recorder");

    public override void Define()
    {
        // Depth 0.15 to 0.25 of the heat zone. The vanilla heat is harsh on an unshielded ship: at depth 0.5 a Tech Vault loses all its tech
        // in about 2 s; at depth 0.33 the starting ship loses its control room in about 8 s. Shields take a tenth of the heat.
        site.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 300, MarkerVisibility.Undiscovered) with
        {
            Anchor = Anchor.Tag,
            AnchorTag = Game.Tag("sun"),
            Distance = 3200,
            DistanceMax = 3420,
        });
        // The station pays for the recorder, so its client takes it in comms.
        station.Is(Spawns.Existing(Game.Tag("trade_station")));

        // Spec 1144: the salvage gives a real recorder; it needs a free storage slot.
        dive.Is((Steps.Stay(Fleet.Any, site, radius: _ => 300, seconds: t => t.Worlds.SundiveSalvageSeconds) with
        {
            Gives = Recorder,
            Before = $"Dive to the wreck (depth {Token.HeatDepth(site)}%)",
            Progress = $"Salvage the recorder: {Token.Held(dive)}/{Token.Need(dive)} s",
            NoRoom = "<bad>No free storage for the flight recorder</bad>",
        }).Line($"Dive to the wreck (depth {Token.HeatDepth(site)}%)"));
        escape.Is((Steps.Escape(Recorder) with { LostText = "The recorder is lost. The job failed." })
            .Line("Get the flight recorder out of the heat"));
        handOver.Is(Steps.HandOver(Recorder, station, client));

        client.Is(new()
        {
            Trigger = EventTrigger.Hail,
            HailTarget = HailTarget.Contact,
            HailLine = "Hand over the recorder.",
            MaxPerRun = 0,
            Need = new() { Resources = [new(Recorder, 1)] },
            Title = "Sundive: The Client",
            Text = "The client's tech checks the recorder for heat damage. \"It held. That's what we paid for.\"",
            Choices =
            [
                new("Hand it over.")
                {
                    Cost = new() { Resources = [new(Recorder, 1)] },
                    Outcomes =
                    [
                        new() { Text = "The recorder goes into a cold case. Your pay waits at the station.", HandOver = true },
                    ],
                },
                new("Not yet.")
                {
                    Outcomes =
                    [
                        new() { Text = "\"Don't take long. It's still warm.\"" },
                    ],
                },
            ],
        });

        sundive.Is(new()
        {
            // Spec 223: the solar zone archetype only.
            Offer = Offers.Board(Board.Exploration, at: Station.Trade, chance: _ => 0.8f, sector: Game.SpawnFlag("hc_solar_zone")),
            Title = "Sundive",
            Text = "Dive to the courier wreck near the star and salvage its flight recorder for the station. It needs a free storage slot.\nThe heat burns vault tech within seconds: dive fast or move the tech first.",
            Faction = Faction.OfferStation,
            // The client sells the coordinates: a fee, and a quiet job.
            Terms = new() { AcceptFee = 0.3f, FlatHeat = 2, TrailWeight = 0.5f, InformantChance = 0.05f },
            Spawns = [site, station],
            Steps = [dive, escape, handOver, Steps.CollectPay],
            // No kill fame, so the pay is high for the risk.
            Pay = [Pay.StandardMoney(_ => 3), Pay.StandardFame(1.5f), Pay.StandardReputation(2)],
        });
    }
}
