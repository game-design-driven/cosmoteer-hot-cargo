using HotCargo.Content;

/// <summary>
/// Spec 2440 to 2446: Hold the Pass in reverse. After the accept a clock runs; the raider convoy comes when a player ship is in the pass ring
/// or the clock runs out. Its freighters fly through the pass to the exit while escorts guard them. Every freighter dead completes the
/// job; a freighter at the exit, or a convoy that runs unseen, fails it. Away from the pass system the clock waits.
/// </summary>
sealed class ClosePass : Story
{
    [Id("close_pass")] readonly Mission close = new();
    readonly Spawn pass = new(), freighters = new(), escorts = new();
    readonly Step wait = new(), stop = new();

    public override void Define()
    {
        const int PassRadius = 800;
        // The pass ring of the belt (worlds/sysgen_worlds.rules).
        pass.Is(Spawns.Existing(Game.Tag("hc_pass")));
        // Spec 2442: the module-less AI of the Ore Tender, so only the step's move orders fly them: no flee, no surrender, no fight. Trade
        // hulls start above tier 1, so the pick takes the nearest tier.
        freighters.Is(Spawns.Wave(t => Wave.Fixed(t.Worlds.ClosePassFreighters, 99, t.Worlds.ClosePassTierOffset, t.Worlds.ClosePassFreighterTags, 0, 300) with { NearTier = true }) with
        {
            Tags = [Game.Tag("hc_closepass_freighter")],
            Ai = WaveAi.Runner,
        });
        escorts.Is(Spawns.Wave(t => Wave.Fixed(t.Worlds.ClosePassEscorts, 99, t.Worlds.ClosePassTierOffset, t.Worlds.ClosePassEscortTags, 200, 500)) with
        {
            Tags = [Game.Tag("hc_closepass_escort")],
        });

        // Spec 2441, 2443: a player ship in the ring brings the convoy; at the deadline it comes if a player ship is near enough to see it.
        wait.Is((Steps.Reach(Fleet.Any, pass, PassRadius) with
        {
            Measure = Measure.Hull,
            Deadline = t => t.Worlds.ClosePassDeadlineSeconds,
            Unseen = "The convoy ran the pass unseen.",
        }).Line($"Close the pass: be in the ring before the convoy comes ({Token.DeadlineLeft(wait)})"));
        stop.Is((Steps.Intercept(freighters, pass, t => t.Worlds.ClosePassRunLength, t => t.Worlds.ClosePassRunSeconds) with
        {
            FactorPerHullTier = t => t.Worlds.ClosePassRunFactorPerHullTier,
            Guards = escorts,
            Through = $"{Token.ThroughShip(stop)} slipped through the pass.",
        }).Line($"Stop the convoy: {Token.Alive(freighters)} freighters left")
            .OnStart(Outcomes.Spawn(freighters), Outcomes.Spawn(escorts), Outcomes.Alert("Raider convoy inbound!")));

        close.Is(new()
        {
            Offer = Offers.Board(Board.FactionWars, at: Station.Trade, chance: _ => 0.6f, sector: Game.SpawnFlag("hc_mining_belt")),
            Title = "Close the Pass",
            Text = "A raider supply convoy will run the belt through this pass. Close it: no freighter gets through.\nBe in the ring before it comes, or it runs the pass unseen.",
            Faction = Faction.OfferStation,
            // Like Hold the Pass (spec 228).
            Terms = new() { AcceptFee = 0, FlatHeat = 6, TrailWeight = 1, InformantChance = 0.1f },
            Spawns = [pass],
            Steps = [wait, stop, Steps.CollectPay],
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(2), Pay.StandardReputation(3)],
        });
    }
}
