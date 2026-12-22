using HotCargo.Content;

/// <summary>
/// Spec 136: scan storm markers. A marker counts scan time while a human ship with a working sensor is near it; the job is done when
/// every marker is scanned. Lightning in the storm is the danger; the job never fails.
/// </summary>
sealed class StormSurvey : Story
{
    [Id("survey")] readonly Mission survey = new();
    readonly Spawn markers = new();
    readonly Step scan = new();

    public override void Define()
    {
        // Three markers inside electron clouds or ion storms, never in plain gas clouds: the title promises storms. A system with fewer than two places drops the offer.
        markers.Is(Spawns.Marker(Game.Doodad("cosmoteer.poi_target_area"), size: 400, MarkerVisibility.Hidden) with
        {
            Anchor = Anchor.Tag,
            AnchorTag = Game.Tag("trade_station"),
            Count = 3,
            AtLeast = 2,
            // Spec 105: within reach, no marker past the gate ring. Limit: a system without a sun gets no survey.
            Distance = 2500,
            DistanceMax = Dist.System(18750),
            SiblingGap = Dist.Gap(1500),
            InNebulas = [Game.Nebula("ion_storm"), Game.Nebula("electron")],
            AwayFrom = [(Game.Tag("sun"), Dist.SunGap(5000)), (Game.Tag("station"), Dist.Gap(2000))],
            NearTo = [(Game.Tag("sun"), Dist.System(18750))],
        });

        scan.Is((Steps.Stay(Fleet.Any, markers, radius: _ => 400, seconds: t => t.Mechanics.SurveyScanSeconds) with
        {
            Measure = Measure.Hull,
            Needs = Works.Sensor,
            Progress = $"Scanning: {Token.HeldPercent(scan)}%",
        }).Line($"Scan storm markers <gray>({Token.Done(scan)})</gray>"));

        survey.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: t => t.Mechanics.SurveyChance),
            Title = "Storm Survey",
            Text = $"Hold a ship with a sensor array at each of {Token.Count(markers)} storm markers for {Token.Need(scan)} s.\nStorms hit hard: send a scout or bring shields.",
            Faction = Faction.OfferStation,
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0.5f, InformantChance = 0 },
            Spawns = [markers],
            Steps = [scan, Steps.CollectPay],
            // No enemies, but lightning and travel: 1.25x money and normal fame, more than a vanilla exploration (BALANCE.md, finding 10).
            Pay = [Pay.StandardMoney(t => 1.25f), Pay.StandardFame(1), Pay.StandardReputation(1)],
        });
    }
}
