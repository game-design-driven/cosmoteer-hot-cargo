using HotCargo.Content;
using HotCargo.Core;
using HotCargo.Missions.Mechanics;

/// <summary>
/// Spec 1860 to 1867: a civilian miner waits at a trade station. It meets the players and waits for "Ready" (spec 1850), flies to the
/// nearest asteroid field, mines the field's most common ore until its hold holds the goal, and flies back. Two raider waves come while
/// it mines. Ore that players drop near it counts. The pay waits at the station when the miner docks. No field with ore and without
/// pirates or platforms: no offer.
/// </summary>
sealed class MiningEscort : Story
{
    [Id("mining_escort")] readonly Mission escort = new();
    readonly Spawn station = new(), field = new(), miner = new(), raiders = new();
    readonly Step meet = new(), toField = new(), mine = new(), home = new();

    public override void Define()
    {
        // Spec 1886: the longest escort (the trip, about 3 minutes of mining, the trip back), so 5 minutes alone.
        const int LostSeconds = 300;
        station.Is(Spawns.Existing(Game.Tag("trade_station")));
        // Spec 1860: only asteroid fields; vanilla ship graveyards carry the field tag too.
        field.Is(Spawns.Field(Game.Tag("asteroid_field_poi"), Game.Doodad("cosmoteer.poi_asteroid_field")));
        miner.Is(Spawns.Miner(field, MinerStart.NearStation(t => t.Mechanics.MiningEscort.SpawnDistanceMin, t => t.Mechanics.MiningEscort.SpawnDistanceMax)));
        // Spec 1863, 1893: the waves carry the escort raider tag, so they want the miner.
        raiders.Is(Spawns.Wave(t => Waves(t.Mechanics.MiningEscort)) with { Tags = [Game.Tag(EscortRaiders.TagName)] });

        meet.Is((Steps.Meet(miner) with { Answer = $"Answer the hail of {Token.Ship(miner)} when you are ready" })
            .Line($"Meet {Token.Ship(miner)}. It comes to you"));
        // Spec 1864: on the way it stops for loose ore of its ore, so ore that players drop counts here too.
        toField.Is(Steps.Deliver(miner, field, Roles.Escort(_ => LostSeconds) with { Collects = new(field, t => t.Mechanics.MiningEscort.CollectRadius) })
            .Line($"Escort {Token.Ship(miner)} to the asteroid field"));
        StepDef rows = (Steps.Mine(miner, field, t => t.Mechanics.MiningEscort.OreGoal, MineGuard.Escort(_ => LostSeconds)) with
        {
            CollectRadius = t => t.Mechanics.MiningEscort.CollectRadius,
            WorkSeconds = t => t.Mechanics.MiningEscort.StepSeconds,
        }).Line($"{Token.Ship(miner)} mines {Token.Ore(field)}: {Token.Mined(mine)}/{Token.Goal(mine)}");
        // One wave row for each share of the goal. Limit: the row count comes from the default shares, so a tunables file with more shares
        // adds no wave (one with fewer fails loudly). Revisit if the share count becomes a setting.
        for (int i = 0; i < new MiningEscortTunables().WaveShares.Length; i++)
        {
            int wave = i;
            rows = rows.AtShare(t => t.Mechanics.MiningEscort.WaveShares[wave], Outcomes.Spawn(raiders));
        }
        mine.Is(rows);
        // Spec 1865, 1887: back at the pace of the nearest player ship.
        home.Is(Steps.Deliver(miner, station, Roles.Escort(_ => LostSeconds)).Line($"Escort {Token.Ship(miner)} back to its station"));

        escort.Is(new()
        {
            Offer = Offers.Board(Board.Stations, at: Station.Trade, chance: t => t.Mechanics.MiningEscortChance),
            Title = "Mining Escort",
            Text = $"Escort the miner <b>{Token.Ship(miner)}</b> to the asteroid field. It mines {Token.Ore(field)} while raiders come in two waves. It waits while you are away.\nDrop ore near it to help. You get paid when it docks back here.",
            Faction = Faction.OfferStation,
            // A registered mining contract: legal and quiet, like a convoy (spec 100).
            Terms = new() { AcceptFee = 0, FlatHeat = 0, TrailWeight = 0.5f, RivalGroup = "ore_claims", InformantChance = 0.05f },
            Spawns = [station, field, miner],
            Steps = [meet, toField, mine, home, Steps.CollectPay],
            // BALANCE.md, finding 10: 2x money like its peer (a station rescue) and the other escorts; 3x fame, because its waves pay no kill fame.
            Pay = [Pay.StandardMoney(_ => 2), Pay.StandardFame(3), Pay.StandardReputation(2)],
        });
    }

    /// <summary>Spec 1863: the waves come 1,800 to 2,400 from the miner.</summary>
    static Wave Waves(MiningEscortTunables m) =>
        new(m.ShipsBase, m.ShipsPerTier, m.MaxLiveShips, m.ShipTierBase, m.ShipTierPerTier, m.ShipTierMax, Game.ShipTags(m.ShipTags), 1800f, 2400f);
}
