using HotCargo.Content;

/// <summary>
/// Spec 222: hold a pass through the Mining Belt. Clear the raiders who camp in a pass, then keep a ship in the ring while more raiders
/// come. After the first entry, a pass that stays empty too long falls back to the raiders.
/// </summary>
sealed class HoldThePass : Story
{
    [Id("hold_pass")] readonly Mission hold = new();
    readonly Spawn raiders = new(), pass = new(), wave = new();
    readonly Step clear = new(), keep = new();

    public override void Define()
    {
        const int PassRadius = 800;
        raiders.Is(Spawns.Ships(Allegiance.Unique) with
        {
            Anchor = Anchor.Tag,
            AnchorTag = Game.Tag("hc_pass"),
            Count = 2,
            DistanceMax = 400,
            SameAllegiance = true,
            StandardFame = true,
            Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
            Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 400, AcquireRange = 2500, UnacquireRange = 3500 },
            Children = [pass],
        });
        // The pass ring of the belt where the raiders camp (worlds/sysgen_worlds.rules).
        pass.Is(Spawns.Existing(Game.Tag("hc_pass")));
        // A wave comes from outside the pass; the AI origin is that point, and the acquire range reaches into the pass.
        wave.Is(Spawns.Ships(Allegiance.Unique) with
        {
            Count = 1,
            CountMax = 2,
            DistanceMax = 300,
            SameAllegiance = true,
            StandardFame = true,
            Tags = [Game.Tag("hc_pass_wave")],
            Criteria = new() { TierOffset = -1, Tags = [Game.ShipTag("combat")] },
            Ai = new(Game.ShipAi("Normal")) { PatrolRadius = 600, AcquireRange = 4000, UnacquireRange = 6000 },
        });

        clear.Is(Steps.Defeat(raiders, pass).Line("Clear the raiders from the pass"));
        keep.Is((Steps.Stay(Fleet.Any, pass, radius: _ => PassRadius, seconds: t => t.Worlds.PassHoldSeconds) with
        {
            LostSeconds = t => t.Worlds.PassLostSeconds,
            Before = $"Hold the pass ({Token.Left(keep)}): fly into the ring",
            Empty = $"<bad>The pass is empty! {Token.EmptyLeft(keep)} to get back</bad>",
            LostText = "The raiders took the pass back.",
        }).Line($"Hold the pass: {Token.Left(keep)} left")
            .Every(t => t.Worlds.PassWaveSeconds, Outcomes.SpawnAround(wave, t => t.Worlds.PassWaveDistance)));

        hold.Is(new()
        {
            Offer = Offers.Board(Board.FactionWars, at: Station.Trade, chance: _ => 0.75f, sector: Game.SpawnFlag("hc_mining_belt")),
            Title = "Hold the Pass",
            Text = "Clear the raiders from the pass, then keep a ship in the ring until the timer runs out.\nAn empty pass falls back to the raiders.",
            Faction = Faction.OfferStation,
            // Free, but a pass fight is loud and the raiders have friends.
            Terms = new() { AcceptFee = 0, FlatHeat = 6, TrailWeight = 1, InformantChance = 0.1f },
            Spawns = [raiders],
            Steps = [clear, keep, Steps.CollectPay],
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2), Pay.StandardReputation(3)],
        });
    }
}
