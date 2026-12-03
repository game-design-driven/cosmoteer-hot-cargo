using HotCargo.Content;

/// <summary>
/// Spec 224: raid the pirate lair of a Deep Space system. The lair hides in the eye of an ion storm (worlds/sysgen_worlds.rules); the
/// map shows a search circle that holds it. Find it, then destroy it.
/// </summary>
sealed class LairRaid : Story
{
    [Id("lair_raid")] readonly Mission raid = new();
    readonly Spawn lair = new();
    readonly Step find = new(), destroy = new();

    public override void Define()
    {
        lair.Is(Spawns.Existing(Game.Tag("hc_lair")));

        find.Is(Steps.Reach(Fleet.Any, lair, radius: t => t.Worlds.LairDiscoverDistance, search: 4500)
            .Line("Find the pirate lair in the storm")
            .OnEnd(Outcomes.Say("Pirate lair found.")));
        destroy.Is(Steps.Defeat(lair, tierOffset: 1).Line("Destroy the pirate lair"));

        raid.Is(new()
        {
            // The lair spawns with 80 % in a Deep Space system; with a lair, the raid is always on offer.
            Offer = Offers.Board(Board.Bounties, at: Station.Trade, chance: _ => 1f, sector: Game.SpawnFlag("hc_deep_space")),
            Title = "Raid the Lair",
            Text = "Find the pirate lair in the ion storm and destroy it.",
            Faction = Faction.OfferStation,
            // Pirates have friends in every port: free, loud, and an informant risk.
            Terms = new() { AcceptFee = 0, FlatHeat = 4, TrailWeight = 1, InformantChance = 0.2f },
            Spawns = [lair],
            Steps = [find, destroy, Steps.CollectPay],
            Pay = [Pay.StandardMoney(_ => 2.5f, round: 1000), Pay.StandardFame(2), Pay.StandardReputation(3)],
        });
    }
}
